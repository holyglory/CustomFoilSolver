namespace CustomFoilSolver.Meshing.Cartesian;

public sealed record CutCellClipProgress(
    double FractionComplete,
    string Message,
    int? CurrentCellCount = null)
{
    public double FractionComplete { get; } = double.IsFinite(FractionComplete)
        ? Math.Clamp(FractionComplete, 0.0, 1.0)
        : throw new ArgumentOutOfRangeException(nameof(FractionComplete), "Cut-cell clipping progress fraction must be finite.");

    public string Message { get; } = string.IsNullOrWhiteSpace(Message)
        ? throw new ArgumentException("Cut-cell clipping progress message is required.", nameof(Message))
        : Message;

    public int? CurrentCellCount { get; } = CurrentCellCount is null || CurrentCellCount >= 0
        ? CurrentCellCount
        : throw new ArgumentOutOfRangeException(nameof(CurrentCellCount), "Cut-cell clipping current cell count must be non-negative when provided.");
}
