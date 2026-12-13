namespace ConverterV2.Workflow;

public sealed record MigrationFeature(
    string Area,
    string Feature,
    string Status,
    string Note);

public static class FeatureMigrationCatalog
{
    public static IReadOnlyList<MigrationFeature> Features { get; } =
    [
        new(
            "Artwork",
            "SVG import and GPU preview",
            "Available",
            "Typed geometry, embedded OpenGL preview, diagnostics, pan, and zoom."),
        new(
            "Generators",
            "20 Python generator tools",
            "Python only",
            "CMYK, photo tracing, line draw, patterns, text, 3D, and path cleanup."),
        new(
            "Planner",
            "Legacy planner bridge",
            "Available",
            "V2 invokes the authoritative Python planner through IPlannerBackend."),
        new(
            "Migration",
            "Scope and Python parity corpus",
            "Available",
            "Versioned scope, generator inventory, source fingerprints, G-code digests, shared-A set identity, images, and embedded web assets."),
        new(
            "Planner",
            "Typed settings and profile round-trip",
            "Available",
            "Grouped C# settings, profile validation/persistence, derived registration plan, and a flat validated Python settings document."),
        new(
            "Planner",
            "Native fixed-bed outline slice",
            "Available",
            "Manual source-page placement, flattened SVG contours, greedy travel order, M3/M5/P115 contract, reach guard, motion events, cancellation, and G-code; unsupported features fall back to Python."),
        new(
            "Planner",
            "Native geometry post-processing",
            "Available",
            "Duplicate removal, tolerance simplification, endpoint joining, intersection routing/retrace, contour reversal, ordering, and transform statistics."),
        new(
            "Planner",
            "Native linear and crosshatch fill",
            "Available",
            "Closed-region even-odd scanline clipping, shape/auto source, density caps, and hatch statistics; advanced patterns and image tone fall back to Python."),
        new(
            "Planner",
            "Native geometry, fill, and kinematics",
            "Planned",
            "Port only behind parity tests; the Python result remains the reference."),
        new(
            "Planner",
            "Compensation, registration, and motion guards",
            "Planned",
            "Preserve A motor-degree, M3/M5, P100, reach, and tolerance contracts."),
        new(
            "Preview",
            "Generated G-code review and playback",
            "Available",
            "Saved G-code is read back into the shared motion model and projected as read-only completed/pending path playback with X/Y/A position and progress."),
        new(
            "Device",
            "Embedded web HMI",
            "Available",
            "WebView2 hosts the existing HMI frontend at a configurable URL."),
        new(
            "Device",
            "Upload and start print",
            "Client available / start locked",
            "Typed Windows client supports leased upload, validation, and preflight; Start requires real hardware authority and fresh safe state."),
        new(
            "Inspection",
            "Post-print capture and calibration sync",
            "Planned",
            "Windows analysis and Pi approval/revert workflow remain separate.")
    ];
}
