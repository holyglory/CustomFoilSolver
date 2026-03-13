namespace CustomFoilSolver.Benchmarks;

public sealed record BenchmarkArtifacts(
    string JsonSummaryPath,
    string MarkdownReportPath,
    string CsvPath,
    string? PairedPolarPlotPath,
    int PointCount)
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

    public string? PairedPolarPlotPath { get; } = string.IsNullOrWhiteSpace(PairedPolarPlotPath)
        ? null
        : PairedPolarPlotPath;

    public int PointCount { get; } = PointCount >= 0
        ? PointCount
        : throw new ArgumentOutOfRangeException(nameof(PointCount), "Point count must be zero or greater.");
}
