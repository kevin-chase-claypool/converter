using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class GeometryPostProcessorTests
{
    [Fact]
    public void Simplification_removes_collinear_points_within_artwork_tolerance()
    {
        Point2[] contour =
        [
            new(0.0, 0.0),
            new(1.0, 0.01),
            new(2.0, 0.0),
            new(3.0, 0.01),
            new(4.0, 0.0)
        ];
        var settings = CreateSettings(
            tolerance: 0.05,
            join: false,
            route: false);

        var result = GeometryPostProcessor.Process(
            [contour],
            settings,
            TestContext.Current.CancellationToken);

        var simplified = Assert.Single(result.Contours);
        Assert.Equal(2, simplified.Length);
        Assert.Equal(new Point2(0.0, 0.0), simplified[0]);
        Assert.Equal(new Point2(4.0, 0.0), simplified[^1]);
        Assert.Equal(3, result.Stats.SimplifiedPointsRemoved);
    }

    [Fact]
    public void Join_touching_merges_open_contours_at_near_endpoints()
    {
        Point2[][] contours =
        [
            [new(0.0, 0.0), new(1.0, 0.0)],
            [new(1.01, 0.0), new(2.0, 0.0)]
        ];
        var settings = CreateSettings(
            tolerance: 0.01,
            join: true,
            route: false,
            joinTolerance: 0.02);

        var result = GeometryPostProcessor.Process(
            contours,
            settings,
            TestContext.Current.CancellationToken);

        var joined = Assert.Single(result.Contours);
        Assert.Equal(3, joined.Length);
        Assert.Equal(1, result.Stats.JoinedContours);
    }

    [Fact]
    public void Routing_splits_crossings_without_retracing_or_inventing_edges()
    {
        Point2[][] contours =
        [
            [new(-1.0, 0.0), new(1.0, 0.0)],
            [new(0.0, -1.0), new(0.0, 1.0)]
        ];
        var settings = CreateSettings(
            tolerance: 0.01,
            join: false,
            route: true,
            joinTolerance: 0.001);

        var result = GeometryPostProcessor.Process(
            contours,
            settings,
            TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Contours.Count);
        Assert.All(
            result.Contours,
            route =>
            {
                Assert.Contains(
                    route,
                    point => point.DistanceTo(Point2.Origin) < 1e-9);
                for (var index = 1; index < route.Length; index++)
                {
                    Assert.True(
                        Math.Abs(route[index - 1].Y - route[index].Y) < 1e-9 ||
                        Math.Abs(route[index - 1].X - route[index].X) < 1e-9);
                }
            });
        Assert.Equal(1, result.Stats.IntersectionComponents);
        Assert.Equal(0.0, result.Stats.RetracedLengthMm, 6);
    }

    [Fact]
    public void Routing_never_draws_chords_between_non_adjacent_branches()
    {
        var center = new Point2(0.0, 0.0);
        Point2[] leaves =
        [
            new(10.0, 10.0),
            new(-10.0, 10.0),
            new(0.0, -10.0),
            new(10.0, -10.0)
        ];
        var contours = leaves
            .Select(leaf => new[] { center, leaf })
            .ToArray();
        var settings = CreateSettings(
            tolerance: 0.01,
            join: false,
            route: true,
            joinTolerance: 0.001);

        var result = GeometryPostProcessor.Process(
            contours,
            settings,
            TestContext.Current.CancellationToken);

        Assert.Equal(2, result.Contours.Count);
        foreach (var route in result.Contours)
        {
            for (var index = 1; index < route.Length; index++)
            {
                var start = route[index - 1];
                var end = route[index];
                Assert.True(
                    start.DistanceTo(center) < 1e-9 &&
                    leaves.Any(leaf => leaf.DistanceTo(end) < 1e-9) ||
                    end.DistanceTo(center) < 1e-9 &&
                    leaves.Any(leaf => leaf.DistanceTo(start) < 1e-9),
                    $"Route segment {index} ({start.X},{start.Y}) -> ({end.X},{end.Y}) is not an original branch.");
            }
        }
        Assert.Equal(
            leaves.Length,
            result.Contours.Sum(route => route.Length - 1));
        Assert.Equal(0.0, result.Stats.RetracedLengthMm, 6);
    }

    [Fact]
    public void Ordering_starts_near_origin_and_reverses_when_endpoint_is_closer()
    {
        Point2[][] contours =
        [
            [new(1.0, 0.0), new(0.0, 0.0)],
            [new(10.0, 0.0), new(11.0, 0.0)]
        ];
        var settings = CreateSettings(
            tolerance: 0.01,
            join: false,
            route: false);

        var result = GeometryPostProcessor.Process(
            contours,
            settings,
            TestContext.Current.CancellationToken);

        Assert.Equal(new Point2(0.0, 0.0), result.Contours[0][0]);
        Assert.Equal(1, result.Stats.ReversedContours);
    }

    [Fact]
    public void Join_and_route_capabilities_are_no_longer_rejected_by_native_planner()
    {
        var profile = CreateProfile(join: true, route: true);

        var capability = new NativePlannerBackend().GetCapability(profile);

        Assert.True(capability.IsSupported, capability.Reason);
    }

    private static PlannerSettings CreateSettings(
        double tolerance,
        bool join,
        bool route,
        double joinTolerance = 0.02)
    {
        var profile = CreateProfile(join, route, tolerance, joinTolerance);
        return profile.Settings;
    }

    private static PlannerSettingsProfile CreateProfile(
        bool join,
        bool route,
        double tolerance = 0.25,
        double joinTolerance = 0.02)
    {
        var profile = PlannerSettingsProfiles.CreateDefault();
        return profile with
        {
            Settings = profile.Settings with
            {
                Artwork = profile.Settings.Artwork with
                {
                    FitMode = PlannerFitMode.Manual,
                    ToleranceMm = tolerance,
                    Scale = 1.0
                },
                Geometry = profile.Settings.Geometry with
                {
                    CompensatePenWidth = false,
                    JoinTouchingContours = join,
                    RouteIntersectingContours = route,
                    PathJoinToleranceMm = joinTolerance
                },
                Fill = profile.Settings.Fill with
                {
                    SpacingMm = 0.0
                },
                Theta = profile.Settings.Theta with
                {
                    Mode = PlannerBedMotionMode.Fixed
                }
            }
        };
    }
}
