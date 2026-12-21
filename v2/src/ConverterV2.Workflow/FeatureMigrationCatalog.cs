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
            "Typed geometry, embedded OpenGL preview, diagnostics, pan, zoom, and a 0.15 mm editable production pen default with 1000/3000 mm/min draw/travel defaults."),
        new(
            "Generators",
            "20 Python generator tools",
            "Partial",
            "CMYK is available as a native Prepare tool alongside Convert; photo tracing, Picture2Plotter, line draw, patterns, text, 3D, path cleanup, and the remaining generator tabs are still migration work."),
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
            "Workflow",
            "Native CMYK desktop export workspace",
            "Available",
            "Prepare-stage CMYK tool with a 0.95 mm editable Tombow pen default, subtractive multiply ink preview by default, optional red pen-motion overlay off by default, ink visibility controls, luminance sharpening, black-only neutral-shadow cleanup, measured ink-transmittance profile import, per-ink registration offsets, measured pen-alignment import, versioned workspace presets, native tone/separation and screen-specific tuning, shared rotating-A or fixed-angle routing, raw or row-locked compensation choice, per-stage export progress with safe cancellation, four-program publication, and output-folder handoff."),
        new(
            "Planner",
            "Typed settings and profile round-trip",
            "Available",
            "Grouped C# settings, profile validation/persistence, derived registration plan, and a flat validated Python settings document."),
        new(
            "Planner",
            "Native fixed and rotating planner",
            "Available",
            "Manual source-page placement, fixed/rTheta/tangent motion, M3/M5/P115, geometry preparation, basic fill, raw bed compensation, reach guards, motion events, and G-code; unsupported features fall back to Python."),
        new(
            "Planner",
            "Native rTheta, DP, and greedy resolvers",
            "Available",
            "Optimized motion supports axis-cost rTheta, Viterbi DP, and greedy candidates with smoothing, center hold, and hard bed-step enforcement."),
        new(
            "Planner",
            "Native geometry post-processing",
            "Available",
            "Duplicate removal, tolerance simplification, endpoint joining, intersection routing/retrace, contour reversal, ordering, and transform statistics."),
        new(
            "Planner",
            "Native shape fills through synthetic terrain",
            "Available",
            "Closed-region clipping for line/Wave/lattice fill, concentric insets, gyroid crossings, deterministic gradient-noise terrain contours, and rendered-tone sine gradients from SVG or raster sources; other image-tone pattern families still fall back to Python."),
        new(
            "Planner",
            "Native CMYK set audit and publication",
            "Available",
            "Four-channel G-code identity, frame/reach/profile checks, registration-mark recovery through raw or row-locked compensation inversion, pen-offset application, registration residuals, and rollback-safe four-file plus manifest publication."),
        new(
            "Planner",
            "Native CMYK image preparation and separation",
            "Available",
            "Raster decode, EXIF orientation, alpha-over-paper, page fit, bounded resampling, auto levels, luminance unsharp masking, saturation/contrast/brightness, depth/paper masks, composite-aware RGB-to-CMYK separation with nominal or measured ink transmittances, post-separation k-only neutral-shadow cleanup, and all current channel-screen families are native."),
        new(
            "Planner",
            "Native CMYK rectilinear screen",
            "Available",
            "Page-space nearest-pixel tone sampling, adaptive tone-driven row pitch, ink-floor runs, and blank-safe serpentine chaining for one CMYK channel."),
        new(
            "Planner",
            "Native CMYK lines and crosshatch screens",
            "Available",
            "Shared native row-run engine for adaptive parallel lines and level-stacked crosshatch families with bounded blank-safe connectors and minimum connection savings."),
        new(
            "Planner",
            "Native CMYK halftone screen",
            "Available",
            "Fixed-pitch area-proportional circles or solid-reading spirals, maximum-mark pitch inflation, dot scaling, and deterministic one-to-three-pass overdraw."),
        new(
            "Planner",
            "Native CMYK field-contour screens",
            "Available",
            "Tone-elevation contours and tone-modulated gyroid fields with calibrated level ladders, box blur where required, marching squares, density thinning, and exact segment stitching."),
        new(
            "Planner",
            "Native CMYK stipple and TSP screens",
            "Available",
            "Seeded Python-compatible Poisson-disc stipple points, bounded attempt and point caps, dot marks, greedy nearest-neighbor TSP ordering, and deterministic overdraw."),
        new(
            "Planner",
            "Native CMYK Wave screens",
            "Available",
            "Python-compatible waves, waves_even, waves_fixed, waves_fidelity, and legacy waves_zero geometry with per-row tone response, shared carriers, fixed-baseline nesting, deterministic fidelity density, white-paper gating, exact segment clearance, cancellation, and row metadata for rotating-A planning."),
        new(
            "Planner",
            "Native fixed-angle CMYK program set",
            "Available",
            "Four rectilinear, lines, crosshatch, halftone, gyroid, contour, stipple, TSP, or Wave channels with absolute pen offsets, shared corner crosses, fixed per-ink bed pre-rotation, audit-compatible G-code headers, raw compensation, internal registration audit, and direct publisher handoff."),
        new(
            "Planner",
            "Native shared rotating-A CMYK program set",
            "Available",
            "One coordinate-addressable shared theta(paper X) trajectory across all four screened channels, Python-parity rTheta/DP/greedy/tangent/fixed guide selection, prescribed-theta rotating motion with polar/compensation subdivision, raw or per-ink row-locked compensation, shared corner registration, audit-compatible G-code, and publisher trajectory evidence."),
        new(
            "Planner",
            "Advanced native planner parity",
            "Partial",
            "Four-angle cross-ink compensation projection sets, all current non-tone shape fills, image-tone sine_gradient, CMYK image preparation/separation, every screen family in fixed-angle sets, ordinary-screen shared rotating-A sets, and CMYK set audit/publication are native; sharpening/k-only cleanup, the remaining image-tone fills, generators, and full theta-aware contour scheduling remain Python behavior."),
        new(
            "Planner",
            "Bed compensation and motion guards",
            "Partially available",
            "Raw profiles, row-locked Wave projection, and coordinated four-angle projection sets are native with angular bed-frame interpolation, compensation-aware subdivision, and reach reserves; P100 remains the registration owner."),
        new(
            "Preview",
            "Generated G-code review and playback",
            "Available",
            "Preview or saved G-code is read back into the shared motion model and projected as read-only completed/pending path playback with X/Y/A position and progress."),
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
