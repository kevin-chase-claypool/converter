using ConverterV2.Domain.Geometry;
using ConverterV2.Svg;

namespace ConverterV2.Tests;

public sealed class SvgSceneReaderTests
{
    public static TheoryData<string> FixtureNames =>
    [
        "sample.svg",
        "curve-roundness-test.svg",
        "kindergarten-house-sun.svg"
    ];

    [Theory]
    [MemberData(nameof(FixtureNames))]
    public void Fixture_path_count_and_bounds_match_the_python_converter_baseline(
        string fixtureName)
    {
        using var baseline = FixturePaths.ReadPythonBaseline();
        var expected = baseline.RootElement
            .GetProperty("fixtures")
            .GetProperty(fixtureName);
        var tolerance = baseline.RootElement
            .GetProperty("boundsTolerance")
            .GetDouble();

        var scene = SvgSceneReader.ReadFile(FixturePaths.Svg(fixtureName));
        var actualBounds = Assert.NotNull(scene.CalculateBounds(0.01));
        var expectedBounds = expected.GetProperty("bounds").EnumerateArray()
            .Select(value => value.GetDouble())
            .ToArray();

        Assert.Equal(expected.GetProperty("pathCount").GetInt32(), scene.Paths.Count);
        Assert.Equal(expectedBounds[0], actualBounds.MinX, tolerance);
        Assert.Equal(expectedBounds[1], actualBounds.MinY, tolerance);
        Assert.Equal(expectedBounds[2], actualBounds.MaxX, tolerance);
        Assert.Equal(expectedBounds[3], actualBounds.MaxY, tolerance);
    }

    [Fact]
    public void Sample_uses_typed_line_arc_and_cubic_segments()
    {
        var scene = SvgSceneReader.ReadFile(FixturePaths.Svg("sample.svg"));

        Assert.Equal(3, scene.Paths.Count);
        Assert.Contains(scene.Paths[0].Segments, segment => segment is LineSegment);
        Assert.Contains(scene.Paths[1].Segments, segment => segment is ArcSegment);
        Assert.Single(scene.Paths[2].Segments, segment => segment is CubicBezierSegment);
    }

    [Fact]
    public void Unsupported_text_is_reported_and_not_silently_converted()
    {
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="50" height="30">
              <text x="4" y="18">not plotted</text>
              <path d="M 0 0 L 50 30" stroke="black" />
            </svg>
            """;

        var scene = SvgSceneReader.ReadText(svg, "text-diagnostic.svg");

        Assert.Single(scene.Paths);
        var diagnostic = Assert.Single(scene.Diagnostics);
        Assert.Contains("SvgText", diagnostic.ElementType, StringComparison.Ordinal);
        Assert.Contains("not supported", diagnostic.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Same_document_use_expands_the_referenced_geometry()
    {
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="100" height="50">
              <defs>
                <path id="unit-line" d="M 0 0 L 0 -5" stroke="black" />
              </defs>
              <use href="#unit-line" x="10" y="20" />
              <use href="#unit-line" x="30" y="20" />
            </svg>
            """;

        var scene = SvgSceneReader.ReadText(svg, "use.svg");
        var bounds = Assert.NotNull(scene.CalculateBounds(0.01));

        Assert.Equal(2, scene.Paths.Count);
        Assert.Empty(scene.Diagnostics);
        Assert.Equal(10.0, bounds.MinX, 6);
        Assert.Equal(15.0, bounds.MinY, 6);
        Assert.Equal(30.0, bounds.MaxX, 6);
        Assert.Equal(20.0, bounds.MaxY, 6);
    }

    [Fact]
    public void Relative_path_commands_are_resolved_to_absolute_segments()
    {
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="20" height="20">
              <path d="M 1 2 l 3 4 c 1 2 3 4 5 6 z" stroke="black" />
            </svg>
            """;

        var scene = SvgSceneReader.ReadText(svg, "relative.svg");
        var bounds = Assert.NotNull(scene.CalculateBounds(0.01));

        Assert.Single(scene.Paths);
        Assert.Equal(3, scene.Paths[0].Segments.Count);
        Assert.Equal(1.0, bounds.MinX, 6);
        Assert.Equal(2.0, bounds.MinY, 6);
        Assert.Equal(9.0, bounds.MaxX, 6);
        Assert.Equal(12.0, bounds.MaxY, 6);
    }
}
