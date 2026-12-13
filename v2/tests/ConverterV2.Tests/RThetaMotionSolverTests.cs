using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class RThetaMotionSolverTests
{
    [Fact]
    public void Optimized_solver_selects_axis_locked_bed_orientations()
    {
        var settings = CreateSettings(
            PlannerBedMotionMode.Optimized,
            centerHoldDiameterMm: 0.0,
            maximumStepDegrees: 180.0,
            thetaWrap: false);
        Point2[] contour =
        [
            new(17.0, 9.0),
            new(53.0, 23.0),
            new(31.0, 58.0),
            new(9.0, 37.0),
            new(17.0, 9.0)
        ];
        var solver = new RThetaMotionSolver(settings);

        solver.PlanTravelTo(contour[0]);
        var moves = solver.PlanDrawContour(
            contour,
            TestContext.Current.CancellationToken);

        Assert.NotEmpty(moves);
        Assert.Contains(
            moves,
            move => move.Strategy is "x_theta" or "y_theta");
        Assert.Contains(
            moves,
            move => Math.Abs(move.End.ADegrees) > 1e-6);
    }

    [Fact]
    public void Center_hold_keeps_bed_stationary_inside_the_configured_diameter()
    {
        var settings = CreateSettings(
            PlannerBedMotionMode.Optimized,
            centerHoldDiameterMm: 100.0,
            maximumStepDegrees: 180.0,
            thetaWrap: false);
        Point2[] contour =
        [
            new(-10.0, -10.0),
            new(10.0, -10.0),
            new(10.0, 10.0),
            new(-10.0, 10.0),
            new(-10.0, -10.0)
        ];
        var solver = new RThetaMotionSolver(settings);

        solver.PlanTravelTo(contour[0]);
        var moves = solver.PlanDrawContour(
            contour,
            TestContext.Current.CancellationToken);

        Assert.All(moves, move => Assert.Equal("hold", move.Strategy));
        Assert.All(
            moves,
            move => Assert.Equal(0.0, move.End.ADegrees, 6));
    }

    [Fact]
    public void Tangent_mode_uses_path_tangent_and_polar_subdivision()
    {
        var settings = CreateSettings(
            PlannerBedMotionMode.Tangent,
            centerHoldDiameterMm: 0.0,
            maximumStepDegrees: 180.0,
            thetaWrap: false,
            tolerance: 0.05);
        Point2[] contour =
        [
            new(50.0, 0.0),
            new(35.0, 35.0)
        ];
        var solver = new RThetaMotionSolver(settings);

        solver.PlanTravelTo(contour[0]);
        var moves = solver.PlanDrawContour(
            contour,
            TestContext.Current.CancellationToken);

        Assert.True(moves.Count > 1);
        Assert.All(moves, move => Assert.Equal("tangent", move.Strategy));
        var radius = (
            Math.Sqrt((50.0 * 50.0) + (0.0 * 0.0)) +
            Math.Sqrt((35.0 * 35.0) + (35.0 * 35.0))) /
            2.0;
        var motorDegreesPerBedRevolution =
            360.0 * settings.Theta.DriveRatio;
        Assert.All(
            moves,
            move =>
            {
                var motorDelta =
                    Math.Abs(move.End.ADegrees - move.Start.ADegrees);
                var durationMinutes = move.DurationMilliseconds / 60_000.0;
                if (durationMinutes > 0.0)
                {
                    Assert.True(
                        motorDelta / durationMinutes <=
                        settings.Theta.ControllerLimits
                            .MaximumRateDegreesPerMinute + 1e-6);
                    var tangentialSpeed =
                        motorDelta /
                        durationMinutes *
                        2.0 *
                        Math.PI *
                        radius /
                        motorDegreesPerBedRevolution;
                    Assert.True(
                        tangentialSpeed <=
                        settings.Theta.TangentialSpeedMmPerMinute + 1e-6);
                }
            });

        var maximumBow = moves
            .Select(move => BedPoint(move.End, move.EndThetaDegrees))
            .Select(point => DistanceToLine(
                point,
                contour[0],
                contour[1]))
            .Max();
        Assert.True(maximumBow <= settings.Artwork.ToleranceMm + 1e-6);
    }

    [Fact]
    public void Large_axis_step_falls_back_to_holding_the_bed()
    {
        var settings = CreateSettings(
            PlannerBedMotionMode.Optimized,
            centerHoldDiameterMm: 0.0,
            maximumStepDegrees: 0.1,
            thetaWrap: false);
        Point2[] contour =
        [
            new(20.0, 0.0),
            new(30.0, 40.0)
        ];
        var solver = new RThetaMotionSolver(settings);

        solver.PlanTravelTo(contour[0]);
        var moves = solver.PlanDrawContour(
            contour,
            TestContext.Current.CancellationToken);

        Assert.All(moves, move => Assert.Equal("hold", move.Strategy));
    }

    [Fact]
    public void Optimized_travel_keeps_the_bed_pose_until_the_draw_planner_changes_it()
    {
        var settings = CreateSettings(
            PlannerBedMotionMode.Optimized,
            centerHoldDiameterMm: 0.0,
            maximumStepDegrees: 180.0,
            thetaWrap: false);
        var solver = new RThetaMotionSolver(settings);

        var moves = solver.PlanTravelTo(new Point2(20.0, 10.0));

        var move = Assert.Single(moves);
        Assert.Equal("travel", move.Strategy);
        Assert.Equal(0.0, move.EndThetaDegrees, 9);
        Assert.Equal(20.0, move.End.X, 9);
        Assert.Equal(10.0, move.End.Y, 9);
    }

    [Fact]
    public void Reversal_park_holds_a_short_direction_flip_cluster()
    {
        var settings = CreateSettings(
            PlannerBedMotionMode.Optimized,
            centerHoldDiameterMm: 0.0,
            maximumStepDegrees: 180.0,
            thetaWrap: false,
            reversalParkMm: 2.5);
        Point2[] contour =
        [
            PolarPoint(50.0, 0.0),
            PolarPoint(50.0, 1.0),
            PolarPoint(50.0, 0.0),
            PolarPoint(50.0, 1.0),
            PolarPoint(50.0, 0.0)
        ];
        var solver = new RThetaMotionSolver(settings);

        solver.PlanTravelTo(contour[0]);
        var moves = solver.PlanDrawContour(
            contour,
            TestContext.Current.CancellationToken);

        Assert.Contains(moves, move => move.Strategy is "x_theta" or "y_theta");
        Assert.True(
            moves.Count(move => move.Strategy == "hold") >= 2,
            "A short back-and-forth bed sweep should park the bed across the cluster.");
    }

    [Fact]
    public void Dp_and_greedy_resolvers_emit_bounded_rotating_motion()
    {
        Point2[] contour =
        [
            new(18.0, 12.0),
            new(48.0, 25.0),
            new(34.0, 55.0),
            new(12.0, 38.0),
            new(18.0, 12.0)
        ];
        foreach (var resolver in new[]
                 {
                     PlannerThetaResolver.Dp,
                     PlannerThetaResolver.Greedy
                 })
        {
            var settings = CreateSettings(
                PlannerBedMotionMode.Optimized,
                centerHoldDiameterMm: 0.0,
                maximumStepDegrees: 15.0,
                thetaWrap: false,
                resolver: resolver);
            Assert.Equal(15.0, settings.Theta.MaximumStepDegrees);
            Assert.False(settings.Theta.Wrap);
            var solver = new RThetaMotionSolver(settings);
            Assert.Equal(0.0, solver.CurrentThetaDegrees, 6);
            solver.PlanTravelTo(contour[0]);
            Assert.Equal(0.0, solver.CurrentThetaDegrees, 6);

            var moves = solver.PlanDrawContour(
                contour,
                TestContext.Current.CancellationToken);

            Assert.NotNull(solver.LastResolvedSequence);
            Assert.Equal(
                0.0,
                solver.LastResolvedSequence.Thetas[0],
                6);
            Assert.All(
                Enumerable.Range(
                    1,
                    solver.LastResolvedSequence.Thetas.Count - 1),
                index =>
                    Assert.True(
                        Math.Abs(
                            solver.LastResolvedSequence.Thetas[index] -
                            solver.LastResolvedSequence.Thetas[index - 1]) <=
                        settings.Theta.MaximumStepDegrees + 1e-9));
            Assert.NotEmpty(moves);
            Assert.Contains(
                moves,
                move => move.Strategy is "x_theta" or "y_theta" or "hold");
            Assert.All(
                moves,
                move =>
                    Assert.True(
                        Math.Abs(
                            move.End.ADegrees -
                            move.Start.ADegrees) /
                        settings.Theta.DriveRatio <=
                        settings.Theta.MaximumStepDegrees + 1e-6));
        }
    }

    private static Point2 BedPoint(
        MachinePosition machine,
        double thetaDegrees)
    {
        var radians = -thetaDegrees * Math.PI / 180.0;
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);
        return new Point2(
            (machine.X * cos) - (machine.Y * sin),
            (machine.X * sin) + (machine.Y * cos));
    }

    private static double DistanceToLine(
        Point2 point,
        Point2 start,
        Point2 end)
    {
        var x = end.X - start.X;
        var y = end.Y - start.Y;
        return Math.Abs(
            ((point.X - start.X) * y) -
            ((point.Y - start.Y) * x)) /
            Math.Sqrt((x * x) + (y * y));
    }

    private static Point2 PolarPoint(double radius, double degrees)
    {
        var radians = degrees * Math.PI / 180.0;
        return new Point2(
            radius * Math.Cos(radians),
            radius * Math.Sin(radians));
    }

    private static PlannerSettings CreateSettings(
        PlannerBedMotionMode mode,
        double centerHoldDiameterMm,
        double maximumStepDegrees,
        bool thetaWrap,
        double tolerance = 0.25,
        double reversalParkMm = 2.5,
        PlannerThetaResolver resolver = PlannerThetaResolver.Rtheta)
    {
        var profile = PlannerSettingsProfiles.CreateDefault();
        return profile.Settings with
        {
            Artwork = profile.Settings.Artwork with
            {
                ToleranceMm = tolerance
            },
            Theta = profile.Settings.Theta with
            {
                Mode = mode,
                Resolver = resolver,
                CenterHoldDiameterMm = centerHoldDiameterMm,
                MaximumStepDegrees = maximumStepDegrees,
                Wrap = thetaWrap,
                ReversalParkMm = reversalParkMm
            }
        };
    }
}
