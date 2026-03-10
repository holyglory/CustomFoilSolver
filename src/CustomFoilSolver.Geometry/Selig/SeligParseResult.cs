using CustomFoilSolver.Geometry.Diagnostics;

namespace CustomFoilSolver.Geometry.Selig;

public sealed record SeligSourcePoint(double X, double Y, int SourceLine, int SourcePointIndex);

public sealed record SeligParseResult(
    string ElementId,
    string Header,
    string? SourceName,
    IReadOnlyList<SeligSourcePoint> Points,
    GeometryDiagnostics Diagnostics)
{
    public string ElementId { get; } = string.IsNullOrWhiteSpace(ElementId)
        ? throw new ArgumentException("Element identifier is required.", nameof(ElementId))
        : ElementId;

    public string Header { get; } = Header ?? string.Empty;

    public IReadOnlyList<SeligSourcePoint> Points { get; } = Points is { Count: > 0 }
        ? Points
        : throw new ArgumentException("At least one parsed point is required.", nameof(Points));

    public GeometryDiagnostics Diagnostics { get; } = Diagnostics ?? throw new ArgumentNullException(nameof(Diagnostics));
}
