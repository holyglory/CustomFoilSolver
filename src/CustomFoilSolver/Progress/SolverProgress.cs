namespace CustomFoilSolver.Progress;

public enum SolverProgressStage
{
    ImportingGeometry,
    GeneratingMesh,
    ValidatingCase,
    Solving,
    AssemblingResult,
}

public sealed record SolverProgress(
    SolverProgressStage Stage,
    int CompletedMilestones,
    int TotalMilestones,
    string Message,
    int? SweepPointIndex = null,
    int? SweepPointCount = null,
    double? AngleOfAttackDegrees = null,
    int? SweepExecutionIndex = null,
    int? SweepAttemptNumber = null)
{
    public SolverProgressStage Stage { get; } = Enum.IsDefined(Stage)
        ? Stage
        : throw new ArgumentOutOfRangeException(nameof(Stage), "Solver progress stage must be a known enum value.");

    public int CompletedMilestones { get; } = CompletedMilestones >= 0
        ? CompletedMilestones
        : throw new ArgumentOutOfRangeException(nameof(CompletedMilestones), "Completed milestones must be zero or greater.");

    public int TotalMilestones { get; } = TotalMilestones > 0
        ? TotalMilestones
        : throw new ArgumentOutOfRangeException(nameof(TotalMilestones), "Total milestones must be positive.");

    public string Message { get; } = string.IsNullOrWhiteSpace(Message)
        ? throw new ArgumentException("Progress message is required.", nameof(Message))
        : Message;

    public int? SweepPointIndex { get; } = SweepPointIndex switch
    {
        null => null,
        < 0 => throw new ArgumentOutOfRangeException(nameof(SweepPointIndex), "Sweep point index must be zero or greater when present."),
        _ => SweepPointIndex,
    };

    public int? SweepPointCount { get; } = SweepPointCount switch
    {
        null when SweepPointIndex is null && AngleOfAttackDegrees is null => null,
        null => throw new ArgumentException("Sweep point count is required when sweep point metadata is present.", nameof(SweepPointCount)),
        <= 0 => throw new ArgumentOutOfRangeException(nameof(SweepPointCount), "Sweep point count must be positive when present."),
        _ => SweepPointCount,
    };

    public double? AngleOfAttackDegrees { get; } = AngleOfAttackDegrees switch
    {
        null when SweepPointIndex is null && SweepPointCount is null && SweepExecutionIndex is null && SweepAttemptNumber is null => null,
        null => throw new ArgumentException("Angle of attack is required when sweep point metadata is present.", nameof(AngleOfAttackDegrees)),
        _ when !double.IsFinite(AngleOfAttackDegrees.Value) => throw new ArgumentOutOfRangeException(nameof(AngleOfAttackDegrees), "Angle of attack must be finite when present."),
        _ => AngleOfAttackDegrees,
    };

    public int? SweepExecutionIndex { get; } = SweepExecutionIndex switch
    {
        null when SweepPointIndex is null && SweepPointCount is null && AngleOfAttackDegrees is null && SweepAttemptNumber is null => null,
        null => throw new ArgumentException("Sweep execution index is required when sweep point metadata is present.", nameof(SweepExecutionIndex)),
        < 0 => throw new ArgumentOutOfRangeException(nameof(SweepExecutionIndex), "Sweep execution index must be zero or greater when present."),
        _ => SweepExecutionIndex,
    };

    public int? SweepAttemptNumber { get; } = SweepAttemptNumber switch
    {
        null when SweepPointIndex is null && SweepPointCount is null && AngleOfAttackDegrees is null && SweepExecutionIndex is null => null,
        null => throw new ArgumentException("Sweep attempt number is required when sweep point metadata is present.", nameof(SweepAttemptNumber)),
        <= 0 => throw new ArgumentOutOfRangeException(nameof(SweepAttemptNumber), "Sweep attempt number must be positive when present."),
        _ => SweepAttemptNumber,
    };
}
