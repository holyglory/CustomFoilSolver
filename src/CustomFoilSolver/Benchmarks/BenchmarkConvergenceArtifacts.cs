namespace CustomFoilSolver.Benchmarks;

public sealed record BenchmarkConvergenceArtifacts(
    string JsonSummaryPath,
    string MarkdownReportPath,
    string CsvPath,
    IReadOnlyList<string> PlotPaths,
    int LevelCount,
    int AngleCount)
{
    public string JsonSummaryPath { get; } = string.IsNullOrWhiteSpace(JsonSummaryPath)
        ? throw new ArgumentException("JSON summary path is required.", nameof(JsonSummaryPath))
        : JsonSummaryPath;

    public string MarkdownReportPath { get; } = string.IsNullOrWhiteSpace(MarkdownReportPath)
        ? throw new ArgumentException("Markdown report path is required.", nameof(MarkdownReportPath))
        : MarkdownReportPath;

    public string CsvPath { get; } = string.IsNullOrWhiteSpace(CsvPath)
        ? throw new ArgumentException("CSV path is required.", nameof(CsvPath))
        : CsvPath;

    public IReadOnlyList<string> PlotPaths { get; } = PlotPaths is { Count: > 0 }
        ? PlotPaths
        : throw new ArgumentException("At least one convergence plot path is required.", nameof(PlotPaths));

    public int LevelCount { get; } = LevelCount > 0
        ? LevelCount
        : throw new ArgumentOutOfRangeException(nameof(LevelCount), "Level count must be positive.");

    public int AngleCount { get; } = AngleCount > 0
        ? AngleCount
        : throw new ArgumentOutOfRangeException(nameof(AngleCount), "Angle count must be positive.");
}
