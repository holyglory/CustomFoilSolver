namespace CustomFoilSolver.Meshing.Generation;

public sealed record MeshGenerationProgress(
    double FractionComplete,
    string Stage,
    string Message,
    int? CurrentCellCount = null)
{
    public double FractionComplete { get; } = double.IsFinite(FractionComplete)
        ? Math.Clamp(FractionComplete, 0.0, 1.0)
        : throw new ArgumentOutOfRangeException(nameof(FractionComplete), "Mesh-generation progress fraction must be finite.");

    public string Stage { get; } = string.IsNullOrWhiteSpace(Stage)
        ? throw new ArgumentException("Mesh-generation progress stage is required.", nameof(Stage))
        : Stage;

    public string Message { get; } = string.IsNullOrWhiteSpace(Message)
        ? throw new ArgumentException("Mesh-generation progress message is required.", nameof(Message))
        : Message;

    public int? CurrentCellCount { get; } = CurrentCellCount is null || CurrentCellCount >= 0
        ? CurrentCellCount
        : throw new ArgumentOutOfRangeException(nameof(CurrentCellCount), "Mesh-generation current cell count must be non-negative when provided.");
}
