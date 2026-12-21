using System.Globalization;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace ConverterV2.Sender.Core;

public static partial class GCodePreviewRenderer
{
    private const int MaximumSegments = 20_000;
    private const double CoordinateLimit = 10_000.0;
    private const double ViewWidth = 320.0;
    private const double ViewHeight = 220.0;
    private const double ViewPadding = 14.0;

    public static string Render(string title, string gCode)
    {
        ArgumentNullException.ThrowIfNull(gCode);
        var segments = ReadSegments(gCode);
        var safeTitle = SecurityElement.Escape(
            string.IsNullOrWhiteSpace(title) ? "G-code preview" : title.Trim()) ??
            "G-code preview";
        if (segments.Count == 0)
        {
            return RenderEmpty(safeTitle);
        }

        var minX = Math.Min(0.0, segments.Min(segment =>
            Math.Min(segment.StartX, segment.EndX)));
        var maxX = Math.Max(0.0, segments.Max(segment =>
            Math.Max(segment.StartX, segment.EndX)));
        var minY = Math.Min(0.0, segments.Min(segment =>
            Math.Min(segment.StartY, segment.EndY)));
        var maxY = Math.Max(0.0, segments.Max(segment =>
            Math.Max(segment.StartY, segment.EndY)));
        if (maxX - minX < 0.001)
        {
            minX -= 1.0;
            maxX += 1.0;
        }

        if (maxY - minY < 0.001)
        {
            minY -= 1.0;
            maxY += 1.0;
        }

        var scale = Math.Min(
            (ViewWidth - (2 * ViewPadding)) / (maxX - minX),
            (ViewHeight - (2 * ViewPadding)) / (maxY - minY));
        var offsetX = (ViewWidth - ((maxX - minX) * scale)) / 2.0;
        var offsetY = (ViewHeight - ((maxY - minY) * scale)) / 2.0;

        string Point(double x, double y) =>
            string.Create(
                CultureInfo.InvariantCulture,
                $"{offsetX + ((x - minX) * scale):F2},{offsetY + ((maxY - y) * scale):F2}");

        var rapidPath = new StringBuilder();
        var drawPath = new StringBuilder();
        foreach (var segment in segments)
        {
            var path = segment.IsDrawing ? drawPath : rapidPath;
            path.Append('M').Append(Point(segment.StartX, segment.StartY))
                .Append(" L").Append(Point(segment.EndX, segment.EndY)).Append(' ');
        }

        var center = Point(0.0, 0.0);
        var centerParts = center.Split(',');
        var bedRadius = Math.Min(
            ViewWidth - (2 * ViewPadding),
            ViewHeight - (2 * ViewPadding)) / 2.0;
        var machineMinX = minX.ToString("R", CultureInfo.InvariantCulture);
        var machineMaxY = maxY.ToString("R", CultureInfo.InvariantCulture);
        var machineScale = scale.ToString("R", CultureInfo.InvariantCulture);
        var machineOffsetX = offsetX.ToString("R", CultureInfo.InvariantCulture);
        var machineOffsetY = offsetY.ToString("R", CultureInfo.InvariantCulture);
        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {ViewWidth:F0} {ViewHeight:F0}" role="img" aria-label="{safeTitle}" data-machine-min-x="{machineMinX}" data-machine-max-y="{machineMaxY}" data-machine-scale="{machineScale}" data-offset-x="{machineOffsetX}" data-offset-y="{machineOffsetY}">
              <title>{safeTitle}</title>
              <rect width="100%" height="100%" rx="2" fill="#050403"/>
              <circle cx="{centerParts[0]}" cy="{centerParts[1]}" r="{bedRadius:F2}" fill="none" stroke="#493c26" stroke-width="1"/>
              <path class="rapid-path" d="{rapidPath}" fill="none" stroke="#756b58" stroke-width="0.8" stroke-linecap="round" opacity="0.55"/>
              <path class="draw-path" d="{drawPath}" fill="none" stroke="#d7b769" stroke-width="1.25" stroke-linecap="round" stroke-linejoin="round"/>
              <circle class="live-pen-marker" cx="{centerParts[0]}" cy="{centerParts[1]}" r="2.2" fill="#d84b2f"/>
              <text class="live-preview-caption" x="10" y="18" fill="#b9a57c" font-family="Georgia,serif" font-size="10">X/Y path · red = bed center</text>
            </svg>
            """;
    }

    private static IReadOnlyList<PreviewSegment> ReadSegments(string gCode)
    {
        var segments = new List<PreviewSegment>();
        var lineCount = 1 + gCode.Count(character => character == '\n');
        var stride = Math.Max(1, (int)Math.Ceiling(lineCount / (double)MaximumSegments));
        var x = 0.0;
        var y = 0.0;
        var absolute = true;
        var drawing = false;
        var eligibleMoves = 0;
        using var reader = new StringReader(gCode);
        while (reader.ReadLine() is { } rawLine)
        {
            var line = StripComments(rawLine).Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var words = WordPattern().Matches(line.ToUpperInvariant())
                .Cast<Match>()
                .Select(match => new GCodeWord(
                    match.Groups[1].Value[0],
                    match.Groups[2].Value))
                .ToArray();
            if (words.Any(word => word.Letter == 'G' && word.Value is "90" or "90.0"))
            {
                absolute = true;
            }

            if (words.Any(word => word.Letter == 'G' && word.Value is "91" or "91.0"))
            {
                absolute = false;
            }

            if (words.Any(word => word.Letter == 'M' && word.Value is "3" or "03"))
            {
                drawing = true;
            }

            if (words.Any(word => word.Letter == 'M' && word.Value is "5" or "05"))
            {
                drawing = false;
            }

            GCodeWord? motion = null;
            foreach (var word in words)
            {
                if (word.Letter == 'G' &&
                    word.Value is "0" or "00" or "1" or "01")
                {
                    motion = word;
                    break;
                }
            }

            if (motion is null)
            {
                continue;
            }

            var nextX = x;
            var nextY = y;
            foreach (var word in words)
            {
                if (!double.TryParse(
                        word.Value,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out var value) ||
                    !double.IsFinite(value) ||
                    Math.Abs(value) > CoordinateLimit)
                {
                    continue;
                }

                if (word.Letter == 'X')
                {
                    nextX = absolute ? value : x + value;
                }
                else if (word.Letter == 'Y')
                {
                    nextY = absolute ? value : y + value;
                }
            }

            if (nextX.Equals(x) && nextY.Equals(y))
            {
                continue;
            }

            eligibleMoves++;
            if (eligibleMoves % stride == 0 && segments.Count < MaximumSegments)
            {
                segments.Add(new PreviewSegment(x, y, nextX, nextY, drawing));
            }

            x = nextX;
            y = nextY;
        }

        return segments;
    }

    private static string StripComments(string line)
    {
        var withoutParenthetical = ParentheticalCommentPattern().Replace(line, string.Empty);
        var semicolon = withoutParenthetical.IndexOf(';');
        return semicolon >= 0
            ? withoutParenthetical[..semicolon]
            : withoutParenthetical;
    }

    private static string RenderEmpty(string safeTitle)
    {
        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {ViewWidth:F0} {ViewHeight:F0}" role="img" aria-label="{safeTitle}">
              <title>{safeTitle}</title>
              <rect width="100%" height="100%" rx="2" fill="#050403"/>
              <text x="50%" y="48%" text-anchor="middle" fill="#b9a57c" font-family="Georgia,serif" font-size="13">No X/Y path in this program</text>
              <text x="50%" y="55%" text-anchor="middle" fill="#8b7c61" font-family="Georgia,serif" font-size="9">Preview generated locally from uploaded G-code</text>
            </svg>
            """;
    }

    private sealed record PreviewSegment(
        double StartX,
        double StartY,
        double EndX,
        double EndY,
        bool IsDrawing);

    private readonly record struct GCodeWord(char Letter, string Value);

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex ParentheticalCommentPattern();

    [GeneratedRegex(@"([A-Z])\s*([-+]?(?:\d+(?:\.\d*)?|\.\d+))")]
    private static partial Regex WordPattern();
}
