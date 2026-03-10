using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Physics;

namespace CustomFoilSolver.Numerics.Solvers;

public sealed record IterationSample(
    int Iteration,
    double MaximumMassResidual,
    double L2MassResidual,
    double BoundaryMassImbalance,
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

    public double MinimumDensity { get; } = MinimumDensity > 0.0 && double.IsFinite(MinimumDensity)
        ? MinimumDensity
        : throw new ArgumentOutOfRangeException(nameof(MinimumDensity), "Minimum density must be finite and positive.");

    public double MaximumDensity { get; } = MaximumDensity >= MinimumDensity && double.IsFinite(MaximumDensity)
        ? MaximumDensity
        : throw new ArgumentOutOfRangeException(nameof(MaximumDensity), "Maximum density must be finite and greater than or equal to minimum density.");
}

public sealed record SteadyRestartHandle(
    SimulationCase Case,
    ControlVolumeMesh Mesh,
    LowMachFlowModel FlowModel,
    FreestreamBoundaryCondition FreestreamBoundary,
    FlowFieldState Fields,
    IReadOnlyList<IterationSample> IterationHistory,
    IReadOnlyList<CaseValidationDiagnostic> Warnings)
{
    public SimulationCase Case { get; } = Case ?? throw new ArgumentNullException(nameof(Case));

    public ControlVolumeMesh Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));

    public LowMachFlowModel FlowModel { get; } = FlowModel ?? throw new ArgumentNullException(nameof(FlowModel));

    public FreestreamBoundaryCondition FreestreamBoundary { get; } = FreestreamBoundary ?? throw new ArgumentNullException(nameof(FreestreamBoundary));

    public FlowFieldState Fields { get; } = Fields ?? throw new ArgumentNullException(nameof(Fields));

    public IReadOnlyList<IterationSample> IterationHistory { get; } = IterationHistory ?? throw new ArgumentNullException(nameof(IterationHistory));

    public IReadOnlyList<CaseValidationDiagnostic> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));

    public int CompletedIterations => IterationHistory.Count;
}

public sealed record SteadySolveState(
    SimulationCase Case,
    ControlVolumeMesh Mesh,
    FlowFieldState Fields,
    LowMachFlowModel FlowModel,
    FreestreamBoundaryCondition FreestreamBoundary,
    IReadOnlyList<IterationSample> IterationHistory,
    SteadyRestartHandle RestartHandle,
    IReadOnlyList<CaseValidationDiagnostic> Warnings)
{
    public SimulationCase Case { get; } = Case ?? throw new ArgumentNullException(nameof(Case));

    public ControlVolumeMesh Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));

    public FlowFieldState Fields { get; } = Fields ?? throw new ArgumentNullException(nameof(Fields));

    public LowMachFlowModel FlowModel { get; } = FlowModel ?? throw new ArgumentNullException(nameof(FlowModel));

    public FreestreamBoundaryCondition FreestreamBoundary { get; } = FreestreamBoundary ?? throw new ArgumentNullException(nameof(FreestreamBoundary));

    public IReadOnlyList<IterationSample> IterationHistory { get; } = IterationHistory ?? throw new ArgumentNullException(nameof(IterationHistory));

    public SteadyRestartHandle RestartHandle { get; } = RestartHandle ?? throw new ArgumentNullException(nameof(RestartHandle));

    public IReadOnlyList<CaseValidationDiagnostic> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));
}
