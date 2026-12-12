namespace ConverterV2.Domain.Primitives;

public readonly record struct RgbColor(byte Red, byte Green, byte Blue)
{
    public static RgbColor Black { get; } = new(0, 0, 0);

    public static RgbColor White { get; } = new(255, 255, 255);

    public static RgbColor FromHex(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        var normalized = value.Trim();
        if (!normalized.StartsWith('#'))
        {
            throw new FormatException($"Unsupported HTML color value '{value}'.");
        }

        var hex = normalized[1..];
        if (hex.Length == 3)
        {
            hex = string.Concat(hex.Select(character => new string(character, 2)));
        }

        if (hex.Length != 6 ||
            !byte.TryParse(hex[..2], System.Globalization.NumberStyles.HexNumber, null, out var red) ||
            !byte.TryParse(hex[2..4], System.Globalization.NumberStyles.HexNumber, null, out var green) ||
            !byte.TryParse(hex[4..6], System.Globalization.NumberStyles.HexNumber, null, out var blue))
        {
            throw new FormatException($"Unsupported HTML color value '{value}'.");
        }

        return new RgbColor(red, green, blue);
    }
}
