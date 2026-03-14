namespace CustomFoilSolver.Contracts;

public sealed record SingleCaseVisualizationRequest(
    SingleCaseSolveRequest Solve,
    VisualizationRequestOptions Visualization,
    string OutputRoot,
    string? ArtifactId = null)
{
    public SingleCaseSolveRequest Solve { get; } = Solve ?? throw new ArgumentNullException(nameof(Solve));

    public VisualizationRequestOptions Visualization { get; } = Visualization ?? throw new ArgumentNullException(nameof(Visualization));

    public string OutputRoot { get; } = string.IsNullOrWhiteSpace(OutputRoot)
        ? throw new ArgumentException("Output root is required.", nameof(OutputRoot))
        : OutputRoot;

    public string? ArtifactId { get; } = ArtifactId;
}
