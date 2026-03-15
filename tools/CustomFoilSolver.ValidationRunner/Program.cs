using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Services;

var options = ValidationStudyOptions.Parse(args);
Directory.CreateDirectory(options.OutputRoot);

var solver = new CustomFoilSolverFacade();
var catalog = new BenchmarkCatalog();
var benchmarkWriter = new BenchmarkArtifactWriter();
var studyWriter = new ValidationStudyArtifactWriter();

var cases = catalog.LoadCases()
    .Where(benchmarkCase => benchmarkCase.CaseId.StartsWith("uiuc-", StringComparison.Ordinal))
    .Where(benchmarkCase => options.SelectedCaseIds.Count == 0 || options.SelectedCaseIds.Contains(benchmarkCase.CaseId))
    .OrderBy(benchmarkCase => benchmarkCase.DisplayName, StringComparer.Ordinal)
    .ToArray();

if (cases.Length == 0)
{
    throw new InvalidOperationException("No UIUC validation cases were found in the benchmark catalog.");
}

Console.WriteLine($"Running {cases.Length} UIUC validation cases into '{options.OutputRoot}'.");
var visualizationOptions = new VisualizationRequestOptions(
    VisualizationQualityPreset.DenseReview,
    options.ColumnCount,
    options.RowCount);
var realizedQuality = visualizationOptions.ResolveRealizedQuality();
var bundles = new List<ValidationStudyCaseBundle>(cases.Length);

foreach (var benchmarkCase in cases)
{
    Console.WriteLine($"- {benchmarkCase.CaseId}: solving and comparing against {benchmarkCase.ReferenceSource.SourceId}");
    var result = await solver.RunBenchmarkCaseAsync(benchmarkCase.CaseId);
    var comparisonArtifacts = benchmarkWriter.WriteCaseArtifacts(result, options.OutputRoot);

    Console.WriteLine($"  writing visualization bundles at {realizedQuality.ColumnCount}x{realizedQuality.RowCount}");
    var visualizationArtifacts = await solver.ExportBenchmarkVisualizationAsync(
        benchmarkCase.CaseId,
        options.OutputRoot,
        visualizationOptions);

    bundles.Add(new ValidationStudyCaseBundle(result, comparisonArtifacts, visualizationArtifacts));
}

var artifacts = studyWriter.Write(options.OutputRoot, bundles);
Console.WriteLine();
Console.WriteLine("Validation study complete.");
Console.WriteLine($"Summary JSON: {artifacts.JsonSummaryPath}");
Console.WriteLine($"Summary Markdown: {artifacts.MarkdownReportPath}");
Console.WriteLine($"Summary CSV: {artifacts.CsvPath}");
Console.WriteLine($"Workbook: {artifacts.WorkbookPath}");

internal sealed record ValidationStudyOptions(
    string OutputRoot,
    int ColumnCount,
    int RowCount,
    IReadOnlySet<string> SelectedCaseIds)
{
    public static ValidationStudyOptions Parse(string[] args)
    {
        var outputRoot = Path.Combine(
            Environment.CurrentDirectory,
            "artifacts",
            "validation-study",
            DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        var columnCount = 320;
        var rowCount = 240;
        var selectedCaseIds = new SortedSet<string>(StringComparer.Ordinal);

        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--output" when index + 1 < args.Length:
                    outputRoot = Path.GetFullPath(args[++index]);
                    break;
                case "--columns" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedColumns):
                    columnCount = parsedColumns;
                    break;
                case "--rows" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedRows):
                    rowCount = parsedRows;
                    break;
                case "--case" when index + 1 < args.Length:
                    selectedCaseIds.Add(args[++index]);
                    break;
                default:
                    throw new ArgumentException("Unsupported argument '" + args[index] + "'. Supported arguments are --output, --columns, --rows, and --case.");
            }
        }

        if (columnCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(args), "Column count must be positive.");
        }

        if (rowCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(args), "Row count must be positive.");
        }

        return new ValidationStudyOptions(outputRoot, columnCount, rowCount, selectedCaseIds);
    }
}
