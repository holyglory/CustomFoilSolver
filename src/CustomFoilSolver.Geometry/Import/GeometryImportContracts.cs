using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Sections;

namespace CustomFoilSolver.Geometry.Import;

public enum GeometryInputFormat
{
    Selig,
}

public sealed record GeometryFrameHint(string FrameId, string? Notes)
{
    public string FrameId { get; } = string.IsNullOrWhiteSpace(FrameId)
        ? throw new ArgumentException("Frame identifier is required.", nameof(FrameId))
        : FrameId;
}

public sealed record GeometryElementInput(string ElementId, string RawText, string? SourceName = null)
{
    public string ElementId { get; } = string.IsNullOrWhiteSpace(ElementId)
        ? throw new ArgumentException("Element identifier is required.", nameof(ElementId))
        : ElementId;

    public string RawText { get; } = string.IsNullOrWhiteSpace(RawText)
        ? throw new ArgumentException("Raw geometry text is required.", nameof(RawText))
        : RawText;
}

public sealed record GeometryImportRequest
{
    public GeometryImportRequest(
        double physicalReferenceChord,
        IReadOnlyList<GeometryElementInput> elements,
        GeometryInputFormat inputFormat = GeometryInputFormat.Selig,
        GeometryFrameHint? frameHint = null,
        string? sectionName = null)
    {
        PhysicalReferenceChord = physicalReferenceChord > 0.0
            ? physicalReferenceChord
            : throw new ArgumentOutOfRangeException(nameof(physicalReferenceChord), "Physical reference chord must be positive.");

        Elements = elements is { Count: > 0 }
            ? elements
            : throw new ArgumentException("At least one geometry element is required.", nameof(elements));

        InputFormat = inputFormat;
        FrameHint = frameHint;
        SectionName = sectionName;
    }

    public double PhysicalReferenceChord { get; }

    public IReadOnlyList<GeometryElementInput> Elements { get; }

    public GeometryInputFormat InputFormat { get; }

    public GeometryFrameHint? FrameHint { get; }

    public string? SectionName { get; }
}

public sealed record GeometryImportResult(
    bool Accepted,
    SectionGeometry? Geometry,
    GeometryReferenceMetadata? ReferenceMetadata,
    GeometryDiagnostics Diagnostics)
{
    public GeometryDiagnostics Diagnostics { get; } = Diagnostics ?? throw new ArgumentNullException(nameof(Diagnostics));
}
