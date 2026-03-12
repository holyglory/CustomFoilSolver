using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Physics;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Turbulence;

namespace CustomFoilSolver.Numerics.Solvers;

public sealed record TurbulentIterationSample(
    int Iteration,
    double MaximumMassResidual,
    double L2MassResidual,
    double BoundaryMassImbalance,
    double MaximumKResidual,
    double MaximumOmegaResidual,
    double MaximumEddyViscosity,
    double MinimumDensity,
    double MaximumDensity)
{
    public int Iteration { get; } = Iteration > 0
        ? Iteration
        : throw new ArgumentOutOfRangeException(nameof(Iteration), "Iteration must be positive.");

    public double MaximumMassResidual { get; } = MaximumMassResidual >= 0.0 && double.IsFinite(MaximumMassResidual)
        ? MaximumMassResidual
        : throw new ArgumentOutOfRangeException(nameof(MaximumMassResidual), "Maximum mass residual must be finite and zero or greater.");

    public double L2MassResidual { get; } = L2MassResidual >= 0.0 && double.IsFinite(L2MassResidual)
        ? L2MassResidual
        : throw new ArgumentOutOfRangeException(nameof(L2MassResidual), "L2 mass residual must be finite and zero or greater.");

    public double BoundaryMassImbalance { get; } = double.IsFinite(BoundaryMassImbalance)
        ? BoundaryMassImbalance
        : throw new ArgumentOutOfRangeException(nameof(BoundaryMassImbalance), "Boundary mass imbalance must be finite.");

    public double MaximumKResidual { get; } = MaximumKResidual >= 0.0 && double.IsFinite(MaximumKResidual)
        ? MaximumKResidual
        : throw new ArgumentOutOfRangeException(nameof(MaximumKResidual), "Maximum k residual must be finite and zero or greater.");

    public double MaximumOmegaResidual { get; } = MaximumOmegaResidual >= 0.0 && double.IsFinite(MaximumOmegaResidual)
        ? MaximumOmegaResidual
        : throw new ArgumentOutOfRangeException(nameof(MaximumOmegaResidual), "Maximum omega residual must be finite and zero or greater.");

    public double MaximumEddyViscosity { get; } = MaximumEddyViscosity >= 0.0 && double.IsFinite(MaximumEddyViscosity)
        ? MaximumEddyViscosity
        : throw new ArgumentOutOfRangeException(nameof(MaximumEddyViscosity), "Maximum eddy viscosity must be finite and zero or greater.");

    public double MinimumDensity { get; } = MinimumDensity > 0.0 && double.IsFinite(MinimumDensity)
        ? MinimumDensity
        : throw new ArgumentOutOfRangeException(nameof(MinimumDensity), "Minimum density must be finite and positive.");

    public double MaximumDensity { get; } = MaximumDensity >= MinimumDensity && double.IsFinite(MaximumDensity)
        ? MaximumDensity
        : throw new ArgumentOutOfRangeException(nameof(MaximumDensity), "Maximum density must be finite and greater than or equal to minimum density.");
}

public sealed record TurbulentRestartHandle(
    TurbulentRunRequest Request,
    ControlVolumeMesh Mesh,
    LowMachFlowModel FlowModel,
    FreestreamBoundaryCondition FreestreamBoundary,
    FlowFieldState Fields,
    TurbulenceFieldState TurbulenceFields,
    WallDistanceField WallDistance,
    int IterationLimit,
    IReadOnlyList<TurbulentIterationSample> IterationHistory,
    IReadOnlyList<SingleRunForceSample> ForceHistory,
    IReadOnlyList<CaseValidationDiagnostic> Warnings)
{
    public TurbulentRunRequest Request { get; } = Request ?? throw new ArgumentNullException(nameof(Request));

    public SimulationCase Case => Request.Case;

    public TurbulenceModelKind ModelKind => Request.ModelKind;

    public ControlVolumeMesh Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));

    public LowMachFlowModel FlowModel { get; } = FlowModel ?? throw new ArgumentNullException(nameof(FlowModel));

    public FreestreamBoundaryCondition FreestreamBoundary { get; } = FreestreamBoundary ?? throw new ArgumentNullException(nameof(FreestreamBoundary));

    public FlowFieldState Fields { get; } = Fields ?? throw new ArgumentNullException(nameof(Fields));

    public TurbulenceFieldState TurbulenceFields { get; } = TurbulenceFields ?? throw new ArgumentNullException(nameof(TurbulenceFields));

    public WallDistanceField WallDistance { get; } = WallDistance ?? throw new ArgumentNullException(nameof(WallDistance));

    public int IterationLimit { get; } = IterationLimit > 0
        ? IterationLimit
        : throw new ArgumentOutOfRangeException(nameof(IterationLimit), "Iteration limit must be positive.");

    public IReadOnlyList<TurbulentIterationSample> IterationHistory { get; } = IterationHistory ?? throw new ArgumentNullException(nameof(IterationHistory));

    public IReadOnlyList<SingleRunForceSample> ForceHistory { get; } = ForceHistory ?? throw new ArgumentNullException(nameof(ForceHistory));

    public IReadOnlyList<CaseValidationDiagnostic> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));

    public int CompletedIterations => IterationHistory.Count;

    public double SourceAngleOfAttackDegrees => Case.Freestream.AngleOfAttackDegrees;
}

public sealed record TurbulentSolveState(
    TurbulentRunRequest Request,
    ControlVolumeMesh Mesh,
    FlowFieldState Fields,
    TurbulenceFieldState TurbulenceFields,
    WallDistanceField WallDistance,
    LowMachFlowModel FlowModel,
    FreestreamBoundaryCondition FreestreamBoundary,
    string ModelId,
    int IterationLimit,
    IReadOnlyList<TurbulentIterationSample> IterationHistory,
    IReadOnlyList<SingleRunForceSample> ForceHistory,
    SolveTerminalStatus Status,
    SingleRunTerminationEvidence TerminationEvidence,
    TurbulentRestartHandle RestartHandle,
    IReadOnlyList<CaseValidationDiagnostic> Warnings)
{
    public TurbulentRunRequest Request { get; } = Request ?? throw new ArgumentNullException(nameof(Request));

    public SimulationCase Case => Request.Case;

    public TurbulenceModelKind ModelKind => Request.ModelKind;

    public ControlVolumeMesh Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));

    public FlowFieldState Fields { get; } = Fields ?? throw new ArgumentNullException(nameof(Fields));

    public TurbulenceFieldState TurbulenceFields { get; } = TurbulenceFields ?? throw new ArgumentNullException(nameof(TurbulenceFields));

    public WallDistanceField WallDistance { get; } = WallDistance ?? throw new ArgumentNullException(nameof(WallDistance));

    public LowMachFlowModel FlowModel { get; } = FlowModel ?? throw new ArgumentNullException(nameof(FlowModel));

    public FreestreamBoundaryCondition FreestreamBoundary { get; } = FreestreamBoundary ?? throw new ArgumentNullException(nameof(FreestreamBoundary));

    public string ModelId { get; } = string.IsNullOrWhiteSpace(ModelId)
        ? throw new ArgumentException("Model id is required.", nameof(ModelId))
        : ModelId;

    public int IterationLimit { get; } = IterationLimit > 0
        ? IterationLimit
        : throw new ArgumentOutOfRangeException(nameof(IterationLimit), "Iteration limit must be positive.");

    public IReadOnlyList<TurbulentIterationSample> IterationHistory { get; } = IterationHistory ?? throw new ArgumentNullException(nameof(IterationHistory));

    public IReadOnlyList<SingleRunForceSample> ForceHistory { get; } = ForceHistory ?? throw new ArgumentNullException(nameof(ForceHistory));

    public SolveTerminalStatus Status { get; } = Enum.IsDefined(Status)
        ? Status
        : throw new ArgumentOutOfRangeException(nameof(Status), "Terminal status must be a known enum value.");

    public SingleRunTerminationEvidence TerminationEvidence { get; } = TerminationEvidence ?? throw new ArgumentNullException(nameof(TerminationEvidence));

    public TurbulentRestartHandle RestartHandle { get; } = RestartHandle ?? throw new ArgumentNullException(nameof(RestartHandle));

    public IReadOnlyList<CaseValidationDiagnostic> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));
}
