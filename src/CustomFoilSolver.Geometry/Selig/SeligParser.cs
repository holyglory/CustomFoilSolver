using System.Globalization;
using CustomFoilSolver.Geometry.Diagnostics;

namespace CustomFoilSolver.Geometry.Selig;

public sealed class SeligParser
{
    public SeligParseResult Parse(string elementId, string rawText, string? sourceName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(elementId);
        ArgumentException.ThrowIfNullOrWhiteSpace(rawText);

        var lines = rawText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var meaningfulLines = lines
            .Select((line, index) => new SourceLine(index + 1, line.Trim()))
            .Where(line => line.Text.Length > 0 && !line.Text.StartsWith('#'))
            .ToList();

        if (meaningfulLines.Count < 2)
        {
            throw new FormatException("Unsupported SELIG payload: missing header or coordinate rows.");
        }

        var header = meaningfulLines[0].Text;
        var events = new List<GeometryDiagnostic>();
        var points = new List<SeligSourcePoint>();

        for (var index = 1; index < meaningfulLines.Count; index++)
        {
            var line = meaningfulLines[index];
            var parts = line.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2)
            {
                throw new FormatException($"Unsupported SELIG payload: coordinate row '{line.Text}' is not a two-value point.");
            }

            if (index == 1 && LooksLikeLeadingCountDeclaration(parts, meaningfulLines.Count - 1))
            {
                throw new FormatException("Unsupported SELIG payload: alternate count-declared coordinate layouts are not accepted.");
            }

            if (!double.TryParse(parts[0], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var x) ||
                !double.TryParse(parts[1], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var y) ||
                !double.IsFinite(x) ||
                !double.IsFinite(y))
            {
                throw new FormatException($"Unsupported SELIG payload: coordinate row '{line.Text}' could not be parsed.");
            }

            points.Add(new SeligSourcePoint(x, y, line.LineNumber, points.Count));
        }

        if (points.Count < 4)
        {
            throw new FormatException("Unsupported SELIG payload: too few coordinate rows were provided.");
        }

        while (points.Count > 4 && AreEqual(points[^1], points[^2]))
        {
            points.RemoveAt(points.Count - 1);
            events.Add(new GeometryDiagnostic(
                GeometryDiagnosticCodes.NormalizeDuplicateTrailingEdge,
                GeometryDiagnosticSeverity.Info,
                "Removed repeated trailing-edge endpoint.",
                elementId));
        }

        var leadingEdgeIndex = FindLeadingEdgeIndex(points);
        if (leadingEdgeIndex <= 0 || leadingEdgeIndex >= points.Count - 1)
        {
            throw new FormatException("Unsupported SELIG payload: could not identify a standard leading-edge turn.");
        }

        if (ShouldReverse(points, leadingEdgeIndex))
        {
            points.Reverse();
            events.Add(new GeometryDiagnostic(
                GeometryDiagnosticCodes.NormalizeReversedTraversal,
                GeometryDiagnosticSeverity.Info,
                "Normalized reverse traversal into standard SELIG order.",
                elementId));
        }

        return new SeligParseResult(
            elementId,
            header,
            sourceName,
            points,
            new GeometryDiagnostics(events, []));
    }

    private static int FindLeadingEdgeIndex(IReadOnlyList<SeligSourcePoint> points)
    {
        var minX = points.Min(point => point.X);
        for (var index = 0; index < points.Count; index++)
        {
            if (Math.Abs(points[index].X - minX) <= 1e-12)
            {
                return index;
            }
        }

        return -1;
    }

    private static bool ShouldReverse(IReadOnlyList<SeligSourcePoint> points, int leadingEdgeIndex)
    {
        var upperAverage = points.Take(leadingEdgeIndex).Average(point => point.Y);
        var lowerAverage = points.Skip(leadingEdgeIndex + 1).Average(point => point.Y);
        return upperAverage < lowerAverage;
    }

    private static bool LooksLikeLeadingCountDeclaration(IReadOnlyList<string> parts, int coordinateLineCount)
    {
        return coordinateLineCount >= 5 &&
            double.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var first) &&
            double.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var second) &&
            first > 1.0 &&
            second > 1.0;
    }

    private static bool AreEqual(SeligSourcePoint first, SeligSourcePoint second)
    {
        return Math.Abs(first.X - second.X) <= 1e-12 &&
               Math.Abs(first.Y - second.Y) <= 1e-12;
    }

    private readonly record struct SourceLine(int LineNumber, string Text);
}
