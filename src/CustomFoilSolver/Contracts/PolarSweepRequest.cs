using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Solvers;

namespace CustomFoilSolver.Contracts;

public enum PolarSweepExecutionOrder
{
    AsRequested,
    AscendingAngleOfAttack,
    DescendingAngleOfAttack,
}

public enum PolarSweepWarmStartMode
{
    Disabled,
    LastConvergedPoint,
}

public enum PolarSweepRetryMode
{
    None,
    ColdRetryWarmStartedFailures,
}

public sealed record PolarSweepRetryPolicy(
    PolarSweepRetryMode Mode = PolarSweepRetryMode.ColdRetryWarmStartedFailures,
    int MaxAttemptsPerPoint = 2)
{
    public PolarSweepRetryMode Mode { get; } = Enum.IsDefined(Mode)
        ? Mode
        : throw new ArgumentOutOfRangeException(nameof(Mode), "Sweep retry mode must be a known enum value.");

    public int MaxAttemptsPerPoint { get; } = MaxAttemptsPerPoint switch
    {
        <= 0 => throw new ArgumentOutOfRangeException(nameof(MaxAttemptsPerPoint), "Max attempts per point must be positive."),
        > 1 when Mode == PolarSweepRetryMode.None => throw new ArgumentOutOfRangeException(
            nameof(MaxAttemptsPerPoint),
            "Retry mode None only supports a single attempt per point."),
        _ => MaxAttemptsPerPoint,
    };
}

public sealed record PolarSweepRequest(
    GeometryImportRequest Geometry,
    MeshGenerationPreset MeshPreset,
    MeshGenerationOverrides? MeshOverrides,
    MeshOperatingPointHint? MeshOperatingPointHint,
    WorkingMediumDefinition Medium,
    double SpeedMetersPerSecond,
    IReadOnlyList<double> AnglesOfAttackDegrees,
    TurbulenceModelKind ModelKind,
    TurbulenceInitializationPolicy? Initialization,
    TurbulentFlowSolverOptions? SolverOptions,
    PolarSweepExecutionOrder ExecutionOrder = PolarSweepExecutionOrder.AscendingAngleOfAttack,
    PolarSweepWarmStartMode WarmStartMode = PolarSweepWarmStartMode.LastConvergedPoint,
    PolarSweepRetryPolicy? RetryPolicy = null)
{
    public GeometryImportRequest Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));

    public MeshGenerationPreset MeshPreset { get; } = Enum.IsDefined(MeshPreset)
        ? MeshPreset
        : throw new ArgumentOutOfRangeException(nameof(MeshPreset), "Mesh preset must be a known enum value.");

    public MeshGenerationOverrides? MeshOverrides { get; } = MeshOverrides;

    public MeshOperatingPointHint? MeshOperatingPointHint { get; } = MeshOperatingPointHint;

    public WorkingMediumDefinition Medium { get; } = Medium ?? throw new ArgumentNullException(nameof(Medium));

    public double SpeedMetersPerSecond { get; } = SpeedMetersPerSecond > 0.0 && double.IsFinite(SpeedMetersPerSecond)
        ? SpeedMetersPerSecond
        : throw new ArgumentOutOfRangeException(nameof(SpeedMetersPerSecond), "Sweep speed must be finite and positive.");

    public IReadOnlyList<double> AnglesOfAttackDegrees { get; } = AnglesOfAttackDegrees is { Count: > 0 }
        && AnglesOfAttackDegrees.All(double.IsFinite)
        ? AnglesOfAttackDegrees
        : throw new ArgumentException("Sweep angles must contain at least one finite value.", nameof(AnglesOfAttackDegrees));

    public TurbulenceModelKind ModelKind { get; } = Enum.IsDefined(ModelKind)
        ? ModelKind
        : throw new ArgumentOutOfRangeException(nameof(ModelKind), "Turbulence model kind must be a known enum value.");

    public TurbulenceInitializationPolicy? Initialization { get; } = Initialization;

    public TurbulentFlowSolverOptions? SolverOptions { get; } = SolverOptions;

    public PolarSweepExecutionOrder ExecutionOrder { get; } = Enum.IsDefined(ExecutionOrder)
        ? ExecutionOrder
        : throw new ArgumentOutOfRangeException(nameof(ExecutionOrder), "Sweep execution order must be a known enum value.");

    public PolarSweepWarmStartMode WarmStartMode { get; } = Enum.IsDefined(WarmStartMode)
        ? WarmStartMode
        : throw new ArgumentOutOfRangeException(nameof(WarmStartMode), "Sweep warm-start mode must be a known enum value.");

    public PolarSweepRetryPolicy RetryPolicy { get; } = RetryPolicy ?? new PolarSweepRetryPolicy();
}
