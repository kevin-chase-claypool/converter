using System.IO;
using ConverterV2.Domain.Primitives;
using ConverterV2.Host.Services;
using ConverterV2.Host.ViewModels;
using ConverterV2.NativePlanning;

namespace ConverterV2.Tests;

public sealed class CmykPenAlignmentImportTests
{
    [Fact]
    public void Measurement_import_rotates_displacement_into_each_fixed_bed_frame()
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
        Assert.Equal(
            0.005571274258693887,
            corrections.Magenta.Xmm,
            12);
        Assert.Equal(
            0.4569124214804566,
            corrections.Magenta.Ymm,
            12);
        Assert.Equal(
            0.1927015398913127,
            corrections.Yellow.Xmm,
            12);
        Assert.Equal(
            -0.18805881134240113,
            corrections.Yellow.Ymm,
            12);
        Assert.Equal(-0.50, corrections.Black.Xmm);
        Assert.Equal(-0.75, corrections.Black.Ymm);
    }

    [Fact]
    public void Fixed_angle_import_cancels_a_machine_frame_pen_tip_displacement()
    {
        var measurement =
            CmykPenAlignmentMeasurementService.Load(
                MeasurementPath);
        var corrections =
            CmykPenAlignmentMeasurementService.ToCorrections(
                measurement);
        var bedAngles = new Dictionary<CmykChannel, double>
        {
            [CmykChannel.Cyan] = 45.0,
            [CmykChannel.Magenta] = 67.5,
            [CmykChannel.Yellow] = 22.5,
            [CmykChannel.Black] = 0.0
        };
        var physicalDisplacements = new Dictionary<
            CmykChannel,
            (double X, double Y)>
        {
            [CmykChannel.Cyan] = (0.0, 0.0),
            [CmykChannel.Magenta] = (0.42, -0.18),
            [CmykChannel.Yellow] = (-0.25, 0.10),
            [CmykChannel.Black] = (0.50, 0.75)
        };
        var applied = new Dictionary<
            CmykChannel,
            CmykWorkspacePenOffset>
        {
            [CmykChannel.Cyan] = corrections.Cyan,
            [CmykChannel.Magenta] = corrections.Magenta,
            [CmykChannel.Yellow] = corrections.Yellow,
            [CmykChannel.Black] = corrections.Black
        };
        foreach (var channel in CmykSetContract.Channels)
        {
            var radians = bedAngles[channel] * Math.PI / 180.0;
            var cosine = Math.Cos(radians);
            var sine = Math.Sin(radians);
            var displacement = physicalDisplacements[channel];
            var paperTipError = new Point2(
                (cosine * displacement.X) +
                (sine * displacement.Y),
                (-sine * displacement.X) +
                (cosine * displacement.Y));
            var paperCorrection = new Point2(
                applied[channel].Xmm,
                applied[channel].Ymm);
            Assert.Equal(0.0, paperTipError.X + paperCorrection.X, 12);
            Assert.Equal(0.0, paperTipError.Y + paperCorrection.Y, 12);
        }
    }

    [Fact]
    public void Yellow_reference_keeps_yellow_zero_and_corrects_cyan()
    {
        var source =
            CmykPenAlignmentMeasurementService.Load(
                MeasurementPath);
        var measurement = source with
        {
            ReferenceChannel = "yellow",
            MeasuredDisplacementsMm =
                source.MeasuredDisplacementsMm with
                {
                    Cyan =
                        new CmykPenAlignmentDisplacement(
                            0.2,
                            -0.1),
                    Yellow =
                        new CmykPenAlignmentDisplacement(
                            0.0,
                            0.0)
                }
        };

        var corrections =
            CmykPenAlignmentMeasurementService.ToCorrections(
                measurement);

        Assert.Equal(-0.07071067811865477, corrections.Cyan.Xmm, 12);
        Assert.Equal(0.21213203435596428, corrections.Cyan.Ymm, 12);
        Assert.Equal(
            0.005571274258693887,
            corrections.Magenta.Xmm,
            12);
        Assert.Equal(
            0.4569124214804566,
            corrections.Magenta.Ymm,
            12);
        Assert.Equal(0.0, corrections.Yellow.Xmm);
        Assert.Equal(0.0, corrections.Yellow.Ymm);
        Assert.Equal(-0.50, corrections.Black.Xmm);
        Assert.Equal(-0.75, corrections.Black.Ymm);
    }

    [Fact]
    public void Yellow_reference_import_updates_cyan_and_reports_its_reference()
    {
        var source =
            CmykPenAlignmentMeasurementService.Load(
                MeasurementPath);
        var measurement = source with
        {
            ReferenceChannel = "yellow",
            MeasuredDisplacementsMm =
                source.MeasuredDisplacementsMm with
                {
                    Cyan =
                        new CmykPenAlignmentDisplacement(
                            0.2,
                            -0.1),
                    Yellow =
                        new CmykPenAlignmentDisplacement(
                            0.0,
                            0.0)
                }
        };
        var cmyk = new CmykWorkspaceViewModel();
        cmyk.SetImage(@"C:\art\portrait.png");

        Assert.True(
            cmyk.TryApplyMeasuredAlignment(
                measurement,
                out var error),
            error);

        Assert.Equal(
            "-0.0707106781",
            cmyk.CyanOffsetXText);
        Assert.Equal(
            "0.2121320344",
            cmyk.CyanOffsetYText);
        Assert.Equal("0", cmyk.YellowOffsetXText);
        Assert.Equal("0", cmyk.YellowOffsetYText);
        Assert.Contains(
            "relative to yellow",
            cmyk.StatusText,
            StringComparison.Ordinal);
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
        Assert.Equal(
            "0.0055712743",
            cmyk.MagentaOffsetXText);
        Assert.Equal(
            "0.4569124215",
            cmyk.MagentaOffsetYText);
        Assert.Equal(
            "0.1927015399",
            cmyk.YellowOffsetXText);
        Assert.Equal(
            "-0.1880588113",
            cmyk.YellowOffsetYText);
        Assert.Equal("-0.5", cmyk.BlackOffsetXText);
        Assert.Equal("-0.75", cmyk.BlackOffsetYText);
        Assert.Equal("180", cmyk.PageWidthText);
        Assert.False(cmyk.HasResult);
        Assert.Contains(
            "fixed-angle",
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
