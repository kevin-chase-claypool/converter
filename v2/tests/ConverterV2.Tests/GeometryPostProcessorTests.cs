using System.Globalization;
using System.Security.Cryptography;
using System.Text;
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
    public void Routing_splits_crossings_and_retraces_only_graph_edges_when_needed()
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

        var route = Assert.Single(result.Contours);
        Assert.Contains(route, point => point.DistanceTo(Point2.Origin) < 1e-9);
        Assert.True(route.Length >= 5);
        Assert.Equal(1, result.Stats.RoutedContours);
        Assert.Equal(1, result.Stats.IntersectionComponents);
        Assert.True(result.Stats.RetracedLengthMm > 0.0);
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

        var route = Assert.Single(result.Contours);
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

    [Fact]
    public void Optimized_postprocessing_preserves_exact_routed_output_for_dense_fixture()
    {
        var contours = CreateDenseRoutingFixture();
        var settings = CreateSettings(
            tolerance: 0.25,
            join: true,
            route: true,
            joinTolerance: 0.08);

        var result = GeometryPostProcessor.Process(
            contours,
            settings,
            TestContext.Current.CancellationToken);

        var canonical = new StringBuilder();
        Append(canonical, result.Stats.InputContours);
        Append(canonical, result.Stats.OutputContours);
        Append(canonical, result.Stats.InputPoints);
        Append(canonical, result.Stats.OutputPoints);
        Append(canonical, result.Stats.JoinedContours);
        Append(canonical, result.Stats.RoutedContours);
        Append(canonical, result.Stats.IntersectionComponents);
        Append(canonical, result.Stats.ReversedContours);
        Append(canonical, result.Stats.RouteLengthMm);
        foreach (var contour in result.Contours)
        {
            canonical.Append("C|").Append(contour.Length).Append('\n');
            foreach (var point in contour)
            {
                canonical
                    .Append(point.X.ToString("R", CultureInfo.InvariantCulture))
                    .Append('|')
                    .Append(point.Y.ToString("R", CultureInfo.InvariantCulture))
                    .Append('\n');
            }
        }

        var digest = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString())));

        Assert.Equal(
            "87B17C3DBD0ECBE202DA7A1E25ED9E2C782063C89B8B578988E08869B001A84A",
            digest);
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

    private static Point2[][] CreateDenseRoutingFixture()
    {
        var random = new Random(20261221);
        var contours = new List<Point2[]>();
        const int columns = 10;
        const int rows = 8;
        const double pitch = 2.0;
        const double jitter = 0.03;

        for (var row = 0; row <= rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                if (random.NextDouble() < 0.18)
                {
                    continue;
                }
                var y = (row * pitch) +
                    ((random.NextDouble() * 2.0) - 1.0) * jitter;
                contours.Add(
                [
                    new Point2(
                        (column * pitch) +
                        ((random.NextDouble() * 2.0) - 1.0) * jitter,
                        y),
                    new Point2(
                        ((column + 1) * pitch) +
                        ((random.NextDouble() * 2.0) - 1.0) * jitter,
                        y + (((random.NextDouble() * 2.0) - 1.0) * jitter))
                ]);
            }
        }

        for (var column = 0; column <= columns; column++)
        {
            for (var row = 0; row < rows; row++)
            {
                if (random.NextDouble() < 0.18)
                {
                    continue;
                }
                var x = (column * pitch) +
                    ((random.NextDouble() * 2.0) - 1.0) * jitter;
                contours.Add(
                [
                    new Point2(
                        x,
                        (row * pitch) +
                        ((random.NextDouble() * 2.0) - 1.0) * jitter),
                    new Point2(
                        x + (((random.NextDouble() * 2.0) - 1.0) * jitter),
                        ((row + 1) * pitch) +
                        ((random.NextDouble() * 2.0) - 1.0) * jitter)
                ]);
            }
        }

        return contours.ToArray();
    }

    private static void Append(StringBuilder builder, int value)
    {
        builder.Append(value.ToString(CultureInfo.InvariantCulture)).Append('\n');
    }

    private static void Append(StringBuilder builder, double value)
    {
        builder.Append(value.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
    }
}
