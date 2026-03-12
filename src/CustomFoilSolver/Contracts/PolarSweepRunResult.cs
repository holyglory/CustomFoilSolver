using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Numerics.Results;

namespace CustomFoilSolver.Contracts;

public sealed record PolarSweepPointReference(
    int PointIndex,
    int PointCount,
    double AngleOfAttackDegrees)
{
    public int PointIndex { get; } = PointIndex >= 0
        ? PointIndex
        : throw new ArgumentOutOfRangeException(nameof(PointIndex), "Point index must be zero or greater.");

    public int PointCount { get; } = PointCount > 0
        ? PointCount
        : throw new ArgumentOutOfRangeException(nameof(PointCount), "Point count must be positive.");

    public double AngleOfAttackDegrees { get; } = double.IsFinite(AngleOfAttackDegrees)
        ? AngleOfAttackDegrees
        : throw new ArgumentOutOfRangeException(nameof(AngleOfAttackDegrees), "Angle of attack must be finite.");
}

public enum PolarSweepPointStatus
{
    CaseRejected,
    Converged,
    Stalled,
    Diverged,
    IterationLimitReached,
}

public sealed record PolarSweepPointExecution(
    int FirstExecutionIndex,
    int FinalExecutionIndex,
    int AttemptCount,
    bool WarmStartAttempted,
    int? InitialWarmStartSourcePointIndex,
    int? InitialWarmStartSourceExecutionIndex,
    bool RetriedCold)
{
    public int FirstExecutionIndex { get; } = FirstExecutionIndex >= 0
        ? FirstExecutionIndex
        : throw new ArgumentOutOfRangeException(nameof(FirstExecutionIndex), "First execution index must be zero or greater.");

    public int FinalExecutionIndex { get; } = FinalExecutionIndex >= FirstExecutionIndex
        ? FinalExecutionIndex
        : throw new ArgumentOutOfRangeException(nameof(FinalExecutionIndex), "Final execution index must be greater than or equal to the first execution index.");

    public int AttemptCount { get; } = AttemptCount > 0
        ? AttemptCount
        : throw new ArgumentOutOfRangeException(nameof(AttemptCount), "Attempt count must be positive.");

    public bool WarmStartAttempted { get; } = WarmStartAttempted;

    public int? InitialWarmStartSourcePointIndex { get; } = InitialWarmStartSourcePointIndex switch
    {
        null when WarmStartAttempted => throw new ArgumentException(
            "A warm-start source point index is required when warm start was attempted.",
            nameof(InitialWarmStartSourcePointIndex)),
        < 0 => throw new ArgumentOutOfRangeException(
            nameof(InitialWarmStartSourcePointIndex),
            "Warm-start source point index must be zero or greater when present."),
        _ => InitialWarmStartSourcePointIndex,
    };

    public int? InitialWarmStartSourceExecutionIndex { get; } = InitialWarmStartSourceExecutionIndex switch
    {
        null when WarmStartAttempted => throw new ArgumentException(
            "A warm-start source execution index is required when warm start was attempted.",
            nameof(InitialWarmStartSourceExecutionIndex)),
        < 0 => throw new ArgumentOutOfRangeException(
            nameof(InitialWarmStartSourceExecutionIndex),
            "Warm-start source execution index must be zero or greater when present."),
        _ => InitialWarmStartSourceExecutionIndex,
    };

    public bool RetriedCold { get; } = RetriedCold;
}

public sealed record PolarSweepPathDependenceCheck(
    int ReplayExecutionIndex,
    PolarSweepPointStatus ReplayStatus,
    double? DeltaCx,
    double? DeltaCy,
    double CoefficientTolerance,
    bool WarningIssued,
    string Message)
{
    public int ReplayExecutionIndex { get; } = ReplayExecutionIndex >= 0
        ? ReplayExecutionIndex
        : throw new ArgumentOutOfRangeException(nameof(ReplayExecutionIndex), "Replay execution index must be zero or greater.");

    public PolarSweepPointStatus ReplayStatus { get; } = Enum.IsDefined(ReplayStatus)
        ? ReplayStatus
        : throw new ArgumentOutOfRangeException(nameof(ReplayStatus), "Replay status must be a known enum value.");

    public double? DeltaCx { get; } = DeltaCx is null || double.IsFinite(DeltaCx.Value)
        ? DeltaCx
        : throw new ArgumentOutOfRangeException(nameof(DeltaCx), "Delta Cx must be finite when present.");

    public double? DeltaCy { get; } = DeltaCy is null || double.IsFinite(DeltaCy.Value)
        ? DeltaCy
        : throw new ArgumentOutOfRangeException(nameof(DeltaCy), "Delta Cy must be finite when present.");

    public double CoefficientTolerance { get; } = CoefficientTolerance >= 0.0 && double.IsFinite(CoefficientTolerance)
        ? CoefficientTolerance
        : throw new ArgumentOutOfRangeException(nameof(CoefficientTolerance), "Coefficient tolerance must be finite and zero or greater.");

    public bool WarningIssued { get; } = WarningIssued;

    public string Message { get; } = string.IsNullOrWhiteSpace(Message)
        ? throw new ArgumentException("Path-dependence message is required.", nameof(Message))
        : Message;
}

public enum PolarSweepPolarPointSourceKind
{
    Converged,
    Interpolated,
    Unavailable,
}

public sealed record PolarSweepPolarPoint(
    PolarSweepPointReference Point,
    PolarSweepPolarPointSourceKind SourceKind,
    double? Lift,
    double? Drag,
    double? Cx,
    double? Cy,
    double? ReferenceArea)
{
    public PolarSweepPointReference Point { get; } = Point ?? throw new ArgumentNullException(nameof(Point));

    public PolarSweepPolarPointSourceKind SourceKind { get; } = Enum.IsDefined(SourceKind)
        ? SourceKind
        : throw new ArgumentOutOfRangeException(nameof(SourceKind), "Polar point source kind must be a known enum value.");

    public double? Lift { get; } = ValidateOptionalFinite(nameof(Lift), Lift);

    public double? Drag { get; } = ValidateOptionalFinite(nameof(Drag), Drag);

    public double? Cx { get; } = ValidateOptionalFinite(nameof(Cx), Cx);

    public double? Cy { get; } = ValidateOptionalFinite(nameof(Cy), Cy);

    public double? ReferenceArea { get; } = ReferenceArea switch
    {
        null when SourceKind == PolarSweepPolarPointSourceKind.Unavailable => null,
        null => throw new ArgumentException("Reference area is required for converged or interpolated polar points.", nameof(ReferenceArea)),
        <= 0.0 => throw new ArgumentOutOfRangeException(nameof(ReferenceArea), "Reference area must be positive when present."),
        _ when !double.IsFinite(ReferenceArea.Value) => throw new ArgumentOutOfRangeException(nameof(ReferenceArea), "Reference area must be finite when present."),
        _ => ReferenceArea,
    };

    public bool IsInterpolated => SourceKind == PolarSweepPolarPointSourceKind.Interpolated;

    private static double? ValidateOptionalFinite(string paramName, double? value)
    {
        return value is null || double.IsFinite(value.Value)
            ? value
            : throw new ArgumentOutOfRangeException(paramName, $"{paramName} must be finite when present.");
    }
}

public sealed record PolarSweepDerivedPolar(IReadOnlyList<PolarSweepPolarPoint> Points)
{
    public IReadOnlyList<PolarSweepPolarPoint> Points { get; } = Points ?? throw new ArgumentNullException(nameof(Points));
}

public sealed record PolarSweepPointResult(
    PolarSweepPointReference Point,
    SingleCaseSolveResult Result,
    PolarSweepPointExecution Execution,
    PolarSweepPathDependenceCheck? PathDependence = null)
{
    public PolarSweepPointReference Point { get; } = Point ?? throw new ArgumentNullException(nameof(Point));

    public SingleCaseSolveResult Result { get; } = Result ?? throw new ArgumentNullException(nameof(Result));

    public PolarSweepPointExecution Execution { get; } = Execution ?? throw new ArgumentNullException(nameof(Execution));

    public PolarSweepPathDependenceCheck? PathDependence { get; } = PathDependence;

    public PolarSweepPointStatus Status => Result switch
    {
        SingleCaseSolveResult.CaseRejected => PolarSweepPointStatus.CaseRejected,
        SingleCaseSolveResult.Completed completed => completed.Status switch
        {
            SolveTerminalStatus.Converged => PolarSweepPointStatus.Converged,
            SolveTerminalStatus.Stalled => PolarSweepPointStatus.Stalled,
            SolveTerminalStatus.Diverged => PolarSweepPointStatus.Diverged,
            SolveTerminalStatus.IterationLimitReached => PolarSweepPointStatus.IterationLimitReached,
            _ => throw new NotSupportedException($"Unsupported terminal status '{completed.Status}'."),
        },
        _ => throw new NotSupportedException($"Unsupported sweep point result type '{Result.GetType().Name}'."),
    };

    public SingleRunResult? Outputs => Result switch
    {
        SingleCaseSolveResult.Completed completed => completed.Outputs,
        _ => null,
    };

    public IReadOnlyList<CaseValidationDiagnostic> Warnings => Result switch
    {
        SingleCaseSolveResult.CaseRejected rejected => rejected.Preflight.Diagnostics.Warnings,
        SingleCaseSolveResult.Completed completed => completed.Warnings,
        _ => Array.Empty<CaseValidationDiagnostic>(),
    };

    public SingleRunOutcome? AdvancedDetail => Result switch
    {
        SingleCaseSolveResult.Completed completed => completed.AdvancedDetail,
        _ => null,
    };

    public bool Converged => Status == PolarSweepPointStatus.Converged;
}

public sealed record PolarSweepRunResult(
    IReadOnlyList<PolarSweepPointResult> Points,
    SingleCaseSolveResult? SetupFailure = null,
    PolarSweepDerivedPolar? Polar = null)
{
    public IReadOnlyList<PolarSweepPointResult> Points { get; } = Points switch
    {
        null => throw new ArgumentNullException(nameof(Points)),
        { Count: 0 } when SetupFailure is null => throw new ArgumentException(
            "Sweep results must contain at least one point when setup succeeded.",
            nameof(Points)),
        { Count: > 0 } when SetupFailure is not null => throw new ArgumentException(
            "Sweep setup failures cannot coexist with retained point results.",
            nameof(Points)),
        _ => Points,
    };

    public SingleCaseSolveResult? SetupFailure { get; } = SetupFailure;

    public PolarSweepDerivedPolar? Polar { get; } = Polar;

    public bool SetupAccepted => SetupFailure is null;

    public bool HasConvergedPoints => Points.Any(point => point.Converged);
}
