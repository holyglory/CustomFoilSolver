namespace CustomFoilSolver.Contracts;

public sealed record VisualizationArtifacts(
    string OutputDirectory,
    string JsonSummaryPath,
    string MarkdownReportPath,
    string GridCsvPath,
    string SurfaceCsvPath,
    string PressureContourPath,
    string SpeedContourPath,
    string CpPlotPath,
    string WallShearPlotPath)
{
    public string OutputDirectory { get; } = ValidatePath(OutputDirectory, nameof(OutputDirectory));

    public string JsonSummaryPath { get; } = ValidatePath(JsonSummaryPath, nameof(JsonSummaryPath));

    public string MarkdownReportPath { get; } = ValidatePath(MarkdownReportPath, nameof(MarkdownReportPath));

    public string GridCsvPath { get; } = ValidatePath(GridCsvPath, nameof(GridCsvPath));

    public string SurfaceCsvPath { get; } = ValidatePath(SurfaceCsvPath, nameof(SurfaceCsvPath));

    public string PressureContourPath { get; } = ValidatePath(PressureContourPath, nameof(PressureContourPath));

    public string SpeedContourPath { get; } = ValidatePath(SpeedContourPath, nameof(SpeedContourPath));

    public string CpPlotPath { get; } = ValidatePath(CpPlotPath, nameof(CpPlotPath));

    public string WallShearPlotPath { get; } = ValidatePath(WallShearPlotPath, nameof(WallShearPlotPath));

    private static string ValidatePath(string value, string paramName)
    {
        return string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Artifact path is required.", paramName)
            : value;
    }
}
