using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Sections;
using NetTopologySuite.Geometries;
using NetTopologySuite.Operation.Valid;

namespace CustomFoilSolver.Geometry.Validation;

public sealed class SectionTopologyAnalyzer
{
    private readonly GeometryFactory _geometryFactory = new();
    private readonly GeometryValidationOptions _options;

    public SectionTopologyAnalyzer(GeometryValidationOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public GeometryDiagnostics Analyze(SectionGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);

        var elements = geometry.Elements
            .Select(element => new AnalyzedElement(element, CreatePolygon(element)))
            .OrderBy(item => item.Element.InputOrder)
            .ToArray();

        var errors = new List<GeometryDiagnostic>();

        foreach (var element in elements)
        {
            var validityError = GetValidityError(element);
            if (validityError is not null)
            {
                errors.Add(validityError);
            }
        }

        for (var index = 0; index < elements.Length; index++)
        {
            for (var otherIndex = index + 1; otherIndex < elements.Length; otherIndex++)
            {
                var pairError = AnalyzePair(elements[index], elements[otherIndex], geometry.ReferenceMetadata!.ReferenceChord);
                if (pairError is not null)
                {
                    errors.Add(pairError);
                }
            }
        }

        return GeometryDiagnostics.Create([], errors);
    }

    private Polygon CreatePolygon(SectionElement element)
    {
        if (element.CanonicalLoop.Count < 4)
        {
            throw new ArgumentException($"Element '{element.ElementId}' must contain at least four canonical points.", nameof(element));
        }

        var coordinates = element.CanonicalLoop
            .Select(point => new Coordinate(point.X, point.Y))
            .ToList();

        var first = coordinates[0];
        var last = coordinates[^1];
        if (!first.Equals2D(last))
        {
            coordinates.Add(new Coordinate(first.X, first.Y));
        }

        var ring = _geometryFactory.CreateLinearRing([.. coordinates]);
        return _geometryFactory.CreatePolygon(ring);
    }

    private static GeometryDiagnostic? GetValidityError(AnalyzedElement element)
    {
        var validator = new IsValidOp(element.Polygon);
        var validationError = validator.ValidationError;
        if (validationError is null)
        {
            return null;
        }

        var code = validationError.ErrorType == TopologyValidationErrors.DisconnectedInteriors
            ? GeometryDiagnosticCodes.TopologyDisconnectedInterior
            : GeometryDiagnosticCodes.TopologySelfIntersection;

        return new GeometryDiagnostic(
            code,
            GeometryDiagnosticSeverity.Error,
            validationError.Message,
            element.Element.ElementId);
    }

    private GeometryDiagnostic? AnalyzePair(AnalyzedElement first, AnalyzedElement second, double referenceChord)
    {
        if (first.Polygon.Contains(second.Polygon))
        {
            return CreateRelationshipDiagnostic(
                GeometryDiagnosticCodes.MultiElementContained,
                "Element contains another declared element, which is not allowed for isolated multi-body geometry.",
                first,
                second);
        }

        if (second.Polygon.Contains(first.Polygon))
        {
            return CreateRelationshipDiagnostic(
                GeometryDiagnosticCodes.MultiElementContained,
                "Element contains another declared element, which is not allowed for isolated multi-body geometry.",
                second,
                first);
        }

        var overlap = first.Polygon.Intersection(second.Polygon);
        if (!overlap.IsEmpty && overlap.Area > 0.0)
        {
            return CreateRelationshipDiagnostic(
                GeometryDiagnosticCodes.MultiElementOverlap,
                "Declared elements overlap and cannot be accepted as separate bodies.",
                first,
                second);
        }

        var gapTolerance = _options.GetGapAmbiguityTolerance(referenceChord);
        var distance = first.Polygon.Distance(second.Polygon);
        if (distance < gapTolerance)
        {
            return new GeometryDiagnostic(
                GeometryDiagnosticCodes.MultiGapBelowTolerance,
                GeometryDiagnosticSeverity.Error,
                "Minimum gap between declared elements is below the ambiguity tolerance.",
                first.Element.ElementId,
                second.Element.ElementId,
                measuredValue: distance,
                tolerance: gapTolerance);
        }

        return null;
    }

    private static GeometryDiagnostic CreateRelationshipDiagnostic(
        string code,
        string message,
        AnalyzedElement first,
        AnalyzedElement second)
    {
        return new GeometryDiagnostic(
            code,
            GeometryDiagnosticSeverity.Error,
            message,
            first.Element.ElementId,
            second.Element.ElementId);
    }

    private sealed record AnalyzedElement(SectionElement Element, Polygon Polygon);
}
