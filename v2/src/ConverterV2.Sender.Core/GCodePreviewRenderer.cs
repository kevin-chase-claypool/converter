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
    private const double MotorDegreesPerBedRevolution = 4331.97;
    private const int ProgressBands = 100;

    public static string Render(string title, string gCode)
    {
        ArgumentNullException.ThrowIfNull(gCode);
        var document = ReadSegments(gCode);
        var safeTitle = SecurityElement.Escape(
            string.IsNullOrWhiteSpace(title) ? "G-code preview" : title.Trim()) ??
            "G-code preview";
        var drawingSegments = document.Segments
            .Where(segment => segment.IsDrawing)
            .ToArray();
        if (drawingSegments.Length == 0)
        {
            return RenderEmpty(safeTitle);
        }

        var minX = Math.Min(0.0, drawingSegments.Min(segment =>
            Math.Min(segment.StartX, segment.EndX)));
        var maxX = Math.Max(0.0, drawingSegments.Max(segment =>
            Math.Max(segment.StartX, segment.EndX)));
        var minY = Math.Min(0.0, drawingSegments.Min(segment =>
            Math.Min(segment.StartY, segment.EndY)));
        var maxY = Math.Max(0.0, drawingSegments.Max(segment =>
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
        var completedBands = Enumerable.Range(0, ProgressBands)
            .Select(_ => new StringBuilder())
            .ToArray();
        var firstCommandByBand = Enumerable.Repeat(
            int.MaxValue,
            ProgressBands).ToArray();
        var lastCommandByBand = new int[ProgressBands];
        var totalMoves = Math.Max(1, document.TotalEligibleMoves);
        foreach (var segment in document.Segments)
        {
            var path = segment.IsDrawing ? drawPath : rapidPath;
            path.Append('M').Append(Point(segment.StartX, segment.StartY))
                .Append(" L").Append(Point(segment.EndX, segment.EndY)).Append(' ');
            if (segment.IsDrawing)
            {
                var band = Math.Clamp(
                    (int)(((segment.Ordinal - 1L) * ProgressBands) / totalMoves),
                    0,
                    ProgressBands - 1);
                completedBands[band]
                    .Append('M').Append(Point(segment.StartX, segment.StartY))
                    .Append(" L").Append(Point(segment.EndX, segment.EndY)).Append(' ');
                firstCommandByBand[band] = Math.Min(
                    firstCommandByBand[band],
                    segment.CommandOrdinal);
                lastCommandByBand[band] = Math.Max(
                    lastCommandByBand[band],
                    segment.CommandOrdinal);
            }
        }

        var completedMarkup = new StringBuilder();
        for (var band = 0; band < completedBands.Length; band++)
        {
            if (completedBands[band].Length == 0)
            {
                continue;
            }

            completedMarkup.Append(
                $"<path class=\"completed-band\" data-progress-band=\"{band}\" " +
                $"data-command-start=\"{firstCommandByBand[band]}\" " +
                $"data-command-end=\"{lastCommandByBand[band]}\" " +
                $"d=\"{completedBands[band]}\"/>");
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
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {ViewWidth:F0} {ViewHeight:F0}" role="img" aria-label="{safeTitle}" class="plasma-preview" data-machine-min-x="{machineMinX}" data-machine-max-y="{machineMaxY}" data-machine-scale="{machineScale}" data-offset-x="{machineOffsetX}" data-offset-y="{machineOffsetY}" data-bed-center-x="{centerParts[0]}" data-bed-center-y="{centerParts[1]}">
              <title>{safeTitle}</title>
              <defs>
                <radialGradient id="plasma-head-gradient">
                  <stop offset="0" stop-color="#ffffff"/>
                  <stop offset=".42" stop-color="#e9f7ff"/>
                  <stop offset=".48" stop-color="#59c7ff" stop-opacity=".75"/>
                  <stop offset="1" stop-color="#59c7ff" stop-opacity="0"/>
                </radialGradient>
              </defs>
              <rect width="100%" height="100%" rx="2" fill="#050607"/>
              <circle class="bed-envelope" cx="{centerParts[0]}" cy="{centerParts[1]}" r="{bedRadius:F2}" fill="none" stroke="#272c32" stroke-width="1"/>
              <path class="rapid-path" d="{rapidPath}" fill="none" stroke="#171b20" stroke-width="0.55" stroke-linecap="round" opacity="0.18"/>
              <g class="bed-layer">
                <path class="draw-path" d="{drawPath}" fill="none" stroke="#343940" stroke-width="1.15" stroke-linecap="round" stroke-linejoin="round"/>
                <g class="completed-bands">{completedMarkup}</g>
              </g>
              <g class="plasma-head" visibility="hidden">
                <circle r="7" fill="url(#plasma-head-gradient)" opacity=".9"/>
                <circle class="plasma-spark plasma-spark-a" cx="3.6" cy="-2.2" r=".75"/>
                <circle class="plasma-spark plasma-spark-b" cx="-3.2" cy="2.7" r=".6"/>
                <circle class="plasma-spark plasma-spark-c" cx="-1.5" cy="-4.1" r=".5"/>
                <circle class="live-pen-marker" r="1.9" fill="#ffffff"/>
              </g>
              <text class="live-preview-caption" x="10" y="18" fill="#8d98a3" font-family="Georgia,serif" font-size="10">LIVE PLASMA · graphite pending · white completed</text>
            </svg>
            """;
    }

    private static PreviewDocument ReadSegments(string gCode)
    {
        var segments = new List<PreviewSegment>();
        var lineCount = 1 + gCode.Count(character => character == '\n');
        var stride = Math.Max(1, (int)Math.Ceiling(lineCount / (double)MaximumSegments));
        var x = 0.0;
        var y = 0.0;
        var a = 0.0;
        var absolute = true;
        var drawing = false;
        var eligibleMoves = 0;
        var commandOrdinal = 0;
        using var reader = new StringReader(gCode);
        while (reader.ReadLine() is { } rawLine)
        {
            if (!string.IsNullOrWhiteSpace(rawLine))
            {
                commandOrdinal++;
            }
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
            var nextA = a;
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
                else if (word.Letter == 'A')
                {
                    nextA = absolute ? value : a + value;
                }
            }

            if (nextX.Equals(x) && nextY.Equals(y) && nextA.Equals(a))
            {
                continue;
            }

            eligibleMoves++;
            if (eligibleMoves % stride == 0 && segments.Count < MaximumSegments)
            {
                var start = ToBed(x, y, a);
                var end = ToBed(nextX, nextY, nextA);
                segments.Add(new PreviewSegment(
                    start.X,
                    start.Y,
                    end.X,
                    end.Y,
                    drawing,
                    eligibleMoves,
                    commandOrdinal));
            }

            x = nextX;
            y = nextY;
            a = nextA;
        }

        return new PreviewDocument(segments, eligibleMoves);
    }

    private static BedPoint ToBed(double machineX, double machineY, double motorDegrees)
    {
        var bedDegrees = motorDegrees * 360.0 / MotorDegreesPerBedRevolution;
        var radians = bedDegrees * Math.PI / 180.0;
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);
        return new BedPoint(
            (machineX * cos) + (machineY * sin),
            (-machineX * sin) + (machineY * cos));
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
              <rect width="100%" height="100%" rx="2" fill="#050607"/>
              <text x="50%" y="48%" text-anchor="middle" fill="#8d98a3" font-family="Georgia,serif" font-size="13">No drawing motion in this program</text>
              <text x="50%" y="55%" text-anchor="middle" fill="#505962" font-family="Georgia,serif" font-size="9">Preview generated locally from uploaded G-code</text>
            </svg>
            """;
    }

    private sealed record PreviewDocument(
        IReadOnlyList<PreviewSegment> Segments,
        int TotalEligibleMoves);

    private sealed record PreviewSegment(
        double StartX,
        double StartY,
        double EndX,
        double EndY,
        bool IsDrawing,
        int Ordinal,
        int CommandOrdinal);

    private readonly record struct BedPoint(double X, double Y);

    private readonly record struct GCodeWord(char Letter, string Value);

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex ParentheticalCommentPattern();

    [GeneratedRegex(@"([A-Z])\s*([-+]?(?:\d+(?:\.\d*)?|\.\d+))")]
    private static partial Regex WordPattern();
}
