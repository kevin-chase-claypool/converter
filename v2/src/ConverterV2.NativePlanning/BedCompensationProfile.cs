using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public sealed class BedCompensationProfile
{
    private const string ExpectedSchema = "theta-bed-compensation-v2";
    private const double MaximumCorrectionMm = 5.0;
    private const int SpatialNeighbours = 8;
    private const int FastProbeSamples = 4;
    private const int FullProbeSamples = 16;
    private const double FastProbeToleranceFraction = 0.25;
    private const double Epsilon = 1e-9;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = false
    };

    private readonly double[] _angles;
    private readonly Point2[][] _samples;
    private readonly Point2[][] _corrections;
    private readonly Point2[][] _bedCorrections;

    private BedCompensationProfile(
        double[] angles,
        Point2[][] samples,
        Point2[][] corrections,
        double coverageRadiusMm,
        string source,
        string sourcePath)
    {
        _angles = angles;
        _samples = samples;
        _corrections = corrections;
        CoverageRadiusMm = coverageRadiusMm;
        Source = source;
        SourcePath = sourcePath;
        _bedCorrections = corrections
            .Select(
                (grid, index) =>
                {
                    var radians = angles[index] * Math.PI / 180.0;
                    var cosine = Math.Cos(radians);
                    var sine = Math.Sin(radians);
                    return grid
                        .Select(
                            correction => new Point2(
                                (cosine * correction.X) +
                                (sine * correction.Y),
                                (-sine * correction.X) +
                                (cosine * correction.Y)))
                        .ToArray();
                })
            .ToArray();
        MaxCorrectionMm = corrections
            .SelectMany(grid => grid)
            .Select(Radius)
            .DefaultIfEmpty(0.0)
            .Max();
        Identity = corrections
            .SelectMany(grid => grid)
            .All(
                correction =>
                    Math.Abs(correction.X) <= 1e-12 &&
                    Math.Abs(correction.Y) <= 1e-12);
        Fingerprint = ComputeFingerprint();
    }

    public IReadOnlyList<double> AngleValuesDegrees => _angles;

    public double CoverageRadiusMm { get; }

    public string Source { get; }

    public string SourcePath { get; }

    public double MaxCorrectionMm { get; }

    public bool Identity { get; }

    public string Fingerprint { get; }

    public BedCompensationInfo ToInfo()
    {
        return new BedCompensationInfo(
            Fingerprint,
            CoverageRadiusMm,
            MaxCorrectionMm,
            SourcePath);
    }

    public static BedCompensationProfile? LoadOptional(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }
        var resolved = ResolvePath(path);
        return FromJson(
            File.ReadAllText(resolved, Encoding.UTF8),
            resolved);
    }

    public static BedCompensationProfile FromJson(
        string json,
        string sourcePath = "")
    {
        ArgumentNullException.ThrowIfNull(json);
        BedCompensationDocument document;
        try
        {
            document = JsonSerializer.Deserialize<BedCompensationDocument>(
                           json,
                           JsonOptions) ??
                       throw new InvalidDataException(
                           "Bed compensation profile was empty.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(
                "Bed compensation profile is not valid JSON.",
                exception);
        }

        if (!string.Equals(
                document.Schema,
                ExpectedSchema,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Bed compensation profile has an unsupported schema.");
        }
        if (!string.Equals(document.Units, "mm", StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Bed compensation profile units must be mm.");
        }
        if (document.AngleValuesDegrees is null ||
            document.SamplesMm is null ||
            document.CorrectionsMm is null)
        {
            throw new InvalidDataException(
                "Bed compensation profile is missing angle, sample, or correction data.");
        }

        var anglePairs = document.AngleValuesDegrees
            .Select(
                (value, index) =>
                {
                    RequireFinite(value, $"angle_values_deg[{index}]");
                    return (
                        Angle: NormalizeAngle(value),
                        Original: value,
                        Index: index);
                })
            .OrderBy(item => item.Angle)
            .ThenBy(item => item.Index)
            .ToArray();
        if (anglePairs.Length == 0)
        {
            throw new InvalidDataException(
                "Bed compensation angle grid needs at least one sample.");
        }
        for (var index = 1; index < anglePairs.Length; index++)
        {
            if (Math.Abs(anglePairs[index].Angle - anglePairs[index - 1].Angle) <
                1e-9)
            {
                throw new InvalidDataException(
                    "Bed compensation angle samples must be unique modulo 360 degrees.");
            }
        }
        if (document.SamplesMm.Length != anglePairs.Length ||
            document.CorrectionsMm.Length != anglePairs.Length)
        {
            throw new InvalidDataException(
                "Bed compensation angle count does not match sample and correction grids.");
        }

        RequireFinite(document.CoverageRadiusMm, "coverage_radius_mm");
        if (document.CoverageRadiusMm <= 0.0)
        {
            throw new InvalidDataException(
                "Bed compensation coverage radius must be positive.");
        }

        var samples = new Point2[anglePairs.Length][];
        var corrections = new Point2[anglePairs.Length][];
        for (var sortedIndex = 0;
             sortedIndex < anglePairs.Length;
             sortedIndex++)
        {
            var sourceIndex = anglePairs[sortedIndex].Index;
            var sampleGrid = ParsePairs(
                document.SamplesMm[sourceIndex],
                "bed sample",
                sourceIndex);
            var correctionGrid = ParsePairs(
                document.CorrectionsMm[sourceIndex],
                "correction",
                sourceIndex);
            if (sampleGrid.Length != correctionGrid.Length)
            {
                throw new InvalidDataException(
                    $"Bed compensation sample and correction counts disagree at angle index {sourceIndex}.");
            }
            if (sampleGrid.Length < 3)
            {
                throw new InvalidDataException(
                    "Every bed compensation angle needs at least three spatial samples.");
            }
            var seen = new HashSet<(long X, long Y)>();
            foreach (var sample in sampleGrid)
            {
                if (Radius(sample) > document.CoverageRadiusMm + 1e-6)
                {
                    throw new InvalidDataException(
                        "A bed compensation sample lies outside its coverage radius.");
                }
                var key = (
                    (long)Math.Round(sample.X * 1_000_000.0),
                    (long)Math.Round(sample.Y * 1_000_000.0));
                if (!seen.Add(key))
                {
                    throw new InvalidDataException(
                        "Bed compensation samples must be unique within an angle.");
                }
            }
            foreach (var correction in correctionGrid)
            {
                if (Radius(correction) > MaximumCorrectionMm + 1e-9)
                {
                    throw new InvalidDataException(
                        "A bed compensation correction exceeds the 5 mm safety bound.");
                }
            }
            samples[sortedIndex] = sampleGrid;
            corrections[sortedIndex] = correctionGrid;
        }

        return new BedCompensationProfile(
            anglePairs.Select(item => item.Angle).ToArray(),
            samples,
            corrections,
            document.CoverageRadiusMm,
            document.Source ?? string.Empty,
            sourcePath);
    }

    public Point2 Correction(
        double angleDegrees,
        double xMm,
        double yMm)
    {
        RequireFinite(angleDegrees, "bed angle");
        RequireFinite(xMm, "bed X");
        RequireFinite(yMm, "bed Y");
        if (Math.Sqrt((xMm * xMm) + (yMm * yMm)) >
            CoverageRadiusMm + 1e-6)
        {
            throw new InvalidDataException(
                $"Bed point {xMm:F3},{yMm:F3} lies outside the {CoverageRadiusMm:F3} mm compensation radius.");
        }

        var (first, second, fraction) = AnglePosition(angleDegrees);
        var firstCorrection = SpatialBedCorrection(first, xMm, yMm);
        var bedCorrection = firstCorrection;
        if (first != second)
        {
            var secondCorrection =
                SpatialBedCorrection(second, xMm, yMm);
            bedCorrection = new Point2(
                (firstCorrection.X * (1.0 - fraction)) +
                (secondCorrection.X * fraction),
                (firstCorrection.Y * (1.0 - fraction)) +
                (secondCorrection.Y * fraction));
        }
        var radians = angleDegrees * Math.PI / 180.0;
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        return new Point2(
            (bedCorrection.X * cosine) - (bedCorrection.Y * sine),
            (bedCorrection.X * sine) + (bedCorrection.Y * cosine));
    }

    public MachinePosition Map(
        Point2 bedPoint,
        double angleDegrees,
        bool rotateBedGeometry,
        double driveRatio)
    {
        var radians = angleDegrees * Math.PI / 180.0;
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        var machine = rotateBedGeometry
            ? new Point2(
                (bedPoint.X * cosine) - (bedPoint.Y * sine),
                (bedPoint.X * sine) + (bedPoint.Y * cosine))
            : bedPoint;
        var profilePoint = rotateBedGeometry
            ? bedPoint
            : new Point2(
                (bedPoint.X * cosine) + (bedPoint.Y * sine),
                (-bedPoint.X * sine) + (bedPoint.Y * cosine));
        var correction = Correction(
            angleDegrees,
            profilePoint.X,
            profilePoint.Y);
        return new MachinePosition(
            machine.X + correction.X,
            machine.Y + correction.Y,
            angleDegrees * driveRatio);
    }

    public int SubdivisionSteps(
        Point2 startBed,
        Point2 endBed,
        double startTheta,
        double endTheta,
        bool rotateBedGeometry,
        double driveRatio,
        double toleranceMm)
    {
        if (Identity)
        {
            return 1;
        }
        var tolerance = Math.Max(toleranceMm, 1e-6);
        var startMachine = Map(
            startBed,
            startTheta,
            rotateBedGeometry,
            driveRatio);
        var endMachine = Map(
            endBed,
            endTheta,
            rotateBedGeometry,
            driveRatio);
        var chordX = endMachine.X - startMachine.X;
        var chordY = endMachine.Y - startMachine.Y;
        var chord = Math.Sqrt((chordX * chordX) + (chordY * chordY));
        if (chord <= Epsilon)
        {
            return 1;
        }

        var quickWorst = ProbeDeviation(
            startBed,
            endBed,
            startTheta,
            endTheta,
            rotateBedGeometry,
            driveRatio,
            startMachine,
            chordX,
            chordY,
            chord,
            FastProbeSamples);
        if (quickWorst <= tolerance * FastProbeToleranceFraction)
        {
            return 1;
        }
        var worst = ProbeDeviation(
            startBed,
            endBed,
            startTheta,
            endTheta,
            rotateBedGeometry,
            driveRatio,
            startMachine,
            chordX,
            chordY,
            chord,
            FullProbeSamples);
        return Math.Clamp(
            (int)Math.Ceiling(worst / tolerance),
            1,
            600);
    }

    private double ProbeDeviation(
        Point2 startBed,
        Point2 endBed,
        double startTheta,
        double endTheta,
        bool rotateBedGeometry,
        double driveRatio,
        MachinePosition startMachine,
        double chordX,
        double chordY,
        double chord,
        int samples)
    {
        var worst = 0.0;
        for (var index = 1; index < samples; index++)
        {
            var fraction = (double)index / samples;
            var bed = new Point2(
                startBed.X + ((endBed.X - startBed.X) * fraction),
                startBed.Y + ((endBed.Y - startBed.Y) * fraction));
            var angle =
                startTheta + ((endTheta - startTheta) * fraction);
            var actual = Map(
                bed,
                angle,
                rotateBedGeometry,
                driveRatio);
            var expectedX =
                startMachine.X + (chordX * fraction);
            var expectedY =
                startMachine.Y + (chordY * fraction);
            var deviation = Math.Abs(
                ((actual.X - expectedX) * chordY) -
                ((actual.Y - expectedY) * chordX)) /
                chord;
            worst = Math.Max(worst, deviation);
        }
        return worst;
    }

    private (int First, int Second, double Fraction) AnglePosition(
        double angleDegrees)
    {
        if (_angles.Length == 1)
        {
            return (0, 0, 0.0);
        }
        var angle = NormalizeAngle(angleDegrees);
        if (angle < _angles[0])
        {
            var span = _angles[0] + 360.0 - _angles[^1];
            return (
                _angles.Length - 1,
                0,
                ((angle + 360.0) - _angles[^1]) / span);
        }
        for (var index = 0; index < _angles.Length - 1; index++)
        {
            if (angle <= _angles[index + 1])
            {
                return (
                    index,
                    index + 1,
                    (angle - _angles[index]) /
                    (_angles[index + 1] - _angles[index]));
            }
        }
        var wrappedSpan = _angles[0] + 360.0 - _angles[^1];
        return (
            _angles.Length - 1,
            0,
            (angle - _angles[^1]) / wrappedSpan);
    }

    private Point2 SpatialBedCorrection(
        int angleIndex,
        double xMm,
        double yMm)
    {
        var samples = _samples[angleIndex];
        var corrections = _bedCorrections[angleIndex];
        var distances = new List<(double DistanceSquared, int Index)>(
            samples.Length);
        for (var index = 0; index < samples.Length; index++)
        {
            var dx = xMm - samples[index].X;
            var dy = yMm - samples[index].Y;
            var distanceSquared = (dx * dx) + (dy * dy);
            if (distanceSquared <= 1e-12)
            {
                return corrections[index];
            }
            distances.Add((distanceSquared, index));
        }
        distances.Sort(
            (first, second) =>
            {
                var distance = first.DistanceSquared.CompareTo(
                    second.DistanceSquared);
                return distance != 0
                    ? distance
                    : first.Index.CompareTo(second.Index);
            });
        var selected = distances
            .Take(Math.Min(SpatialNeighbours, distances.Count))
            .ToArray();

        var matrix = new double[3, 3];
        var rhsX = new double[3];
        var rhsY = new double[3];
        foreach (var item in selected)
        {
            var sample = samples[item.Index];
            var dx = sample.X - xMm;
            var dy = sample.Y - yMm;
            var basis = new[] { 1.0, dx, dy };
            var weight = 1.0 / (item.DistanceSquared + 1e-6);
            for (var row = 0; row < 3; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    matrix[row, column] +=
                        weight * basis[row] * basis[column];
                }
                rhsX[row] +=
                    weight * basis[row] * corrections[item.Index].X;
                rhsY[row] +=
                    weight * basis[row] * corrections[item.Index].Y;
            }
        }
        var solutionX = SolveThree(matrix, rhsX);
        var solutionY = SolveThree(matrix, rhsY);
        if (solutionX is not null && solutionY is not null)
        {
            return new Point2(solutionX[0], solutionY[0]);
        }

        var weightSum = 0.0;
        var correctionX = 0.0;
        var correctionY = 0.0;
        foreach (var item in selected)
        {
            var weight = 1.0 / (item.DistanceSquared + 1e-6);
            correctionX += corrections[item.Index].X * weight;
            correctionY += corrections[item.Index].Y * weight;
            weightSum += weight;
        }
        return new Point2(
            correctionX / weightSum,
            correctionY / weightSum);
    }

    private static double[]? SolveThree(double[,] matrix, double[] rhs)
    {
        var a = matrix[0, 0];
        var b = matrix[0, 1];
        var c = matrix[0, 2];
        var d = matrix[1, 0];
        var e = matrix[1, 1];
        var f = matrix[1, 2];
        var g = matrix[2, 0];
        var h = matrix[2, 1];
        var i = matrix[2, 2];
        var determinant =
            (a * ((e * i) - (f * h))) -
            (b * ((d * i) - (f * g))) +
            (c * ((d * h) - (e * g)));
        if (Math.Abs(determinant) <= 1e-12)
        {
            return null;
        }
        var inverse = new[,]
        {
            {
                (e * i) - (f * h),
                (c * h) - (b * i),
                (b * f) - (c * e)
            },
            {
                (f * g) - (d * i),
                (a * i) - (c * g),
                (c * d) - (a * f)
            },
            {
                (d * h) - (e * g),
                (b * g) - (a * h),
                (a * e) - (b * d)
            }
        };
        return
        [
            ((inverse[0, 0] * rhs[0]) +
             (inverse[0, 1] * rhs[1]) +
             (inverse[0, 2] * rhs[2])) /
            determinant,
            ((inverse[1, 0] * rhs[0]) +
             (inverse[1, 1] * rhs[1]) +
             (inverse[1, 2] * rhs[2])) /
            determinant,
            ((inverse[2, 0] * rhs[0]) +
             (inverse[2, 1] * rhs[1]) +
             (inverse[2, 2] * rhs[2])) /
            determinant
        ];
    }

    private string ComputeFingerprint()
    {
        var builder = new StringBuilder();
        builder.Append("{\"angle_values_deg\":[");
        AppendNumbers(builder, _angles);
        builder.Append("],\"corrections_mm\":");
        AppendGrids(builder, _corrections);
        builder.Append(",\"coverage_radius_mm\":");
        AppendNumber(builder, CoverageRadiusMm);
        builder.Append(",\"samples_mm\":");
        AppendGrids(builder, _samples);
        builder.Append(",\"schema\":\"");
        builder.Append(ExpectedSchema);
        builder.Append("\",\"source\":");
        builder.Append(
            JsonSerializer.Serialize(
                Source,
                JsonOptions));
        builder.Append(",\"units\":\"mm\"}");
        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes(builder.ToString()));
        return Convert.ToHexStringLower(hash)[..12];
    }

    private static void AppendGrids(
        StringBuilder builder,
        IReadOnlyList<Point2[]> grids)
    {
        builder.Append('[');
        for (var gridIndex = 0; gridIndex < grids.Count; gridIndex++)
        {
            if (gridIndex > 0)
            {
                builder.Append(',');
            }
            builder.Append('[');
            for (var pointIndex = 0;
                 pointIndex < grids[gridIndex].Length;
                 pointIndex++)
            {
                if (pointIndex > 0)
                {
                    builder.Append(',');
                }
                var point = grids[gridIndex][pointIndex];
                builder.Append('[');
                AppendNumber(builder, point.X);
                builder.Append(',');
                AppendNumber(builder, point.Y);
                builder.Append(']');
            }
            builder.Append(']');
        }
        builder.Append(']');
    }

    private static void AppendNumbers(
        StringBuilder builder,
        IReadOnlyList<double> values)
    {
        for (var index = 0; index < values.Count; index++)
        {
            if (index > 0)
            {
                builder.Append(',');
            }
            AppendNumber(builder, values[index]);
        }
    }

    private static void AppendNumber(
        StringBuilder builder,
        double value)
    {
        if (!double.IsFinite(value))
        {
            throw new InvalidDataException(
                "Bed compensation values must be finite.");
        }
        if (Math.Abs(value) <= 1e-15)
        {
            value = Math.CopySign(0.0, value);
        }
        var text = value.ToString("R", CultureInfo.InvariantCulture);
        var exponentIndex = text.IndexOfAny(['E', 'e']);
        if (exponentIndex >= 0)
        {
            var mantissa = text[..exponentIndex];
            var exponent = text[(exponentIndex + 1)..]
                .ToLowerInvariant();
            if (mantissa.IndexOf('.') < 0)
            {
                mantissa += ".0";
            }
            builder.Append(mantissa);
            builder.Append('e');
            builder.Append(exponent);
            return;
        }
        if (text.IndexOf('.') < 0)
        {
            text += ".0";
        }
        builder.Append(text);
    }

    private static string ResolvePath(string path)
    {
        if (Path.IsPathRooted(path))
        {
            return Path.GetFullPath(path);
        }
        var direct = Path.GetFullPath(path);
        if (File.Exists(direct))
        {
            return direct;
        }
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(
                    Path.Combine(
                        directory.FullName,
                        "v2",
                        "ConverterV2.slnx")))
            {
                return Path.GetFullPath(
                    Path.Combine(directory.FullName, path));
            }
            directory = directory.Parent;
        }
        return direct;
    }

    private static Point2[] ParsePairs(
        double[][] values,
        string name,
        int angleIndex)
    {
        var result = new Point2[values.Length];
        for (var index = 0; index < values.Length; index++)
        {
            if (values[index] is not { Length: 2 })
            {
                throw new InvalidDataException(
                    $"A {name} at angle index {angleIndex} must contain exactly two coordinates.");
            }
            RequireFinite(values[index][0], name);
            RequireFinite(values[index][1], name);
            result[index] = new Point2(
                values[index][0],
                values[index][1]);
        }
        return result;
    }

    private static double NormalizeAngle(double value)
    {
        var angle = value % 360.0;
        return angle < 0.0 ? angle + 360.0 : angle;
    }

    private static double Radius(Point2 point)
    {
        return Math.Sqrt((point.X * point.X) + (point.Y * point.Y));
    }

    private static void RequireFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new InvalidDataException(
                $"{name} must be finite.");
        }
    }

    private sealed class BedCompensationDocument
    {
        [JsonPropertyName("schema")]
        public string? Schema { get; init; }

        [JsonPropertyName("units")]
        public string? Units { get; init; }

        [JsonPropertyName("source")]
        public string? Source { get; init; }

        [JsonPropertyName("coverage_radius_mm")]
        public double CoverageRadiusMm { get; init; }

        [JsonPropertyName("angle_values_deg")]
        public double[]? AngleValuesDegrees { get; init; }

        [JsonPropertyName("samples_mm")]
        public double[][][]? SamplesMm { get; init; }

        [JsonPropertyName("corrections_mm")]
        public double[][][]? CorrectionsMm { get; init; }
    }
}
