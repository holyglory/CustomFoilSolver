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
    string Message)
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
}
