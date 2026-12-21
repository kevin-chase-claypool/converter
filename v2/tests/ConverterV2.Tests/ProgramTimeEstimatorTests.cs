using ConverterV2.Domain.Primitives;
using ConverterV2.Host.ViewModels;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class ProgramTimeEstimatorTests
{
    [Fact]
    public void Projection_scales_motion_but_adds_pen_dwells_unscaled()
    {
        var settings = PlannerSettingsProfiles.CreateDefault().Settings with
        {
            Preview = PlannerSettingsProfiles.CreateDefault()
                .Settings.Preview with
            {
                MotionEstimateScale = 0.5
            }
        };
        var program = CreateProgram();

        var estimate = ProgramTimeEstimator.Estimate(
            program,
            settings);

        Assert.Equal(TimeSpan.FromSeconds(60), estimate.DrawMotion);
        Assert.Equal(TimeSpan.FromSeconds(120), estimate.TravelMotion);
        Assert.Equal(
            TimeSpan.FromMilliseconds(14500),
            estimate.PenDwells);
        Assert.Equal(
            TimeSpan.FromSeconds(194.5),
            estimate.ModelDuration);
        Assert.Equal(
            TimeSpan.FromSeconds(104.5),
            estimate.ProjectedDuration);
        Assert.Equal(0.5, estimate.MotionEstimateScale);
    }

    [Fact]
    public void Motion_review_reports_projection_without_calling_it_machine_time()
    {
        var settings = PlannerSettingsProfiles.CreateDefault().Settings with
        {
            Preview = PlannerSettingsProfiles.CreateDefault()
                .Settings.Preview with
            {
                MotionEstimateScale = 0.5
            }
        };
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);

        viewModel.SetPlaybackProgram(
            CreateProgram(),
            speedMmPerSecond: 100.0,
            settings);

        Assert.Equal(
            "Projected print time: 1m 44s",
            viewModel.ProjectedPrintTime);
        Assert.Equal(104, viewModel.EstimatedDurationSeconds);
        Assert.Contains(
            "Model 3m 14s",
            viewModel.ProjectedPrintDetail,
            StringComparison.Ordinal);
        Assert.Contains(
            "motion x0.500",
            viewModel.ProjectedPrintDetail,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "machine estimate",
            viewModel.PlaybackSummary,
            StringComparison.OrdinalIgnoreCase);

        viewModel.ClearPlayback();
        Assert.Equal(
            "Projected print time: preview to calculate.",
            viewModel.ProjectedPrintTime);
        Assert.Null(viewModel.EstimatedDurationSeconds);
    }

    private static MotionProgram CreateProgram()
    {
        var origin = new MachinePosition(0.0, 0.0, 0.0);
        MotionEvent Pen(MotionEventKind kind, int contour) =>
            new(
                kind,
                origin,
                origin,
                Point2.Origin,
                0.0,
                contour,
                1000.0,
                0.0,
                kind.ToString());
        MotionEvent Move(
            MotionEventKind kind,
            int contour,
            double durationMs) =>
            new(
                kind,
                origin,
                origin,
                Point2.Origin,
                0.0,
                contour,
                1000.0,
                durationMs,
                kind.ToString());

        return new MotionProgram(
            "projection.gcode",
            [
                Pen(MotionEventKind.PenDown, 0),
                Move(MotionEventKind.Draw, 0, 30000.0),
                Pen(MotionEventKind.PenUp, 0),
                Move(MotionEventKind.Travel, 1, 120000.0),
                Pen(MotionEventKind.PenDown, 1),
                Move(MotionEventKind.Draw, 1, 30000.0),
                Pen(MotionEventKind.PenUp, 1)
            ],
            [],
            ContourCount: 2,
            PointCount: 2,
            DrawLengthMm: 60.0,
            TravelLengthMm: 120.0,
            TimeSpan.FromSeconds(194.5),
            new PlannerRegistrationPlan(
                PlannerRegistrationPlanKind.CenterOnly,
                false,
                "test",
                "test"));
    }
}
