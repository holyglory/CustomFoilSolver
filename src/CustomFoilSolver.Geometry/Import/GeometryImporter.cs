using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;

namespace CustomFoilSolver.Geometry.Import;

public sealed class GeometryImporter
{
    private static readonly CanonicalSectionFrame DefaultFrame = new(
        "Default",
        "Leading edge at X=0, chord aligned to +X, upper surface positive Y.");

    private readonly SeligParser _seligParser;

    public GeometryImporter(SeligParser seligParser)
    {
        _seligParser = seligParser ?? throw new ArgumentNullException(nameof(seligParser));
    }

    public GeometryImportResult Import(GeometryImportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.InputFormat != GeometryInputFormat.Selig)
        {
            return Reject(
                new GeometryDiagnostic(
                    GeometryDiagnosticCodes.ParseUnsupportedFormat,
                    GeometryDiagnosticSeverity.Error,
                    "Only SELIG geometry input is currently supported."));
        }

        try
        {
            var parsedElements = request.Elements
                .Select((element, index) => new ParsedElement(index, element, _seligParser.Parse(element.ElementId, element.RawText, element.SourceName)))
                .ToArray();

            var sectionMinX = parsedElements
                .SelectMany(element => element.Result.Points)
                .Min(point => point.X);

            var canonicalElements = parsedElements
                .Select(element => BuildSectionElement(element, request, sectionMinX))
                .ToArray();

            var events = parsedElements
                .SelectMany(element => element.Result.Diagnostics.Events)
                .ToArray();

            var diagnostics = GeometryDiagnostics.Create(events, []);
            var referenceMetadata = new GeometryReferenceMetadata(
                request.PhysicalReferenceChord,
                request.PhysicalReferenceChord,
                1.0,
                "ExplicitPhysicalChord",
                "ReferenceChordTimesUnitSpan");

            var geometry = new SectionGeometry(
                request.SectionName,
                DefaultFrame,
                canonicalElements,
                referenceMetadata,
                diagnostics);

            return new GeometryImportResult(true, geometry, referenceMetadata, diagnostics);
        }
        catch (FormatException exception)
        {
            return Reject(new GeometryDiagnostic(
                GeometryDiagnosticCodes.ParseUnsupportedFormat,
                GeometryDiagnosticSeverity.Error,
                exception.Message));
        }
    }

    private static SectionElement BuildSectionElement(ParsedElement parsedElement, GeometryImportRequest request, double sectionMinX)
    {
        var points = parsedElement.Result.Points;
        var sourceMinX = points.Min(point => point.X);
        var sourceMaxX = points.Max(point => point.X);
        var normalizedChord = sourceMaxX - sourceMinX;
        if (normalizedChord <= 0.0)
        {
            throw new FormatException($"Unsupported SELIG payload: element '{parsedElement.Input.ElementId}' does not define a positive chord.");
        }

        var scale = request.PhysicalReferenceChord / normalizedChord;
        var canonicalLoop = points
            .Select(point => new SectionPoint(
                (point.X - sectionMinX) * scale,
                point.Y * scale))
            .ToArray();

        return new SectionElement(
            parsedElement.Input.ElementId,
            parsedElement.InputOrder,
            parsedElement.Input.SourceName ?? parsedElement.Result.Header,
            canonicalLoop,
            request.FrameHint);
    }

    private static GeometryImportResult Reject(GeometryDiagnostic error)
    {
        var diagnostics = GeometryDiagnostics.Create([], [error]);
        return new GeometryImportResult(false, null, null, diagnostics);
    }

    private sealed record ParsedElement(int InputOrder, GeometryElementInput Input, SeligParseResult Result);
}
