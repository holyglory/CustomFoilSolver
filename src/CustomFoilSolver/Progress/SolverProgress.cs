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
    double? AngleOfAttackDegrees = null)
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
        null when SweepPointIndex is null && SweepPointCount is null => null,
        null => throw new ArgumentException("Angle of attack is required when sweep point metadata is present.", nameof(AngleOfAttackDegrees)),
        _ when !double.IsFinite(AngleOfAttackDegrees.Value) => throw new ArgumentOutOfRangeException(nameof(AngleOfAttackDegrees), "Angle of attack must be finite when present."),
        _ => AngleOfAttackDegrees,
    };
}
