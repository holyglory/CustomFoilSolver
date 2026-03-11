using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Numerics.Surface;

namespace CustomFoilSolver.Numerics.Results;

public sealed record SingleRunMetadata(TurbulenceModelKind ModelKind, string ModelId)
{
    public TurbulenceModelKind ModelKind { get; } = Enum.IsDefined(ModelKind)
        ? ModelKind
        : throw new ArgumentOutOfRangeException(nameof(ModelKind), "Model kind must be a known enum value.");

    public string ModelId { get; } = string.IsNullOrWhiteSpace(ModelId)
        ? throw new ArgumentException("Model id is required.", nameof(ModelId))
        : ModelId;
}

public sealed record SingleRunResult(
    double Lift,
    double Drag,
    double Cx,
    double Cy,
    double ReferenceArea,
    IReadOnlyList<SurfacePressureSeries> CpByBody,
    IReadOnlyList<CaseValidationDiagnostic> Warnings,
    SingleRunMetadata Metadata)
{
    public double Lift { get; } = double.IsFinite(Lift)
        ? Lift
        : throw new ArgumentOutOfRangeException(nameof(Lift), "Lift must be finite.");

    public double Drag { get; } = double.IsFinite(Drag)
        ? Drag
        : throw new ArgumentOutOfRangeException(nameof(Drag), "Drag must be finite.");

    public double Cx { get; } = double.IsFinite(Cx)
        ? Cx
        : throw new ArgumentOutOfRangeException(nameof(Cx), "Cx must be finite.");

    public double Cy { get; } = double.IsFinite(Cy)
        ? Cy
        : throw new ArgumentOutOfRangeException(nameof(Cy), "Cy must be finite.");

    public double ReferenceArea { get; } = ReferenceArea > 0.0 && double.IsFinite(ReferenceArea)
        ? ReferenceArea
        : throw new ArgumentOutOfRangeException(nameof(ReferenceArea), "Reference area must be finite and positive.");

    public IReadOnlyList<SurfacePressureSeries> CpByBody { get; } = CpByBody is { Count: > 0 }
        ? CpByBody
        : throw new ArgumentException("Single-run results must contain at least one body pressure series.", nameof(CpByBody));

    public IReadOnlyList<CaseValidationDiagnostic> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));

    public SingleRunMetadata Metadata { get; } = Metadata ?? throw new ArgumentNullException(nameof(Metadata));

    public TurbulenceModelKind ModelKind => Metadata.ModelKind;

    public string ModelId => Metadata.ModelId;

    public bool HasWarnings => Warnings.Count > 0;
}
