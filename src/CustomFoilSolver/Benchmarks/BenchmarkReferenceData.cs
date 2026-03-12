using CustomFoilSolver.Numerics.Results;

namespace CustomFoilSolver.Benchmarks;

public sealed record BenchmarkPointSourceReference(
    string SourceId,
    string Citation,
    string SourceUrl,
    string ExtractedFrom,
    string ExtractionMethod,
    string Notes)
{
    public string SourceId { get; } = string.IsNullOrWhiteSpace(SourceId)
        ? throw new ArgumentException("Benchmark point source id is required.", nameof(SourceId))
        : SourceId;

    public string Citation { get; } = string.IsNullOrWhiteSpace(Citation)
        ? throw new ArgumentException("Benchmark point citation is required.", nameof(Citation))
        : Citation;

    public string SourceUrl { get; } = string.IsNullOrWhiteSpace(SourceUrl)
        ? throw new ArgumentException("Benchmark point source URL is required.", nameof(SourceUrl))
        : SourceUrl;

    public string ExtractedFrom { get; } = string.IsNullOrWhiteSpace(ExtractedFrom)
        ? throw new ArgumentException("Benchmark point extraction origin is required.", nameof(ExtractedFrom))
        : ExtractedFrom;

    public string ExtractionMethod { get; } = string.IsNullOrWhiteSpace(ExtractionMethod)
        ? throw new ArgumentException("Benchmark point extraction method is required.", nameof(ExtractionMethod))
        : ExtractionMethod;

    public string Notes { get; } = string.IsNullOrWhiteSpace(Notes)
        ? throw new ArgumentException("Benchmark point extraction notes are required.", nameof(Notes))
        : Notes;
}

public sealed record BenchmarkReferencePoint(
    double AngleOfAttackDegrees,
    SolveTerminalStatus ExpectedRuntimeStatus,
    double Lift,
    double Drag,
    double Cx,
    double Cy,
    string Notes,
    BenchmarkPointSourceReference SourceReference)
{
    public double AngleOfAttackDegrees { get; } = double.IsFinite(AngleOfAttackDegrees)
        ? AngleOfAttackDegrees
        : throw new ArgumentOutOfRangeException(nameof(AngleOfAttackDegrees), "Benchmark angle of attack must be finite.");

    public SolveTerminalStatus ExpectedRuntimeStatus { get; } = Enum.IsDefined(ExpectedRuntimeStatus)
        ? ExpectedRuntimeStatus
        : throw new ArgumentOutOfRangeException(nameof(ExpectedRuntimeStatus), "Expected runtime status must be a known enum value.");

    public double Lift { get; } = double.IsFinite(Lift)
        ? Lift
        : throw new ArgumentOutOfRangeException(nameof(Lift), "Benchmark lift must be finite.");

    public double Drag { get; } = double.IsFinite(Drag)
        ? Drag
        : throw new ArgumentOutOfRangeException(nameof(Drag), "Benchmark drag must be finite.");

    public double Cx { get; } = double.IsFinite(Cx)
        ? Cx
        : throw new ArgumentOutOfRangeException(nameof(Cx), "Benchmark Cx must be finite.");

    public double Cy { get; } = double.IsFinite(Cy)
        ? Cy
        : throw new ArgumentOutOfRangeException(nameof(Cy), "Benchmark Cy must be finite.");

    public string Notes { get; } = string.IsNullOrWhiteSpace(Notes)
        ? throw new ArgumentException("Benchmark point notes are required.", nameof(Notes))
        : Notes;

    public BenchmarkPointSourceReference SourceReference { get; } = SourceReference ?? throw new ArgumentNullException(nameof(SourceReference));
}

public sealed record BenchmarkReferenceData(
    string CaseId,
    BenchmarkSourceKind SelectedSourceKind,
    BenchmarkGateMode GateMode,
    IReadOnlyList<BenchmarkReferencePoint> Points)
{
    public string CaseId { get; } = string.IsNullOrWhiteSpace(CaseId)
        ? throw new ArgumentException("Benchmark reference-data case id is required.", nameof(CaseId))
        : CaseId;

    public BenchmarkSourceKind SelectedSourceKind { get; } = Enum.IsDefined(SelectedSourceKind)
        ? SelectedSourceKind
        : throw new ArgumentOutOfRangeException(nameof(SelectedSourceKind), "Benchmark source kind must be a known enum value.");

    public BenchmarkGateMode GateMode { get; } = Enum.IsDefined(GateMode)
        ? GateMode
        : throw new ArgumentOutOfRangeException(nameof(GateMode), "Benchmark gate mode must be a known enum value.");

    public IReadOnlyList<BenchmarkReferencePoint> Points { get; } = Points is { Count: > 0 }
        ? Points
        : throw new ArgumentException("Benchmark reference data must contain at least one point.", nameof(Points));
}
