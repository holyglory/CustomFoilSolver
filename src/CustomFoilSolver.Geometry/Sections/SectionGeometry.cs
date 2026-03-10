using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Import;

namespace CustomFoilSolver.Geometry.Sections;

public readonly record struct SectionPoint(double X, double Y);

public sealed record CanonicalSectionFrame(string FrameId, string Description)
{
    public string FrameId { get; } = string.IsNullOrWhiteSpace(FrameId)
        ? throw new ArgumentException("Frame identifier is required.", nameof(FrameId))
        : FrameId;

    public string Description { get; } = string.IsNullOrWhiteSpace(Description)
        ? throw new ArgumentException("Frame description is required.", nameof(Description))
        : Description;
}

public sealed record GeometryReferenceMetadata(
    double ReferenceChord,
    double ReferenceArea,
    double UnitSpan,
    string ChordSource,
    string AreaConvention,
    string AxisConvention)
{
    public double ReferenceChord { get; } = ReferenceChord > 0.0
        ? ReferenceChord
        : throw new ArgumentOutOfRangeException(nameof(ReferenceChord), "Reference chord must be positive.");

    public double ReferenceArea { get; } = ReferenceArea > 0.0
        ? ReferenceArea
        : throw new ArgumentOutOfRangeException(nameof(ReferenceArea), "Reference area must be positive.");

    public double UnitSpan { get; } = UnitSpan > 0.0
        ? UnitSpan
        : throw new ArgumentOutOfRangeException(nameof(UnitSpan), "Unit span must be positive.");

    public string ChordSource { get; } = string.IsNullOrWhiteSpace(ChordSource)
        ? throw new ArgumentException("Chord source is required.", nameof(ChordSource))
        : ChordSource;

    public string AreaConvention { get; } = string.IsNullOrWhiteSpace(AreaConvention)
        ? throw new ArgumentException("Area convention is required.", nameof(AreaConvention))
        : AreaConvention;

    public string AxisConvention { get; } = string.IsNullOrWhiteSpace(AxisConvention)
        ? throw new ArgumentException("Axis convention is required.", nameof(AxisConvention))
        : AxisConvention;
}

public sealed record SectionElement(
    string ElementId,
    int InputOrder,
    string? SourceName,
    IReadOnlyList<SectionPoint> CanonicalLoop,
    GeometryFrameHint? CallerFrameHint)
{
    public string ElementId { get; } = string.IsNullOrWhiteSpace(ElementId)
        ? throw new ArgumentException("Element identifier is required.", nameof(ElementId))
        : ElementId;

    public int InputOrder { get; } = InputOrder >= 0
        ? InputOrder
        : throw new ArgumentOutOfRangeException(nameof(InputOrder), "Input order must be zero or greater.");

    public IReadOnlyList<SectionPoint> CanonicalLoop { get; } = CanonicalLoop ?? throw new ArgumentNullException(nameof(CanonicalLoop));
}

public sealed record SectionGeometry(
    string? SectionName,
    CanonicalSectionFrame Frame,
    IReadOnlyList<SectionElement> Elements,
    GeometryReferenceMetadata? ReferenceMetadata,
    GeometryDiagnostics Diagnostics)
{
    public CanonicalSectionFrame Frame { get; } = Frame ?? throw new ArgumentNullException(nameof(Frame));

    public IReadOnlyList<SectionElement> Elements { get; } = Elements is { Count: > 0 }
        ? Elements
        : throw new ArgumentException("At least one section element is required.", nameof(Elements));

    public GeometryDiagnostics Diagnostics { get; } = Diagnostics ?? throw new ArgumentNullException(nameof(Diagnostics));
}
