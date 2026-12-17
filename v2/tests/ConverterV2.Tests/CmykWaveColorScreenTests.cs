using System.Drawing;
using System.Drawing.Drawing2D;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;

namespace ConverterV2.Tests;

public sealed class CmykWaveColorScreenTests
{
    [Fact]
    public void Color_match_rows_follow_channel_tone_and_sine_depth()
    {
        var prepared = Prepared(
            cyan: static (_, _) => 0.15,
            magenta: static (_, _) => 0.85,
            yellow: static (_, _) => 0.5,
            black: static (_, _) => 0.12,
            depth: static (_, _) => 0.8);
        var options = Options();

        var cyan = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            options,
            TestContext.Current.CancellationToken);
        var magenta = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Magenta,
            options,
            TestContext.Current.CancellationToken);
        var black = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Black,
            options,
            TestContext.Current.CancellationToken);

        Assert.Equal("waves_color", magenta.Stats.Style);
        var spans = magenta.Marks
            .Select(mark => Math.Abs(mark[^1].X - mark[0].X))
            .ToArray();
        Assert.Equal(
            magenta.Stats.CandidateRows,
            magenta.Marks.Count);
        Assert.True(
            spans.All(span => span >= 127.9),
            $"Expected rows to span the full non-white artwork; shortest was {spans.Min():0.###} mm.");
        Assert.True(
            magenta.Stats.DrawLengthMm >
            cyan.Stats.DrawLengthMm * 1.5,
            $"Cyan {cyan.Stats.DrawLengthMm:0.###} mm, magenta {magenta.Stats.DrawLengthMm:0.###} mm.");
        Assert.True(black.Stats.Marks > 0);
        Assert.True(
            magenta.Stats.DrawLengthMm >
            black.Stats.DrawLengthMm * 1.5,
            $"Black {black.Stats.DrawLengthMm:0.###} mm, magenta {magenta.Stats.DrawLengthMm:0.###} mm.");
        var sineMark = magenta.Rows
            .Select(row => row.Points)
            .First(mark => mark.Length >= 5);
        var verticalSpan =
            sineMark.Max(point => point.Y) -
            sineMark.Min(point => point.Y);
        Assert.True(
            verticalSpan > 0.1,
            $"Expected visible sine depth, observed {verticalSpan:0.###} mm.");
    }

    [Fact]
    public void Color_match_rows_are_emitted_in_serpentine_order()
    {
        var prepared = Prepared(
            cyan: static (_, _) => 0.65,
            magenta: static (_, _) => 0.65,
            yellow: static (_, _) => 0.65,
            black: static (_, _) => 0.65,
            depth: static (_, _) => 0.65);
        var result = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Black,
            Options() with
            {
                SpacingMm = 4.0,
                AngleDegrees = 0.0,
                RowClearanceMm = 1.0,
                WaveFrequencyVariation = 0.0,
                WavePeriodVariation = 0.0
            },
            TestContext.Current.CancellationToken);
        var marks = result.Marks;

        Assert.True(marks.Count >= 4);
        for (var index = 0; index < marks.Count; index++)
        {
            var leftToRight = marks[index][0].X < marks[index][^1].X;
            Assert.Equal(index % 2 == 0, leftToRight);
        }

        var rowSpan = marks.Average(mark =>
            Math.Abs(mark[^1].X - mark[0].X));
        var rowTravel = marks
            .Zip(
                marks.Skip(1),
                (first, second) => first[^1].DistanceTo(second[0]))
            .ToArray();
        var oneWayTravel = marks
            .Zip(
                marks.Skip(1),
                (first, second) =>
                    first.MaxBy(point => point.X)
                        .DistanceTo(
                            second.MinBy(point => point.X)))
            .Sum();
        Assert.All(
            rowTravel,
            distance => Assert.True(
                distance < rowSpan * 0.1,
                $"Inter-row travel {distance:0.###} mm was not local to the {rowSpan:0.###} mm row."));
        Assert.True(
            rowTravel.Sum() < oneWayTravel * 0.2,
            $"Serpentine travel {rowTravel.Sum():0.###} mm was not far below one-way travel {oneWayTravel:0.###} mm.");
        Assert.All(
            result.Rows,
            row => Assert.True(row.Points[0].X < row.Points[^1].X));
    }

    [Fact]
    public void White_source_pixels_are_the_only_sine_row_break()
    {
        var prepared = Prepared(
            cyan: static (_, _) => 0.4,
            magenta: static (_, _) => 0.7,
            yellow: static (_, _) => 0.5,
            black: static (_, _) => 0.3,
            depth: static (_, _) => 0.7,
            whiteMask: static (x, _) =>
                x is >= 30 and <= 33);

        var result = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Magenta,
            Options(),
            TestContext.Current.CancellationToken);

        Assert.Equal(
            result.Stats.CandidateRows * 2,
            result.Marks.Count);
        Assert.All(
            result.Rows.GroupBy(row => row.RowIndex),
            row => Assert.Equal(2, row.Count()));
    }

    [Fact]
    public void Uniform_tone_rows_share_equidistant_baselines_and_starting_phase()
    {
        var prepared = Prepared(
            cyan: static (_, _) => 0.65,
            magenta: static (_, _) => 0.65,
            yellow: static (_, _) => 0.65,
            black: static (_, _) => 0.65,
            depth: static (_, _) => 0.65);
        var result = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Black,
            Options() with
            {
                SpacingMm = 3.0,
                AngleDegrees = 0.0,
                RowClearanceMm = 1.0,
                WaveFrequencyVariation = 0.0,
                WavePeriodVariation = 0.0
            },
            TestContext.Current.CancellationToken);
        var startOffsets = result.Rows
            .Select(row =>
                row.Points[0].Y -
                row.BaselineMm.Y)
            .ToArray();
        var baselines = result.Rows
            .OrderBy(row => row.RowIndex)
            .Select(row => row.BaselineMm.Y)
            .ToArray();

        Assert.All(
            baselines
                .Zip(baselines.Skip(1), (first, second) => second - first),
            spacing => Assert.Equal(3.0, spacing, 9));
        Assert.All(
            startOffsets,
            offset => Assert.Equal(startOffsets[0], offset, 9));
    }

    [Fact]
    public void Shared_carrier_preserves_every_row_gap_for_uniform_tone()
    {
        var prepared = Prepared(
            cyan: static (_, _) => 0.65,
            magenta: static (_, _) => 0.65,
            yellow: static (_, _) => 0.65,
            black: static (_, _) => 0.65,
            depth: static (_, _) => 0.65);
        var options = Options() with
        {
            SpacingMm = 3.0,
            AngleDegrees = 0.0,
            RowClearanceMm = 1.0,
            WaveFrequencyVariation = 0.18,
            WavePeriodVariation = 0.0
        };
        var result = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Black,
            options,
            TestContext.Current.CancellationToken);
        var rows = result.Rows
            .Select(row => row.Points)
            .ToArray();

        foreach (var targetX in new[] { 18.0, 36.0, 64.0, 90.0, 108.0 })
        {
            var values = rows
                .Select(points =>
                    points.MinBy(point => Math.Abs(point.X - targetX)).Y)
                .Order()
                .ToArray();
            var gaps = values
                .Zip(
                    values.Skip(1),
                    (first, second) => second - first)
                .ToArray();
            Assert.Equal(3.0, gaps.Average(), 9);
            Assert.True(
                gaps.Max() - gaps.Min() < 1e-7,
                $"Rows converged or spread at x={targetX:0}: gap range {gaps.Max() - gaps.Min():0.###} mm.");
        }

        var peakX = rows[2]
            .Select((point, index) => (point, index))
            .Where(item =>
                item.index > 0 &&
                item.index < rows[2].Length - 1 &&
                item.point.Y >= rows[2][item.index - 1].Y &&
                item.point.Y >= rows[2][item.index + 1].Y)
            .Select(item => item.point.X)
            .ToArray();
        var peakSpacing = peakX
            .Zip(peakX.Skip(1), (first, second) => second - first)
            .ToArray();
        Assert.True(
            peakSpacing.Max() - peakSpacing.Min() > 0.1,
            "Shared carrier must vary its crest spacing across the image.");
    }

    [Fact]
    public void Color_match_coverage_tracks_the_separated_ink_field()
    {
        const int width = 64;
        const int height = 64;
        var prepared = Prepared(
            cyan: (x, _) => 0.22 + (0.70 * x / (width - 1.0)),
            magenta: (_, y) => 0.22 + (0.70 * y / (height - 1.0)),
            yellow: (x, y) =>
                0.24 +
                (0.64 *
                 (0.5 +
                  (0.5 *
                   Math.Sin((x * 0.17) + (y * 0.11))))),
            black: (x, y) =>
                0.50 +
                (0.28 *
                 Math.Sin((x * 0.23) - (y * 0.19))),
            depth: static (_, _) => 0.72);
        var options = Options() with
        {
            SpacingMm = 5.0,
            RowClearanceMm = 1.0
        };
        var angles = new Dictionary<CmykChannel, double>
        {
            [CmykChannel.Cyan] = 0.0,
            [CmykChannel.Magenta] = 0.0,
            [CmykChannel.Yellow] = 0.0,
            [CmykChannel.Black] = 0.0
        };
        var fidelity = new CmykWaveOptions
        {
            Style = CmykWaveStyle.WavesFidelity,
            SpacingMm = options.SpacingMm,
            DotScale = options.DotScale,
            PathToleranceMm = options.PathToleranceMm,
            PenDiameterMm = options.PenDiameterMm,
            RowClearanceMm = options.PenDiameterMm,
            RespectPaperMask = true,
            DepthSource = CmykWaveDepthSource.SceneDepth,
            WaveFrequencyVariation =
                options.WaveFrequencyVariation,
            WavePeriodPitches = options.WavePeriodPitches,
            WavePeriodVariation = options.WavePeriodVariation,
            WaveDepthIntensity = options.WaveDepthIntensity,
            FidelityDensityGain = options.FidelityDensityGain
        };
        var colorError = 0.0;
        var fidelityError = 0.0;
        foreach (var channel in CmykSetContract.Channels)
        {
            var colorMarks = CmykWaveColorScreen.Generate(
                prepared,
                channel,
                options with
                {
                    AngleDegrees = angles[channel],
                    RowClearanceMm =
                        options.PenDiameterMm + 0.05
                },
                TestContext.Current.CancellationToken).Marks;
            var fidelityMarks = CmykWaveScreen.Generate(
                prepared,
                channel,
                fidelity with
                {
                    AngleDegrees = angles[channel]
                },
                TestContext.Current.CancellationToken).Marks;
            colorError += CoverageError(
                colorMarks,
                prepared.Tones[channel],
                prepared.Geometry);
            fidelityError += CoverageError(
                fidelityMarks,
                prepared.Tones[channel],
                prepared.Geometry);
        }
        colorError /= CmykSetContract.Channels.Count;
        fidelityError /= CmykSetContract.Channels.Count;

        Assert.True(
            colorError < 0.25,
            $"Color-matched sine coverage error was {colorError:0.####}.");
        Assert.True(
            colorError < fidelityError * 0.80,
            $"Expected color-matched error {colorError:0.####} below fidelity error {fidelityError:0.####}.");
    }

    [Fact]
    public void Color_match_coverage_increases_monotonically_with_tone()
    {
        var options = Options() with
        {
            SpacingMm = 5.0,
            RowClearanceMm = 1.0
        };
        var coverages = new List<double>();
        foreach (var expected in new[] { 0.10, 0.50, 0.90 })
        {
            var prepared = Prepared(
                cyan: (_, _) => expected,
                magenta: (_, _) => expected,
                yellow: (_, _) => expected,
                black: (_, _) => expected,
                depth: static (_, _) => 0.7);
            var result = CmykWaveColorScreen.Generate(
                prepared,
                CmykChannel.Magenta,
                options,
                TestContext.Current.CancellationToken);
            CoverageError(
                result.Marks,
                prepared.Tones[CmykChannel.Magenta],
                prepared.Geometry,
                out var covered);
            coverages.Add(covered);
        }

        Assert.True(coverages[0] >= 0.08);
        Assert.True(coverages[1] > coverages[0] + 0.15);
        Assert.True(coverages[2] > coverages[1] + 0.08);
    }

    [Fact]
    public void Low_but_needed_rows_remain_continuous_and_on_the_fixed_lattice()
    {
        var prepared = Prepared(
            cyan: static (_, _) => 0.20,
            magenta: static (_, _) => 0.20,
            yellow: static (_, _) => 0.20,
            black: static (_, _) => 0.20,
            depth: static (_, _) => 0.5);
        var result = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            Options(),
            TestContext.Current.CancellationToken);

        Assert.Equal(
            result.Stats.CandidateRows,
            result.Marks.Count);
        Assert.All(
            result.Marks,
            mark => Assert.True(
                Math.Abs(mark[^1].X - mark[0].X) >= 127.9));
        Assert.True(
            result.Rows
                .Select(row =>
                    row.Points.Max(point => point.Y) -
                    row.Points.Min(point => point.Y))
                .Min() > 0.30,
            "Low-tone rows flattened instead of retaining the fixed envelope.");
    }

    [Fact]
    public void Channel_below_ink_floor_is_not_drawn()
    {
        var prepared = Prepared(
            cyan: static (_, _) => 0.05,
            magenta: static (_, _) => 0.05,
            yellow: static (_, _) => 0.05,
            black: static (_, _) => 0.05,
            depth: static (_, _) => 0.5);
        var result = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            Options(),
            TestContext.Current.CancellationToken);

        Assert.Empty(result.Marks);
        Assert.True(result.Stats.CandidateRows > 0);
    }

    [Fact]
    public void Unneeded_channel_regions_split_rows_without_moving_them()
    {
        var prepared = Prepared(
            cyan: static (_, _) => 0.40,
            magenta: static (_, _) => 0.40,
            yellow: static (_, _) => 0.40,
            black: static (_, _) => 0.40,
            depth: static (_, _) => 0.40);
        var blanked = Prepared(
            cyan: (x, _) => x is >= 32 and <= 47 ? 0.0 : 0.40,
            magenta: (x, _) => x is >= 32 and <= 47 ? 0.0 : 0.40,
            yellow: (x, _) => x is >= 32 and <= 47 ? 0.0 : 0.40,
            black: (x, _) => x is >= 32 and <= 47 ? 0.0 : 0.40,
            depth: static (_, _) => 0.40);
        var options = Options() with
        {
            SpacingMm = 5.0,
            AngleDegrees = 0.0,
            RowClearanceMm = 1.0
        };
        var full = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Black,
            options,
            TestContext.Current.CancellationToken);
        var split = CmykWaveColorScreen.Generate(
            blanked,
            CmykChannel.Black,
            options,
            TestContext.Current.CancellationToken);

        Assert.Equal(
            split.Stats.CandidateRows * 2,
            split.Marks.Count);
        Assert.DoesNotContain(
            split.Rows.SelectMany(row => row.Points),
            point => point.X is > 68.0 and < 92.0);
        foreach (var row in split.Rows)
        {
            var baseline = full.Rows
                .Single(item => item.RowIndex == row.RowIndex)
                .BaselineMm;
            Assert.Equal(baseline, row.BaselineMm);
        }
    }

    [Fact]
    public void All_channels_use_fixed_single_band_lattices_without_tone_deletion()
    {
        var prepared = Prepared(
            cyan: static (_, _) => 0.20,
            magenta: static (_, _) => 0.20,
            yellow: static (_, _) => 0.20,
            black: static (_, _) => 0.20,
            depth: static (_, _) => 0.5);
        var options = Options() with
        {
            SpacingMm = 4.0,
            AngleDegrees = 0.0,
            RowClearanceMm = 1.0
        };

        double[] BaselineGaps(CmykChannel channel)
        {
            var result = CmykWaveColorScreen.Generate(
                prepared,
                channel,
                options,
                TestContext.Current.CancellationToken);
            Assert.Equal(
                result.Stats.CandidateRows,
                result.Rows
                    .Select(row => row.RowIndex)
                    .Distinct()
                    .Count());
            return result.Rows
                .Select(row => Math.Round(
                    row.BaselineMm.Y,
                    9))
                .Distinct()
                .Order()
                .ToArray()
                .Zip(
                    result.Rows
                        .Select(row => Math.Round(
                            row.BaselineMm.Y,
                            9))
                        .Distinct()
                        .Order()
                        .Skip(1),
                    (first, second) => second - first)
                .ToArray();
        }

        foreach (var channel in CmykSetContract.Channels)
        {
            Assert.All(
                BaselineGaps(channel),
                gap => Assert.Equal(4.0, gap, 9));
        }
    }

    [Fact]
    public void Fixed_row_envelope_respects_pen_clearance_budget()
    {
        var prepared = Prepared(
            cyan: static (_, _) => 0.90,
            magenta: static (_, _) => 0.90,
            yellow: static (_, _) => 0.90,
            black: static (_, _) => 0.90,
            depth: static (_, _) => 0.90);
        var result = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Black,
            Options() with
            {
                SpacingMm = 4.0,
                AngleDegrees = 0.0,
                RowClearanceMm = 1.0
            },
            TestContext.Current.CancellationToken);
        var excursions = result.Rows
            .Select(row =>
                row.Points.Max(point =>
                    Math.Abs(
                        point.Y -
                        row.BaselineMm.Y)))
            .ToArray();

        Assert.InRange(
            excursions.Min(),
            1.439,
            1.440001);
        Assert.InRange(
            excursions.Max(),
            1.439,
            1.440001);
    }

    [Fact]
    public void Mask_splits_do_not_reset_or_shift_row_phase()
    {
        var full = Prepared(
            cyan: static (_, _) => 0.65,
            magenta: static (_, _) => 0.65,
            yellow: static (_, _) => 0.65,
            black: static (_, _) => 0.65,
            depth: static (_, _) => 0.65);
        var broken = Prepared(
            cyan: static (_, _) => 0.65,
            magenta: static (_, _) => 0.65,
            yellow: static (_, _) => 0.65,
            black: static (_, _) => 0.65,
            depth: static (_, _) => 0.65,
            whiteMask: static (x, _) =>
                x is >= 30 and <= 33);
        var options = Options() with
        {
            SpacingMm = 5.0,
            AngleDegrees = 0.0,
            RowClearanceMm = 1.0
        };
        var fullResult = CmykWaveColorScreen.Generate(
            full,
            CmykChannel.Black,
            options,
            TestContext.Current.CancellationToken);
        var brokenResult = CmykWaveColorScreen.Generate(
            broken,
            CmykChannel.Black,
            options,
            TestContext.Current.CancellationToken);
        var splitRow = brokenResult.Rows
            .First(row =>
                row.Points.Length > 5 &&
                row.Points[0].X > 66.0);
        var fullRow = fullResult.Rows.Single(row =>
            row.RowIndex == splitRow.RowIndex);
        var probe = splitRow.Points[0];
        var matching = fullRow.Points.MinBy(point =>
            Math.Abs(point.X - probe.X));

        Assert.Equal(probe.X, matching.X, 9);
        Assert.Equal(probe.Y, matching.Y, 9);
    }

    [Fact]
    public void Horizontal_detail_changes_frequency_without_pulling_depth()
    {
        var prepared = Prepared(
            cyan: (x, _) => x < 32 ? 0.35 : 0.65,
            magenta: static (_, _) => 0.5,
            yellow: static (_, _) => 0.5,
            black: static (_, _) => 0.5,
            depth: static (_, _) => 0.6);
        var result = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            Options() with
            {
                SpacingMm = 8.0,
                AngleDegrees = 0.0,
                RowClearanceMm = 1.0
            },
            TestContext.Current.CancellationToken);
        var row = result.Rows
            .Where(item => item.Points.Length > 20)
            .OrderByDescending(item => item.Points.Length)
            .First();
        var baselineY = row.BaselineMm.Y;
        var leftPoints = row.Points
            .Where(point => point.X < 64.0)
            .ToArray();
        var rightPoints = row.Points
            .Where(point => point.X > 64.0)
            .ToArray();
        var leftExcursion = leftPoints
            .Max(point => Math.Abs(point.Y - baselineY));
        var rightExcursion = rightPoints
            .Max(point => Math.Abs(point.Y - baselineY));
        var leftCrossings = ZeroCrossings(leftPoints, baselineY);
        var rightCrossings = ZeroCrossings(rightPoints, baselineY);

        Assert.InRange(
            Math.Abs(leftExcursion - rightExcursion),
            0.0,
            0.001);
        Assert.True(
            rightCrossings > leftCrossings,
            $"Expected darker detail to raise calibrated frequency; crossings left {leftCrossings}, right {rightCrossings}.");
    }

    [Fact]
    public void Band_probes_shift_frequency_between_row_baselines()
    {
        var prepared = Prepared(
            cyan: (x, y) =>
                y == 2 && x is >= 24 and <= 40
                    ? 0.90
                    : 0.30,
            magenta: static (_, _) => 0.5,
            yellow: static (_, _) => 0.5,
            black: static (_, _) => 0.5,
            depth: static (_, _) => 0.6);
        var result = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            Options() with
            {
                SpacingMm = 4.0,
                AngleDegrees = 0.0,
                RowClearanceMm = 1.0
            },
            TestContext.Current.CancellationToken);
        var featureRow = result.Rows
            .OrderBy(row =>
                Math.Abs(
                    row.BaselineMm.Y -
                    (prepared.Geometry.HeightMm - 6.0)))
            .First();
        var controlRow = result.Rows
            .OrderBy(row =>
                Math.Abs(
                    row.BaselineMm.Y -
                    (prepared.Geometry.HeightMm - 14.0)))
            .First();
        Assert.Equal(
            featureRow.Points.Length,
            controlRow.Points.Length);
        var postFeatureDifference = Enumerable
            .Range(
                featureRow.Points.Length / 3,
                featureRow.Points.Length / 6)
            .Max(index => Math.Abs(
                (featureRow.Points[index].Y -
                 featureRow.BaselineMm.Y) -
                (controlRow.Points[index].Y -
                 controlRow.BaselineMm.Y)));

        Assert.True(
            postFeatureDifference > 0.15,
            $"Expected the between-baseline feature to shift phase; maximum offset difference was {postFeatureDifference:0.###} mm.");
    }

    [Fact]
    public void Color_match_wave_is_deterministic_and_cancellable()
    {
        var prepared = Prepared(
            cyan: static (x, y) =>
                0.2 + (0.5 * Math.Sin((x + y) * 0.13)),
            magenta: static (_, _) => 0.4,
            yellow: static (_, _) => 0.3,
            black: static (_, _) => 0.2,
            depth: static (_, _) => 0.6);
        var options = Options();
        var first = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            options,
            TestContext.Current.CancellationToken);
        var second = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            options,
            TestContext.Current.CancellationToken);

        Assert.Equal(first.Stats, second.Stats);
        Assert.Equal(first.Marks.Count, second.Marks.Count);
        for (var markIndex = 0;
             markIndex < first.Marks.Count;
             markIndex++)
        {
            Assert.Equal(
                first.Marks[markIndex],
                second.Marks[markIndex]);
        }
        var seeded = CmykWaveColorScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            options with
            {
                Seed = 7
            },
            TestContext.Current.CancellationToken);
        Assert.NotEqual(first.Stats, seeded.Stats);

        using var cancellation =
            new CancellationTokenSource();
        cancellation.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(
            () => CmykWaveColorScreen.Generate(
                prepared,
                CmykChannel.Cyan,
                options,
                cancellation.Token));
    }

    private static CmykWaveOptions Options()
    {
        return new CmykWaveOptions
        {
            Style = CmykWaveStyle.WavesColor,
            SpacingMm = 3.0,
            DotScale = 1.0,
            PathToleranceMm = 0.05,
            MinimumLengthMm = 0.8,
            PenDiameterMm = 0.95,
            RowClearanceMm = 1.0,
            RespectPaperMask = true,
            WaveFrequencyVariation = 0.18,
            WavePeriodPitches = 2.0,
            WavePeriodVariation = 0.35,
            WaveDepthIntensity = 1.0,
            FidelityDensityGain = 1.0
        };
    }

    private static int ZeroCrossings(
        IReadOnlyList<Point2> points,
        double baselineY)
    {
        var crossings = 0;
        var previousSign = 0;
        foreach (var point in points)
        {
            var delta = point.Y - baselineY;
            if (Math.Abs(delta) <= 1e-6)
            {
                continue;
            }
            var sign = Math.Sign(delta);
            if (previousSign != 0 && sign != previousSign)
            {
                crossings++;
            }
            previousSign = sign;
        }
        return crossings;
    }

    private static CmykPreparedImage Prepared(
        Func<int, int, double> cyan,
        Func<int, int, double> magenta,
        Func<int, int, double> yellow,
        Func<int, int, double> black,
        Func<int, int, double> depth,
        Func<int, int, bool>? whiteMask = null)
    {
        const int width = 64;
        const int height = 64;
        var count = width * height;
        var tones =
            new Dictionary<CmykChannel, float[]>
            {
                [CmykChannel.Cyan] = new float[count],
                [CmykChannel.Magenta] = new float[count],
                [CmykChannel.Yellow] = new float[count],
                [CmykChannel.Black] = new float[count]
            };
        var depthValues = new float[count];
        var paperMask = new byte[count];
        for (var y = 0;
             y < height;
             y++)
        {
            for (var x = 0;
                 x < width;
                 x++)
            {
                var index = (y * width) + x;
                tones[CmykChannel.Cyan][index] = (float)Math.Clamp(
                    cyan(x, y),
                    0.0,
                    1.0);
                tones[CmykChannel.Magenta][index] =
                    (float)Math.Clamp(
                        magenta(x, y),
                        0.0,
                        1.0);
                tones[CmykChannel.Yellow][index] =
                    (float)Math.Clamp(
                        yellow(x, y),
                        0.0,
                        1.0);
                tones[CmykChannel.Black][index] =
                    (float)Math.Clamp(
                        black(x, y),
                        0.0,
                        1.0);
                depthValues[index] = (float)Math.Clamp(
                    depth(x, y),
                    0.0,
                    1.0);
                paperMask[index] =
                    whiteMask?.Invoke(x, y) == true
                        ? (byte)1
                        : (byte)0;
            }
        }
        return new CmykPreparedImage(
            new CmykImageGeometry(
                0.0,
                0.0,
                128.0,
                128.0,
                width,
                height,
                2.0),
            new CmykRgbImage(
                width,
                height,
                Enumerable.Repeat(
                        1.0f,
                        count * 3)
                    .ToArray()),
            new CmykToneSet(
                width,
                height,
                tones),
            depthValues,
            paperMask);
    }

    private static double CoverageError(
        IReadOnlyList<Point2[]> marks,
        IReadOnlyList<float> tone,
        CmykImageGeometry geometry)
    {
        return CoverageError(
            marks,
            tone,
            geometry,
            out _);
    }

    private static double CoverageError(
        IReadOnlyList<Point2[]> marks,
        IReadOnlyList<float> tone,
        CmykImageGeometry geometry,
        out double meanCoverage)
    {
        const int raster = 320;
        const int block = 8;
        using var bitmap = new Bitmap(
            raster,
            raster,
            System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var graphics =
               Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.Black);
            graphics.SmoothingMode =
                SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode =
                PixelOffsetMode.HighQuality;
            using var pen = new Pen(
                Color.White,
                (float)(
                    0.95 *
                    raster /
                    geometry.WidthMm))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            foreach (var mark in marks)
            {
                if (mark.Length < 2)
                {
                    continue;
                }
                var points = mark
                    .Select(
                        point => new PointF(
                            (float)(
                                (point.X - geometry.OffsetXmm) *
                                raster /
                                geometry.WidthMm),
                            (float)(
                                (point.Y - geometry.OffsetYmm) *
                                raster /
                                geometry.HeightMm)))
                    .ToArray();
                graphics.DrawLines(pen, points);
            }
        }
        var error = 0.0;
        var coverageSum = 0.0;
        var blocks = 0;
        for (var y = 0;
             y < raster;
             y += block)
        {
            for (var x = 0;
                 x < raster;
                 x += block)
            {
                var target = 0.0;
                var covered = 0.0;
                for (var dy = 0;
                     dy < block;
                     dy++)
                {
                    for (var dx = 0;
                         dx < block;
                         dx++)
                    {
                        var px = x + dx;
                        var py = y + dy;
                        var sourceX = Math.Clamp(
                            (int)((px + 0.5) /
                                  raster *
                                  geometry.PixelWidth),
                            0,
                            geometry.PixelWidth - 1);
                        var sourceY = Math.Clamp(
                            (int)((py + 0.5) /
                                  raster *
                                  geometry.PixelHeight),
                            0,
                            geometry.PixelHeight - 1);
                        target += tone[
                            (sourceY * geometry.PixelWidth) +
                            sourceX];
                        covered +=
                            bitmap.GetPixel(px, py).R /
                            255.0;
                    }
                }
                target /= block * block;
                covered /= block * block;
                error += Math.Abs(target - covered);
                coverageSum += covered;
                blocks++;
            }
        }
        meanCoverage = coverageSum / Math.Max(blocks, 1);
        return error / blocks;
    }
}
