using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;

namespace CustomFoilSolver.Geometry.Import;

public sealed class SectionCanonicalizer
{
    public SectionCanonicalizationResult Canonicalize(
        GeometryImportRequest request,
        IReadOnlyList<SectionCanonicalizerElement> elements)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(elements);

        var allPoints = elements.SelectMany(element => element.Points).ToArray();
        var sectionMinX = allPoints.Min(point => point.X);
        var sectionMaxX = allPoints.Max(point => point.X);
        var sourceSectionChord = sectionMaxX - sectionMinX;
        if (!double.IsFinite(sourceSectionChord) || sourceSectionChord <= 0.0)
        {
            return SectionCanonicalizationResult.Reject(
                new GeometryDiagnostic(
                    GeometryDiagnosticCodes.ReferenceChordMissing,
                    GeometryDiagnosticSeverity.Error,
                    "Declared section geometry does not define a positive section chord."));
        }

        var scale = request.PhysicalReferenceChord / sourceSectionChord;
        var canonicalElements = elements
            .Select(element => new SectionElement(
                element.ElementId,
                element.InputOrder,
                element.SourceName,
                element.Points
                    .Select(point => new SectionPoint(
                        (point.X - sectionMinX) * scale,
                        point.Y * scale))
                    .ToArray(),
                request.FrameHint))
            .ToArray();

        return SectionCanonicalizationResult.Accept(canonicalElements);
    }
}

public sealed record SectionCanonicalizerElement(
    string ElementId,
    int InputOrder,
    string? SourceName,
    IReadOnlyList<SeligSourcePoint> Points);

public sealed record SectionCanonicalizationResult(
    bool Succeeded,
    IReadOnlyList<SectionElement>? Elements,
    GeometryDiagnostic? Error)
{
    public static SectionCanonicalizationResult Accept(IReadOnlyList<SectionElement> elements)
    {
        return new SectionCanonicalizationResult(true, elements, null);
    }

    public static SectionCanonicalizationResult Reject(GeometryDiagnostic error)
    {
        return new SectionCanonicalizationResult(false, null, error);
    }
}
