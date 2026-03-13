using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CustomFoilSolver.Benchmarks;

public sealed class BlockingBenchmarkArtifactWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter(),
        },
    };

    private readonly BenchmarkCatalog catalog;
    private readonly BenchmarkArtifactWriter benchmarkArtifactWriter;

    public BlockingBenchmarkArtifactWriter(
        BenchmarkCatalog? catalog = null,
        BenchmarkArtifactWriter? benchmarkArtifactWriter = null)
    {
        this.catalog = catalog ?? new BenchmarkCatalog();
        this.benchmarkArtifactWriter = benchmarkArtifactWriter ?? new BenchmarkArtifactWriter();
    }

    public BlockingBenchmarkFailureEvidence WriteFailureArtifacts(
        BlockingBenchmarkSuiteResult result,
        string outputRoot)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRoot);

        var failedCase = result.FailedCase ?? throw new ArgumentException(
            "Blocking benchmark failure artifacts require a failed case.",
            nameof(result));
        var benchmarkCase = failedCase.RunResult?.BenchmarkCase ?? catalog.GetCase(failedCase.CaseId);
        var eligibility = catalog.GetPromotionEligibility(benchmarkCase.CaseId);
        var benchmarkFingerprint = BenchmarkCatalog.CreateCaseFingerprint(benchmarkCase);
        var convergenceFingerprint = eligibility.Evidence?.FamilyFingerprint
            ?? BenchmarkCatalog.CreateFamilyFingerprint(benchmarkCase);

        var latestFailureDirectory = Path.Combine(outputRoot, "latest-failure");
        var replacedPreviousFailure = Directory.Exists(latestFailureDirectory);
        if (replacedPreviousFailure)
        {
            Directory.Delete(latestFailureDirectory, recursive: true);
        }

        Directory.CreateDirectory(latestFailureDirectory);

        var summaryJsonPath = Path.Combine(latestFailureDirectory, "blocking-benchmark-failure.json");
        var summaryMarkdownPath = Path.Combine(latestFailureDirectory, "blocking-benchmark-failure.md");
        var summaryCsvPath = Path.Combine(latestFailureDirectory, "blocking-benchmark-failure.csv");

        var benchmarkArtifacts = failedCase.RunResult is null
            ? null
            : benchmarkArtifactWriter.WriteCaseArtifacts(failedCase.RunResult, latestFailureDirectory);

        File.WriteAllText(
            summaryJsonPath,
            JsonSerializer.Serialize(
                ToSerializableSummary(
                    result,
                    failedCase,
                    benchmarkCase,
                    benchmarkFingerprint,
                    convergenceFingerprint),
                SerializerOptions));
        File.WriteAllText(
            summaryMarkdownPath,
            BuildMarkdownSummary(
                result,
                failedCase,
                benchmarkCase,
                benchmarkFingerprint,
                convergenceFingerprint,
                benchmarkArtifacts));
        File.WriteAllText(summaryCsvPath, BuildCsvSummary(failedCase, benchmarkCase, benchmarkFingerprint, convergenceFingerprint));

        return new BlockingBenchmarkFailureEvidence(
            benchmarkCase.CaseId,
            failedCase.FailureKind ?? throw new InvalidOperationException("Failed blocking case must declare a failure kind."),
            benchmarkFingerprint,
            convergenceFingerprint,
            latestFailureDirectory,
            summaryJsonPath,
            summaryMarkdownPath,
            summaryCsvPath,
            benchmarkArtifacts,
            replacedPreviousFailure);
    }

    private static object ToSerializableSummary(
        BlockingBenchmarkSuiteResult result,
        BlockingBenchmarkCaseResult failedCase,
        BenchmarkCaseDefinition benchmarkCase,
        string benchmarkFingerprint,
        string convergenceFingerprint)
    {
        return new
        {
            caseId = benchmarkCase.CaseId,
            displayName = benchmarkCase.DisplayName,
            gateMode = benchmarkCase.GateMode,
            failureKind = failedCase.FailureKind,
            suitePassed = result.Passed,
            detail = failedCase.Detail,
            benchmarkFingerprint,
            convergenceFingerprint,
            setupAccepted = failedCase.RunResult?.SetupAccepted,
            expectedVsActual = failedCase.RunResult?.Points
                .Where(point => !point.Passed)
                .Select(point => new
                {
                    alphaDegrees = point.AngleOfAttackDegrees,
                    expectedRuntimeStatus = point.ExpectedRuntimeStatus,
                    actualStatus = point.ActualStatus,
                    pointStatus = point.Status,
                    statusDetail = point.StatusDetail,
                    referenceLift = point.Reference.Lift,
                    runtimeLift = point.Lift.RuntimeValue,
                    liftAbsError = point.Lift.AbsoluteError,
                    liftAllowedAbsError = point.Lift.AllowedAbsoluteError,
                    referenceDrag = point.Reference.Drag,
                    runtimeDrag = point.Drag.RuntimeValue,
                    dragAbsError = point.Drag.AbsoluteError,
                    dragAllowedAbsError = point.Drag.AllowedAbsoluteError,
                    referenceCx = point.Reference.Cx,
                    runtimeCx = point.Cx.RuntimeValue,
                    cxAbsError = point.Cx.AbsoluteError,
                    cxAllowedAbsError = point.Cx.AllowedAbsoluteError,
                    referenceCy = point.Reference.Cy,
                    runtimeCy = point.Cy.RuntimeValue,
                    cyAbsError = point.Cy.AbsoluteError,
                    cyAllowedAbsError = point.Cy.AllowedAbsoluteError,
                })
                .ToArray(),
        };
    }

    private static string BuildMarkdownSummary(
        BlockingBenchmarkSuiteResult result,
        BlockingBenchmarkCaseResult failedCase,
        BenchmarkCaseDefinition benchmarkCase,
        string benchmarkFingerprint,
        string convergenceFingerprint,
        BenchmarkArtifacts? benchmarkArtifacts)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"# Blocking Benchmark Failure: {benchmarkCase.DisplayName}");
        builder.AppendLine();
        builder.AppendLine($"- Case ID: `{benchmarkCase.CaseId}`");
        builder.AppendLine($"- Failure Kind: `{failedCase.FailureKind}`");
        builder.AppendLine($"- Gate Mode: `{benchmarkCase.GateMode}`");
        builder.AppendLine($"- Benchmark Fingerprint: `{benchmarkFingerprint}`");
        builder.AppendLine($"- Convergence Fingerprint: `{convergenceFingerprint}`");
        builder.AppendLine($"- Suite Passed: `{result.Passed}`");
        builder.AppendLine();
        builder.AppendLine("## Expected vs Actual");
        builder.AppendLine();

        if (failedCase.RunResult?.Points.Any(point => !point.Passed) == true)
        {
            builder.AppendLine("| Alpha | Point Status | Expected Status | Actual Status | Lift Error | Drag Error | Cx Error | Cy Error |");
            builder.AppendLine("|------:|--------------|-----------------|---------------|-----------:|-----------:|---------:|---------:|");

            foreach (var point in failedCase.RunResult.Points.Where(point => !point.Passed))
            {
                builder.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"| {point.AngleOfAttackDegrees:G} | {point.Status} | {point.ExpectedRuntimeStatus} | {point.ActualStatus} | {FormatMetric(point.Lift.AbsoluteError)} / {FormatMetric(point.Lift.AllowedAbsoluteError)} | {FormatMetric(point.Drag.AbsoluteError)} / {FormatMetric(point.Drag.AllowedAbsoluteError)} | {FormatMetric(point.Cx.AbsoluteError)} / {FormatMetric(point.Cx.AllowedAbsoluteError)} | {FormatMetric(point.Cy.AbsoluteError)} / {FormatMetric(point.Cy.AllowedAbsoluteError)} |"));
            }
        }
        else
        {
            builder.AppendLine(failedCase.Detail);
        }

        builder.AppendLine();
        builder.AppendLine("## Failure Detail");
        builder.AppendLine();
        builder.AppendLine($"- {failedCase.Detail}");

        if (benchmarkArtifacts is not null)
        {
            builder.AppendLine();
            builder.AppendLine("## Artifact Bundle");
            builder.AppendLine();
            builder.AppendLine($"- Benchmark JSON: `{benchmarkArtifacts.JsonSummaryPath}`");
            builder.AppendLine($"- Benchmark Markdown: `{benchmarkArtifacts.MarkdownReportPath}`");
            builder.AppendLine($"- Benchmark CSV: `{benchmarkArtifacts.CsvPath}`");
        }

        return builder.ToString();
    }

    private static string BuildCsvSummary(
        BlockingBenchmarkCaseResult failedCase,
        BenchmarkCaseDefinition benchmarkCase,
        string benchmarkFingerprint,
        string convergenceFingerprint)
    {
        var builder = new StringBuilder();
        builder.AppendLine("caseId,failureKind,gateMode,benchmarkFingerprint,convergenceFingerprint,alphaDegrees,pointStatus,expectedStatus,actualStatus,liftAbsError,liftTolerance,dragAbsError,dragTolerance,cxAbsError,cxTolerance,cyAbsError,cyTolerance,detail");

        if (failedCase.RunResult?.Points.Any(point => !point.Passed) == true)
        {
            foreach (var point in failedCase.RunResult.Points.Where(point => !point.Passed))
            {
                builder.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{benchmarkCase.CaseId},{failedCase.FailureKind},{benchmarkCase.GateMode},{CsvEscape(benchmarkFingerprint)},{CsvEscape(convergenceFingerprint)},{point.AngleOfAttackDegrees:G},{point.Status},{point.ExpectedRuntimeStatus},{point.ActualStatus},{FormatCsvMetric(point.Lift.AbsoluteError)},{point.Lift.AllowedAbsoluteError:G},{FormatCsvMetric(point.Drag.AbsoluteError)},{point.Drag.AllowedAbsoluteError:G},{FormatCsvMetric(point.Cx.AbsoluteError)},{point.Cx.AllowedAbsoluteError:G},{FormatCsvMetric(point.Cy.AbsoluteError)},{point.Cy.AllowedAbsoluteError:G},{CsvEscape(point.StatusDetail)}"));
            }
        }
        else
        {
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{benchmarkCase.CaseId},{failedCase.FailureKind},{benchmarkCase.GateMode},{CsvEscape(benchmarkFingerprint)},{CsvEscape(convergenceFingerprint)},,,,,,,,,,,,,{CsvEscape(failedCase.Detail)}"));
        }

        return builder.ToString();
    }

    private static string FormatMetric(double? value)
    {
        return value?.ToString("G4", CultureInfo.InvariantCulture) ?? "n/a";
    }

    private static string FormatCsvMetric(double? value)
    {
        return value?.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static string CsvEscape(string value)
    {
        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
