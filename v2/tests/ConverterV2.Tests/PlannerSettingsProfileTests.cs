using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class PlannerSettingsProfileTests
{
    [Fact]
    public void Default_profile_matches_the_python_default_settings_mapping()
    {
        using var baseline = JsonDocument.Parse(
            File.ReadAllText(
                Path.Combine(FixturePaths.Directory, "python-parity-baseline.json")));
        var expected = JsonNode.Parse(
            baseline.RootElement
                .GetProperty("defaultSettingsProfile")
                .GetRawText())!;
        var profile = PlannerSettingsProfiles.CreateDefault(
            PlannerSettingsProfiles.DefaultCompensationProfile);

        var resolved = PlannerSettingsProfiles.ResolveForPython(profile);
        var actual = JsonSerializer.SerializeToNode(resolved.Values)!;

        Assert.Equal(expected.AsObject().Count, actual.AsObject().Count);
        Assert.True(
            JsonNode.DeepEquals(expected, actual),
            $"C# default settings differ from Python.{Environment.NewLine}" +
            $"Expected: {expected.ToJsonString()}{Environment.NewLine}" +
            $"Actual: {actual.ToJsonString()}");
    }

    [Fact]
    public void Production_default_uses_v2_tool_pen_and_draw_rate()
    {
        var profile = PlannerSettingsProfiles.CreateProductionDefault(
            Path.Combine(
                RepositoryPaths.Root,
                PlannerSettingsProfiles.DefaultCompensationProfile));

        Assert.Equal(
            PlannerSettingsProfiles.ProductionPenDiameterMm,
            profile.Settings.Pen.DiameterMm);
        Assert.Equal(0.15, profile.Settings.Pen.DiameterMm);
        Assert.Equal(
            PlannerSettingsProfiles.ProductionFeedRateMmPerMinute,
            profile.Settings.Motion.FeedRateMmPerMinute);
        Assert.Equal(
            1000.0,
            profile.Settings.Theta.TangentialSpeedMmPerMinute);
        Assert.Equal(
            PlannerSettingsProfiles.ProductionTravelRateMmPerMinute,
            profile.Settings.Motion.TravelRateMmPerMinute);
    }

    [Fact]
    public async Task Production_default_reaches_python_with_updated_pen_and_feed()
    {
        var profile = PlannerSettingsProfiles.CreateProductionDefault(
            Path.Combine(
                RepositoryPaths.Root,
                PlannerSettingsProfiles.DefaultCompensationProfile));
        var bridge = new PythonPlannerBridge(
            RepositoryPaths.Python313Executable,
            Path.Combine(
                RepositoryPaths.Root,
                "software",
                "svg_to_gcode.pyw"),
            Path.Combine(
                RepositoryPaths.Root,
                "software"));
        var temporaryDirectory = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-production-profile-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryDirectory);
        try
        {
            var outputPath = Path.Combine(
                temporaryDirectory,
                "sample.gcode");
            var result = await bridge.PlanAsync(
                new PlanningRequest(
                    FixturePaths.Svg("sample.svg"),
                    outputPath,
                    SettingsProfile: profile),
                TestContext.Current.CancellationToken);

            Assert.True(result.Succeeded, result.StandardError);
            var gcode = await File.ReadAllTextAsync(
                outputPath,
                TestContext.Current.CancellationToken);
            Assert.Contains(
                "feed 1000.0 mm/min",
                gcode,
                StringComparison.Ordinal);
            Assert.Contains(
                "pen 0.15 mm",
                gcode,
                StringComparison.Ordinal);
            Assert.Contains(
                "travel 3000.0 mm/min",
                gcode,
                StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(
                temporaryDirectory,
                recursive: true);
        }
    }

    [Fact]
    public void Profile_save_and_load_preserve_the_resolved_fingerprint()
    {
        var profile = PlannerSettingsProfiles.CreateDefault(
            PlannerSettingsProfiles.DefaultCompensationProfile) with
        {
            ProfileId = "paper-letter",
            DisplayName = "Letter portrait",
            Settings = PlannerSettingsProfiles.CreateDefault().Settings with
            {
                Artwork = new PlannerArtworkSettings
                {
                    FitMode = PlannerFitMode.Inside,
                    PaperPreset = PlannerPaperPreset.LetterPortrait,
                    ToleranceMm = 0.15
                },
                Motion = new PlannerMotionSettings
                {
                    FeedRateMmPerMinute = 650.0,
                    TravelRateMmPerMinute = 2800.0
                },
                Theta = new PlannerThetaSettings
                {
                    Mode = PlannerBedMotionMode.Fixed,
                    OffsetDegrees = 22.5
                }
            },
            GeneratorRecipes =
            [
                new GeneratorRecipe
                {
                    GeneratorId = "snowflake",
                    Values = new Dictionary<string, JsonElement>
                    {
                        ["seed"] = JsonSerializer.SerializeToElement(17),
                        ["arms"] = JsonSerializer.SerializeToElement(6)
                    }
                }
            ]
        };
        var expected = PlannerSettingsProfiles.ResolveForPython(profile);
        var path = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-profile-{Guid.NewGuid():N}.json");

        try
        {
            PlannerSettingsProfiles.Save(profile, path);
            var loaded = PlannerSettingsProfiles.Load(path);
            var actual = PlannerSettingsProfiles.ResolveForPython(loaded);

            Assert.Equal(expected.Fingerprint, actual.Fingerprint);
            Assert.Equal(expected.SettingsJson, actual.SettingsJson);
            var recipe = Assert.Single(loaded.GeneratorRecipes);
            Assert.Equal("snowflake", recipe.GeneratorId);
            Assert.Equal(17, recipe.Values["seed"].GetInt32());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Registration_plan_is_derived_from_bed_motion_without_a_parallel_setting()
    {
        var fixedSettings = new PlannerSettings
        {
            Theta = new PlannerThetaSettings
            {
                Mode = PlannerBedMotionMode.Fixed
            }
        };
        var rotarySettings = new PlannerSettings
        {
            Theta = new PlannerThetaSettings
            {
                Mode = PlannerBedMotionMode.Optimized
            }
        };

        var fixedPlan = fixedSettings.ResolveRegistrationPlan();
        var rotaryPlan = rotarySettings.ResolveRegistrationPlan();

        Assert.Equal(PlannerRegistrationPlanKind.CenterOnly, fixedPlan.Kind);
        Assert.False(fixedPlan.RequiresOuterIndex);
        Assert.Equal("G65 P111 -> G65 P100 Q3", fixedPlan.MacroSequence);
        Assert.Equal(PlannerRegistrationPlanKind.CenterAndOuterIndex, rotaryPlan.Kind);
        Assert.True(rotaryPlan.RequiresOuterIndex);
        Assert.Equal("G65 P113", rotaryPlan.MacroSequence);
    }

    [Fact]
    public void Invalid_safety_combinations_are_rejected_before_python_starts()
    {
        var profile = PlannerSettingsProfiles.CreateDefault() with
        {
            Settings = PlannerSettingsProfiles.CreateDefault().Settings with
            {
                Pen = new PlannerPenSettings
                {
                    IncludeZ = true,
                    ToolheadStatusHandshake = true
                }
            }
        };

        var exception = Assert.Throws<InvalidDataException>(
            () => PlannerSettingsProfiles.Validate(profile));

        Assert.Contains("M3/M5", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Duplicate_generator_recipes_are_rejected()
    {
        var profile = PlannerSettingsProfiles.CreateDefault() with
        {
            GeneratorRecipes =
            [
                new GeneratorRecipe { GeneratorId = "truchet" },
                new GeneratorRecipe { GeneratorId = "TRUCHET" }
            ]
        };

        var exception = Assert.Throws<InvalidDataException>(
            () => PlannerSettingsProfiles.Validate(profile));

        Assert.Contains("duplicated", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_profile_fields_are_rejected()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-invalid-profile-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(
                path,
                """
                {
                  "schemaVersion": 1,
                  "profileId": "invalid",
                  "displayName": "Invalid",
                  "unexpectedField": true
                }
                """);

            Assert.ThrowsAny<JsonException>(
                () => PlannerSettingsProfiles.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Typed_profile_round_trip_preserves_the_python_gcode_digest()
    {
        using var baseline = JsonDocument.Parse(
            File.ReadAllText(
                Path.Combine(FixturePaths.Directory, "python-parity-baseline.json")));
        var expected = baseline.RootElement
            .GetProperty("plannerScenarios")[0]
            .GetProperty("gcode")
            .GetProperty("sha256")
            .GetString();
        var profile = PlannerSettingsProfiles.CreateDefault(
            Path.Combine(
                RepositoryPaths.Root,
                PlannerSettingsProfiles.DefaultCompensationProfile));
        var bridge = new PythonPlannerBridge(
            RepositoryPaths.Python313Executable,
            Path.Combine(RepositoryPaths.Root, "software", "svg_to_gcode.pyw"),
            Path.Combine(RepositoryPaths.Root, "software"));
        var temporaryDirectory = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-settings-plan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryDirectory);

        try
        {
            var outputPath = Path.Combine(temporaryDirectory, "sample.gcode");
            var result = await bridge.PlanAsync(
                new PlanningRequest(
                    FixturePaths.Svg("sample.svg"),
                    outputPath,
                    SettingsProfile: profile),
                TestContext.Current.CancellationToken);

            Assert.True(result.Succeeded, result.StandardError);
            Assert.Equal(profile.ProfileId, result.SettingsProfileId);
            Assert.Equal(64, result.SettingsFingerprint?.Length);
            var canonical = string.Join(
                '\n',
                File.ReadLines(outputPath)) + "\n";
            var actual = Convert.ToHexStringLower(
                SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
            Assert.Equal(expected, actual);
        }
        finally
        {
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }
}
