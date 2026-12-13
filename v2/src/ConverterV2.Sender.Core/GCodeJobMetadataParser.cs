namespace ConverterV2.Sender.Core;

public static class GCodeJobMetadataParser
{
    private const int HeaderLineLimit = 128;

    public static SenderMotionMode ParseMotionMode(string gCode)
    {
        ArgumentNullException.ThrowIfNull(gCode);
        using var reader = new StringReader(gCode);
        for (var index = 0; index < HeaderLineLimit; index++)
        {
            var line = reader.ReadLine();
            if (line is null)
            {
                break;
            }

            var normalized = line.Trim().ToLowerInvariant();
            if (!normalized.Contains("bed motion", StringComparison.Ordinal))
            {
                continue;
            }

            if (normalized.Contains("xy only", StringComparison.Ordinal) ||
                normalized.Contains("bed motion fixed", StringComparison.Ordinal))
            {
                return SenderMotionMode.XYOnly;
            }

            if (normalized.Contains("x_theta/y_theta", StringComparison.Ordinal) ||
                normalized.Contains("xθ/yθ", StringComparison.Ordinal) ||
                normalized.Contains("bed motion tangent", StringComparison.Ordinal))
            {
                return SenderMotionMode.XThetaYTheta;
            }
        }

        return SenderMotionMode.Unknown;
    }
}
