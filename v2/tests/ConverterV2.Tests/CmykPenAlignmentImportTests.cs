using System.IO;
using ConverterV2.Host.Services;
using ConverterV2.Host.ViewModels;
using ConverterV2.NativePlanning;

namespace ConverterV2.Tests;

public sealed class CmykPenAlignmentImportTests
{
    [Fact]
    public void Measurement_import_converts_displacement_to_opposite_correction()
    {
        var measurement =
            CmykPenAlignmentMeasurementService.Load(
                MeasurementPath);

        Assert.Equal("Example pen alignment", measurement.Name);
        Assert.Equal("cyan", measurement.ReferenceChannel);
        Assert.Equal(1, measurement.SchemaVersion);
        Assert.Equal(
            0.42,
            measurement.MeasuredDisplacementsMm.Magenta.Xmm);
        Assert.Equal(
            -0.18,
            measurement.MeasuredDisplacementsMm.Magenta.Ymm);

        var corrections =
            CmykPenAlignmentMeasurementService.ToCorrections(
                measurement);

        Assert.Equal(0.0, corrections.Cyan.Xmm);
        Assert.Equal(0.0, corrections.Cyan.Ymm);
        Assert.Equal(-0.42, corrections.Magenta.Xmm);
        Assert.Equal(0.18, corrections.Magenta.Ymm);
        Assert.Equal(0.25, corrections.Yellow.Xmm);
        Assert.Equal(-0.10, corrections.Yellow.Ymm);
        Assert.Equal(-0.50, corrections.Black.Xmm);
        Assert.Equal(-0.75, corrections.Black.Ymm);
    }

    [Fact]
    public void Measurement_validation_rejects_bad_reference_and_values()
    {
        var measurement =
            CmykPenAlignmentMeasurementService.Load(
                MeasurementPath);

        Assert.Throws<InvalidDataException>(
            () => CmykPenAlignmentMeasurementService.Validate(
                measurement with
                {
                    SchemaVersion = 2
                }));
        Assert.Throws<InvalidDataException>(
            () => CmykPenAlignmentMeasurementService.Validate(
                measurement with
                {
                    ReferenceChannel = "magenta"
                }));
        Assert.Throws<InvalidDataException>(
            () => CmykPenAlignmentMeasurementService.Validate(
                measurement with
                {
                    MeasuredDisplacementsMm =
                        measurement.MeasuredDisplacementsMm with
                        {
                            Cyan =
                                new CmykPenAlignmentDisplacement(
                                    0.01,
                                    0.0)
                        }
                }));
        Assert.Throws<InvalidDataException>(
            () => CmykPenAlignmentMeasurementService.Validate(
                measurement with
                {
                    MeasuredDisplacementsMm =
                        measurement.MeasuredDisplacementsMm with
                        {
                            Black =
                                new CmykPenAlignmentDisplacement(
                                    21.0,
                                    0.0)
                        }
                }));

        var directory = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-cmyk-alignment-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(
                directory,
                "broken.cmyk-alignment.json");
            File.WriteAllText(path, "{ \"name\": \"broken\"");
            Assert.Throws<InvalidDataException>(
                () => CmykPenAlignmentMeasurementService.Load(
                    path));

            File.WriteAllText(
                path,
                """
                {
                  "name": "missing schema",
                  "referenceChannel": "cyan",
                  "measuredDisplacementsMm": {
                    "cyan": { "xmm": 0, "ymm": 0 },
                    "magenta": { "xmm": 0.4, "ymm": 0 },
                    "yellow": { "xmm": 0, "ymm": 0 },
                    "black": { "xmm": 0, "ymm": 0 }
                  }
                }
                """);
            Assert.Throws<InvalidDataException>(
                () => CmykPenAlignmentMeasurementService.Load(
                    path));

            File.WriteAllText(
                path,
                """
                {
                  "schemaVersion": 1,
                  "name": "unknown field",
                  "referenceChannel": "cyan",
                  "unexpected": true,
                  "measuredDisplacementsMm": {
                    "cyan": { "xmm": 0, "ymm": 0 },
                    "magenta": { "xmm": 0.4, "ymm": 0 },
                    "yellow": { "xmm": 0, "ymm": 0 },
                    "black": { "xmm": 0, "ymm": 0 }
                  }
                }
                """);
            Assert.Throws<InvalidDataException>(
                () => CmykPenAlignmentMeasurementService.Load(
                    path));

            File.WriteAllText(
                path,
                """
                {
                  "schemaVersion": 1,
                  "name": "missing black",
                  "referenceChannel": "cyan",
                  "measuredDisplacementsMm": {
                    "cyan": { "xmm": 0, "ymm": 0 },
                    "magenta": { "xmm": 0.4, "ymm": 0 },
                    "yellow": { "xmm": 0, "ymm": 0 }
                  }
                }
                """);
            Assert.Throws<InvalidDataException>(
                () => CmykPenAlignmentMeasurementService.Load(
                    path));

            File.WriteAllText(
                path,
                """
                {
                  "schemaVersion": 1,
                  "name": "missing y component",
                  "referenceChannel": "cyan",
                  "measuredDisplacementsMm": {
                    "cyan": { "xmm": 0, "ymm": 0 },
                    "magenta": { "xmm": 0.4, "ymm": 0 },
                    "yellow": { "xmm": 0, "ymm": 0 },
                    "black": { "xmm": 0 }
                  }
                }
                """);
            Assert.Throws<InvalidDataException>(
                () => CmykPenAlignmentMeasurementService.Load(
                    path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Imported_measurement_updates_offsets_with_one_preview_refresh()
    {
        var measurement =
            CmykPenAlignmentMeasurementService.Load(
                MeasurementPath);
        var cmyk = new CmykWorkspaceViewModel();
        cmyk.SetImage(@"C:\art\portrait.png");
        cmyk.PageWidthText = "180";
        cmyk.SetResult(
            new CmykWorkspaceExportResult(
                @"C:\out\old-set.json",
                [@"C:\out\old.gcode"],
                CmykWorkspaceMotionMode.SharedRotatingA,
                CmykFixedAngleScreenStyle.Rectilinear,
                "old",
                1,
                2,
                1));
        var previewEvents =
            new List<CmykPreviewRequestedEventArgs>();
        cmyk.PreviewRequested += (_, args) =>
            previewEvents.Add(args);

        Assert.True(
            cmyk.TryApplyMeasuredAlignment(
                measurement,
                out var error),
            error);

        Assert.Equal("0", cmyk.CyanOffsetXText);
        Assert.Equal("0", cmyk.CyanOffsetYText);
        Assert.Equal("-0.42", cmyk.MagentaOffsetXText);
        Assert.Equal("0.18", cmyk.MagentaOffsetYText);
        Assert.Equal("0.25", cmyk.YellowOffsetXText);
        Assert.Equal("-0.1", cmyk.YellowOffsetYText);
        Assert.Equal("-0.5", cmyk.BlackOffsetXText);
        Assert.Equal("-0.75", cmyk.BlackOffsetYText);
        Assert.Equal("180", cmyk.PageWidthText);
        Assert.False(cmyk.HasResult);
        Assert.Contains(
            "opposite-sign XY corrections",
            cmyk.StatusText,
            StringComparison.Ordinal);
        Assert.Single(previewEvents);
        Assert.True(previewEvents[0].RegenerateGeometry);
    }

    [Fact]
    public void Import_command_is_gated_while_export_is_busy()
    {
        var cmyk = new CmykWorkspaceViewModel();

        Assert.True(
            cmyk.ImportMeasuredOffsetsCommand.CanExecute(null));

        cmyk.SetGenerating("Working");
        Assert.False(
            cmyk.ImportMeasuredOffsetsCommand.CanExecute(null));

        cmyk.SetFailure("Stopped");
        Assert.True(
            cmyk.ImportMeasuredOffsetsCommand.CanExecute(null));
    }

    private static string MeasurementPath =>
        Path.Combine(
            FixturePaths.Directory,
            "cmyk-pen-alignment-measurement.json");
}
