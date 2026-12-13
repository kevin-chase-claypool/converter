using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class DpGreedyThetaResolverTests
{
    [Theory]
    [InlineData(PlannerThetaResolver.Dp)]
    [InlineData(PlannerThetaResolver.Greedy)]
    public void Resolved_sequence_obeys_the_bed_step_cap(
        PlannerThetaResolver resolver)
    {
        Point2[] path =
        [
            new(18.0, 12.0),
            new(48.0, 25.0),
            new(34.0, 55.0),
            new(12.0, 38.0),
            new(18.0, 12.0)
        ];
        var profile = PlannerSettingsProfiles.CreateDefault();
        var settings = profile.Settings with
        {
            Theta = profile.Settings.Theta with
            {
                Mode = PlannerBedMotionMode.Optimized,
                Resolver = resolver,
                CenterHoldDiameterMm = 0.0,
                MaximumStepDegrees = 15.0,
                Wrap = false
            }
        };
        var previous = new MachinePosition(
            path[0].X,
            path[0].Y,
            0.0);

        var result = DpGreedyThetaResolver.TryResolve(
            path,
            settings,
            0.0,
            previous,
            TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.All(
            Enumerable.Range(1, result.Thetas.Count - 1),
            index =>
                Assert.True(
                    Math.Abs(
                        result.Thetas[index] -
                        result.Thetas[index - 1]) <=
                    settings.Theta.MaximumStepDegrees + 1e-9));
    }
}
