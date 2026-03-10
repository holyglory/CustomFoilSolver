using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Geometry.Validation;

namespace CustomFoilSolver.Geometry.Import;

public sealed class GeometryPointNormalizer
{
    private readonly GeometryValidationOptions _options;

    public GeometryPointNormalizer(GeometryValidationOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public GeometryPointNormalizationResult Normalize(
        GeometryImportRequest request,
        IReadOnlyList<GeometryPointNormalizationElement> elements)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(elements);

        var tolerance = _options.GetDuplicatePointTolerance(request.PhysicalReferenceChord);
        var normalizedElements = new List<GeometryPointNormalizationElement>(elements.Count);
        var events = new List<GeometryDiagnostic>();

        foreach (var element in elements)
        {
            var normalizedPoints = NormalizeElement(element, tolerance, events);
            normalizedElements.Add(element with { Points = normalizedPoints });
        }

        return new GeometryPointNormalizationResult(normalizedElements, events);
    }

    private static IReadOnlyList<SeligSourcePoint> NormalizeElement(
        GeometryPointNormalizationElement element,
        double tolerance,
        List<GeometryDiagnostic> events)
    {
        var normalized = new List<SeligSourcePoint>(element.Points.Count);
        for (var index = 0; index < element.Points.Count; index++)
        {
            var point = element.Points[index];
            if (normalized.Count > 0)
            {
                var previous = normalized[^1];
                var distance = GetDistance(previous, point);
                var remainingPointCount = element.Points.Count - index - 1;
                var isRepeatedClosingPoint = index == element.Points.Count - 1 &&
                    normalized.Count > 2 &&
                    GetDistance(normalized[0], point) <= tolerance;

                if (distance <= tolerance &&
                    normalized.Count + remainingPointCount >= 4 &&
                    !isRepeatedClosingPoint)
                {
                    events.Add(new GeometryDiagnostic(
                        GeometryDiagnosticCodes.NormalizeDuplicatePoint,
                        GeometryDiagnosticSeverity.Info,
                        "Removed a consecutive duplicate point within the duplicate-point tolerance.",
                        element.ElementId,
                        sourceName: element.SourceName,
                        sourceLine: point.SourceLine,
                        sourcePointIndex: point.SourcePointIndex,
                        measuredValue: distance,
                        tolerance: tolerance));
                    continue;
                }
            }

            normalized.Add(point);
        }

        while (normalized.Count > 4)
        {
            if (normalized.Count < 2)
            {
                break;
            }

            var first = normalized[0];
            var last = normalized[^1];
            var penultimate = normalized[^2];
            var distance = GetDistance(first, last);
            var penultimateDistance = GetDistance(first, penultimate);
            if (distance > tolerance || penultimateDistance > tolerance)
            {
                break;
            }

            events.Add(new GeometryDiagnostic(
                GeometryDiagnosticCodes.NormalizeDuplicateTrailingEdge,
                GeometryDiagnosticSeverity.Info,
                "Removed a repeated closing point within the duplicate-point tolerance.",
                element.ElementId,
                sourceName: element.SourceName,
                sourceLine: last.SourceLine,
                sourcePointIndex: last.SourcePointIndex,
                measuredValue: distance,
                tolerance: tolerance));
            normalized.RemoveAt(normalized.Count - 1);
        }

        return normalized;
    }

    private static double GetDistance(SeligSourcePoint first, SeligSourcePoint second)
    {
        return Math.Sqrt(Math.Pow(second.X - first.X, 2) + Math.Pow(second.Y - first.Y, 2));
    }
}

public sealed record GeometryPointNormalizationElement(
    string ElementId,
    int InputOrder,
    string? SourceName,
    IReadOnlyList<SeligSourcePoint> Points);

public sealed record GeometryPointNormalizationResult(
    IReadOnlyList<GeometryPointNormalizationElement> Elements,
    IReadOnlyList<GeometryDiagnostic> Events);
