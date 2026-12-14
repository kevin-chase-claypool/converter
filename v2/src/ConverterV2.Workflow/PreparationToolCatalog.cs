namespace ConverterV2.Workflow;

public enum PreparationToolKind
{
    SingleArtwork,
    Cmyk,
    Planned
}

public sealed record PreparationToolChoice(
    string Id,
    string Title,
    string Status,
    string Description,
    PreparationToolKind Kind)
{
    public bool IsAvailable =>
        Kind is PreparationToolKind.SingleArtwork or
            PreparationToolKind.Cmyk;
}

public static class PreparationToolCatalog
{
    public static PreparationToolChoice SingleArtwork { get; } =
        new(
            "convert",
            "Convert",
            "Available",
            "Load SVG artwork and produce one G-code program with the native planner or explicit Python fallback.",
            PreparationToolKind.SingleArtwork);

    public static PreparationToolChoice Cmyk { get; } =
        new(
            "cmyk",
            "CMYK",
            "Available",
            "Separate a raster image into four independently screened, registered G-code programs.",
            PreparationToolKind.Cmyk);

    public static IReadOnlyList<PreparationToolChoice> Tools { get; } =
    [
        SingleArtwork,
        Cmyk,
        new(
            "picture2plotter",
            "Picture2Plotter",
            "External workflow",
            "Produces four sinusoidal SVG layers for the Convert workflow; direct Converter V2 integration remains migration work.",
            PreparationToolKind.Planned),
        Planned(
            "flow-field",
            "Flow Field",
            "Trace a vector field into plotted streamlines."),
        Planned(
            "line-draw",
            "Line Draw",
            "Convert source artwork into continuous line drawings."),
        Planned(
            "three-d-wireframe",
            "3D Wireframe",
            "Project mesh-style artwork into plotted wireframes."),
        Planned(
            "harmonograph",
            "Harmonograph",
            "Generate pendulum-inspired harmonograph curves."),
        Planned(
            "snowflake",
            "Snowflake",
            "Generate radial snowflake geometry."),
        Planned(
            "truchet",
            "Truchet",
            "Lay out Truchet tile patterns."),
        Planned(
            "text",
            "Text",
            "Render text as plotter paths."),
        Planned(
            "substitution",
            "Substitution",
            "Fill artwork with substitution patterns."),
        Planned(
            "postcard",
            "Postcard",
            "Lay out postcard text and artwork."),
        Planned(
            "squigglecam",
            "SquiggleCam",
            "Convert imagery into vibratory squiggle paths."),
        Planned(
            "pixel-art",
            "Pixel Art",
            "Convert pixel grids into colour-run paths."),
        Planned(
            "wobble",
            "Wobble",
            "Render hand-wobbled contour paths."),
        Planned(
            "plotterfun",
            "Plotterfun",
            "Open the vendored Plotterfun web tool."),
        Planned(
            "voronoi",
            "Voronoi",
            "Generate Voronoi boundary paths."),
        Planned(
            "path-prep",
            "Path Prep",
            "Simplify, join, and route artwork paths."),
        Planned(
            "layers",
            "Layers",
            "Organize and convert tagged artwork layers."),
        Planned(
            "stipple-tsp",
            "Stipple / TSP",
            "Generate Poisson-disc stipple and travelling-salesman paths."),
        Planned(
            "reaction-diffusion",
            "Reaction-Diffusion",
            "Simulate reaction-diffusion contour patterns."),
        Planned(
            "vector-trace",
            "Vector Trace",
            "Trace raster artwork into vector paths."),
        Planned(
            "kaleidoscope",
            "Kaleidoscope",
            "Mirror artwork into radial kaleidoscope divisions."),
        Planned(
            "maps",
            "Maps",
            "Convert map exports into plotter artwork.")
    ];

    private static PreparationToolChoice Planned(
        string id,
        string title,
        string description)
    {
        return new PreparationToolChoice(
            id,
            title,
            "Planned",
            description + " Native Converter V2 integration remains migration work.",
            PreparationToolKind.Planned);
    }
}
