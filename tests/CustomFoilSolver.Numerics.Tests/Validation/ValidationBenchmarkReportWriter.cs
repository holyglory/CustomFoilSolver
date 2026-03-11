using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Validation;

internal sealed record ValidationBenchmarkArtifacts(
    string JsonSummaryPath,
    string MarkdownReportPath,
    string CsvPath,
    string PairedPolarPlotPath,
    int PointCount);

internal sealed class ValidationBenchmarkReportWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter(),
        },
    };

    private readonly ValidationBenchmarkPlotWriter plotWriter;

    public ValidationBenchmarkReportWriter(ValidationBenchmarkPlotWriter plotWriter)
    {
        this.plotWriter = plotWriter ?? throw new ArgumentNullException(nameof(plotWriter));
    }

    public ValidationBenchmarkArtifacts WriteCaseArtifacts(ValidationBenchmarkCaseResult result, string outputRoot)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRoot);

        var caseDirectory = Path.Combine(outputRoot, result.BenchmarkCase.CaseId);
        Directory.CreateDirectory(caseDirectory);

        var jsonPath = Path.Combine(caseDirectory, $"{result.BenchmarkCase.CaseId}-summary.json");
        var markdownPath = Path.Combine(caseDirectory, $"{result.BenchmarkCase.CaseId}-report.md");
        var csvPath = Path.Combine(caseDirectory, $"{result.BenchmarkCase.CaseId}-comparison.csv");
        var plotPath = plotWriter.WritePairedPolarPlot(result, caseDirectory);

        File.WriteAllText(jsonPath, JsonSerializer.Serialize(ToSerializableSummary(result), SerializerOptions));
        File.WriteAllText(markdownPath, BuildMarkdown(result, plotPath));
        File.WriteAllText(csvPath, BuildCsv(result));

        return new ValidationBenchmarkArtifacts(
            jsonPath,
            markdownPath,
            csvPath,
            plotPath,
            result.Points.Count);
    }

    private static object ToSerializableSummary(ValidationBenchmarkCaseResult result)
    {
        return new
        {
            caseId = result.BenchmarkCase.CaseId,
            displayName = result.BenchmarkCase.DisplayName,
            referenceSource = new
            {
                kind = result.BenchmarkCase.ReferenceSource.Kind,
                sourceId = result.BenchmarkCase.ReferenceSource.SourceId,
                citation = result.BenchmarkCase.ReferenceSource.Citation,
                sourceUrl = result.BenchmarkCase.ReferenceSource.SourceUrl,
            },
            gateMode = result.BenchmarkCase.GateMode,
            blocksAutomation = result.BenchmarkCase.IsBlockingGate,
            passed = result.Passed,
            points = result.Points.Select(point => new
            {
                alphaDegrees = point.AngleOfAttackDegrees,
                status = point.Status,
                statusDetail = point.StatusDetail,
                runtimeTerminalStatus = point.Outcome.Status,
                runtimeReasonCode = point.Outcome.Evidence.Termination.ReasonCode,
                expectedRuntimeStatus = point.Reference.ExpectedRuntimeStatus,
                sourceReference = new
                {
                    point.Reference.SourceReference.SourceId,
                    point.Reference.SourceReference.Citation,
                    point.Reference.SourceReference.SourceUrl,
                    point.Reference.SourceReference.ExtractedFrom,
                    point.Reference.SourceReference.ExtractionMethod,
                    point.Reference.SourceReference.Notes,
                },
                conditions = new
                {
                    speedMetersPerSecond = point.Conditions.SpeedMetersPerSecond,
                    achievedMachNumber = point.Conditions.AchievedMachNumber,
                    achievedReynoldsNumber = point.Conditions.AchievedReynoldsNumber,
                    publishedMachNumber = point.Conditions.PublishedMachNumber,
                    publishedReynoldsNumber = point.Conditions.PublishedReynoldsNumber,
                    speedPolicy = point.Conditions.SpeedPolicy,
                },
                reference = new
                {
                    point.Reference.Lift,
                    point.Reference.Drag,
                    point.Reference.Cx,
                    point.Reference.Cy,
                },
                runtime = point.ComparisonOutputs is null
                    ? null
                    : new
                    {
                        point.ComparisonOutputs.Lift,
                        point.ComparisonOutputs.Drag,
                        point.ComparisonOutputs.Cx,
                        point.ComparisonOutputs.Cy,
                    },
                metrics = point.Metrics,
                tolerances = point.Tolerances,
                toleranceMargins = point.ToleranceMargins,
            }),
        };
    }

    private static string BuildMarkdown(ValidationBenchmarkCaseResult result, string plotPath)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"# {result.BenchmarkCase.DisplayName}");
        builder.AppendLine();
        builder.AppendLine($"- Case ID: `{result.BenchmarkCase.CaseId}`");
        builder.AppendLine($"- Source: `{result.BenchmarkCase.ReferenceSource.Kind}` / `{result.BenchmarkCase.ReferenceSource.SourceId}`");
        builder.AppendLine($"- Citation: {result.BenchmarkCase.ReferenceSource.Citation}");
        builder.AppendLine($"- URL: {result.BenchmarkCase.ReferenceSource.SourceUrl}");
        builder.AppendLine($"- Gate Mode: `{result.BenchmarkCase.GateMode}`");
        builder.AppendLine($"- Gate Effect: {(result.BenchmarkCase.IsBlockingGate ? "Blocking automation when this case fails." : "Report-only, non-blocking diagnostic output.")}");
        builder.AppendLine($"- Gate Result: `{(result.Passed ? "Passed" : "Failed")}`");
        builder.AppendLine($"- Paired Polar Plot: `{plotPath}`");
        builder.AppendLine();
        builder.AppendLine("| Alpha | Gate Status | Actual Status | Expected Status | Lift Error | Drag Error | Cx Error | Cy Error |");
        builder.AppendLine("|-------|-------------|---------------|-----------------|-----------:|-----------:|---------:|---------:|");

        foreach (var point in result.Points)
        {
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"| {point.AngleOfAttackDegrees:G} | {point.Status} | {point.Outcome.Status} | {point.Reference.ExpectedRuntimeStatus} | {FormatMetric(point.Metrics?.LiftAbsError)} | {FormatMetric(point.Metrics?.DragAbsError)} | {FormatMetric(point.Metrics?.CxAbsError)} | {FormatMetric(point.Metrics?.CyAbsError)} |"));
        }

        builder.AppendLine();
        builder.AppendLine("## Remaining Margin");
        builder.AppendLine();
        builder.AppendLine("| Alpha | Source ID | Expected Status | Actual Status | Lift Margin | Drag Margin | Cx Margin | Cy Margin |");
        builder.AppendLine("|-------|-----------|-----------------|---------------|------------:|------------:|----------:|----------:|");

        foreach (var point in result.Points)
        {
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"| {point.AngleOfAttackDegrees:G} | {point.Reference.SourceReference.SourceId} | {point.Reference.ExpectedRuntimeStatus} | {point.Outcome.Status} | {FormatMetric(point.ToleranceMargins?.Lift.RemainingAbs)} | {FormatMetric(point.ToleranceMargins?.Drag.RemainingAbs)} | {FormatMetric(point.ToleranceMargins?.Cx.RemainingAbs)} | {FormatMetric(point.ToleranceMargins?.Cy.RemainingAbs)} |"));
        }

        return builder.ToString();
    }

    private static string BuildCsv(ValidationBenchmarkCaseResult result)
    {
        var builder = new StringBuilder();
        builder.AppendLine("alphaDegrees,gateMode,gateStatus,runtimeStatus,expectedRuntimeStatus,runtimeReasonCode,sourceId,sourceExtractedFrom,sourceUrl,referenceLift,runtimeLift,liftAbsError,liftTolerance,liftRemainingMargin,referenceDrag,runtimeDrag,dragAbsError,dragTolerance,dragRemainingMargin,referenceCx,runtimeCx,cxAbsError,cxTolerance,cxRemainingMargin,referenceCy,runtimeCy,cyAbsError,cyTolerance,cyRemainingMargin");

        foreach (var point in result.Points)
        {
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{point.AngleOfAttackDegrees:G},{result.BenchmarkCase.GateMode},{point.Status},{point.Outcome.Status},{point.Reference.ExpectedRuntimeStatus},{point.Outcome.Evidence.Termination.ReasonCode},{point.Reference.SourceReference.SourceId},{CsvEscape(point.Reference.SourceReference.ExtractedFrom)},{CsvEscape(point.Reference.SourceReference.SourceUrl)},{point.Reference.Lift:G},{point.ComparisonOutputs?.Lift.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty},{point.Metrics?.LiftAbsError.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty},{point.Tolerances.LiftAbs.ToString("G", CultureInfo.InvariantCulture)},{point.ToleranceMargins?.Lift.RemainingAbs.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty},{point.Reference.Drag:G},{point.ComparisonOutputs?.Drag.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty},{point.Metrics?.DragAbsError.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty},{point.Tolerances.DragAbs.ToString("G", CultureInfo.InvariantCulture)},{point.ToleranceMargins?.Drag.RemainingAbs.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty},{point.Reference.Cx:G},{point.ComparisonOutputs?.Cx.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty},{point.Metrics?.CxAbsError.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty},{point.Tolerances.CxAbs.ToString("G", CultureInfo.InvariantCulture)},{point.ToleranceMargins?.Cx.RemainingAbs.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty},{point.Reference.Cy:G},{point.ComparisonOutputs?.Cy.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty},{point.Metrics?.CyAbsError.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty},{point.Tolerances.CyAbs.ToString("G", CultureInfo.InvariantCulture)},{point.ToleranceMargins?.Cy.RemainingAbs.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty}"));
        }

        return builder.ToString();
    }

    private static string FormatMetric(double? value)
    {
        return value?.ToString("G4", CultureInfo.InvariantCulture) ?? "n/a";
    }

    private static string CsvEscape(string value)
    {
        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
