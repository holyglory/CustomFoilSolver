using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CustomFoilSolver.Benchmarks;

public sealed class BenchmarkArtifactWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter(),
        },
    };

    private readonly BenchmarkPolarPlotWriter polarPlotWriter;

    public BenchmarkArtifactWriter(BenchmarkPolarPlotWriter? polarPlotWriter = null)
    {
        this.polarPlotWriter = polarPlotWriter ?? new BenchmarkPolarPlotWriter();
    }

    public BenchmarkArtifacts WriteCaseArtifacts(
        BenchmarkCaseRunResult result,
        string outputRoot,
        string? pairedPolarPlotPath = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRoot);

        var caseDirectory = Path.Combine(outputRoot, result.BenchmarkCase.CaseId);
        Directory.CreateDirectory(caseDirectory);
        pairedPolarPlotPath ??= polarPlotWriter.WritePairedPolarPlot(result, caseDirectory);

        var jsonPath = Path.Combine(caseDirectory, $"{result.BenchmarkCase.CaseId}-summary.json");
        var markdownPath = Path.Combine(caseDirectory, $"{result.BenchmarkCase.CaseId}-report.md");
        var csvPath = Path.Combine(caseDirectory, $"{result.BenchmarkCase.CaseId}-comparison.csv");

        File.WriteAllText(jsonPath, JsonSerializer.Serialize(ToSerializableSummary(result), SerializerOptions));
        File.WriteAllText(markdownPath, BuildMarkdown(result, pairedPolarPlotPath));
        File.WriteAllText(csvPath, BuildCsv(result));

        return new BenchmarkArtifacts(
            jsonPath,
            markdownPath,
            csvPath,
            pairedPolarPlotPath,
            result.Points.Count);
    }

    private static object ToSerializableSummary(BenchmarkCaseRunResult result)
    {
        return new
        {
            caseId = result.BenchmarkCase.CaseId,
            displayName = result.BenchmarkCase.DisplayName,
            gateMode = result.GateMode,
            gateReasonCode = result.GatePolicy.ReasonCode,
            gateReason = result.GatePolicy.Reason,
            blocksAutomation = result.BlocksAutomation,
            passed = result.Passed,
            referenceSource = new
            {
                kind = result.BenchmarkCase.ReferenceSource.Kind,
                sourceId = result.BenchmarkCase.ReferenceSource.SourceId,
                citation = result.BenchmarkCase.ReferenceSource.Citation,
                sourceUrl = result.BenchmarkCase.ReferenceSource.SourceUrl,
            },
            conditions = new
            {
                speedMetersPerSecond = result.Conditions.SpeedMetersPerSecond,
                achievedMachNumber = result.Conditions.AchievedMachNumber,
                achievedReynoldsNumber = result.Conditions.AchievedReynoldsNumber,
                referenceChordMeters = result.Conditions.ReferenceChordMeters,
                publishedMachNumber = result.Conditions.PublishedMachNumber,
                publishedReynoldsNumber = result.Conditions.PublishedReynoldsNumber,
                densityKilogramsPerCubicMeter = result.Conditions.DensityKilogramsPerCubicMeter,
                dynamicViscosityPascalSeconds = result.Conditions.DynamicViscosityPascalSeconds,
                speedOfSoundMetersPerSecond = result.Conditions.SpeedOfSoundMetersPerSecond,
                staticPressurePascal = result.Conditions.StaticPressurePascal,
                staticTemperatureKelvin = result.Conditions.StaticTemperatureKelvin,
                mediumPropertyProvenance = result.Conditions.MediumPropertyProvenance,
                speedPolicy = result.Conditions.SpeedPolicy,
            },
            setupAccepted = result.SetupAccepted,
            setupFailure = result.SetupFailure?.GetType().Name,
            points = result.Points.Select(point => new
            {
                alphaDegrees = point.AngleOfAttackDegrees,
                status = point.Status,
                statusDetail = point.StatusDetail,
                actualStatus = point.ActualStatus,
                expectedRuntimeStatus = point.ExpectedRuntimeStatus,
                runtimeReasonCode = point.Outcome?.Evidence.Termination.ReasonCode,
                sourceReference = new
                {
                    point.Reference.SourceReference.SourceId,
                    point.Reference.SourceReference.Citation,
                    point.Reference.SourceReference.SourceUrl,
                    point.Reference.SourceReference.ExtractedFrom,
                    point.Reference.SourceReference.ExtractionMethod,
                    point.Reference.SourceReference.Notes,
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
                        point.ComparisonOutputs.ReferenceArea,
                    },
                comparisonCoefficients = new
                {
                    lift = point.Lift.RuntimeValue,
                    drag = point.Drag.RuntimeValue,
                    cx = point.Cx.RuntimeValue,
                    cy = point.Cy.RuntimeValue,
                },
                metrics = new
                {
                    lift = ToSerializableMetric(point.Lift),
                    drag = ToSerializableMetric(point.Drag),
                    cx = ToSerializableMetric(point.Cx),
                    cy = ToSerializableMetric(point.Cy),
                },
            }),
        };
    }

    private static object ToSerializableMetric(BenchmarkMetricReview metric)
    {
        return new
        {
            metric.ReferenceValue,
            metric.RuntimeValue,
            metric.AllowedAbsoluteError,
            metric.AbsoluteError,
            metric.RemainingMargin,
            metric.Evaluated,
            metric.Exceeded,
            metric.Passed,
        };
    }

    private static string BuildMarkdown(BenchmarkCaseRunResult result, string? pairedPolarPlotPath)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"# {result.BenchmarkCase.DisplayName}");
        builder.AppendLine();
        builder.AppendLine($"- Case ID: `{result.BenchmarkCase.CaseId}`");
        builder.AppendLine($"- Source: `{result.BenchmarkCase.ReferenceSource.Kind}` / `{result.BenchmarkCase.ReferenceSource.SourceId}`");
        builder.AppendLine($"- Citation: {result.BenchmarkCase.ReferenceSource.Citation}");
        builder.AppendLine($"- URL: {result.BenchmarkCase.ReferenceSource.SourceUrl}");
        builder.AppendLine($"- Gate Mode: `{result.GateMode}`");
        builder.AppendLine($"- Gate Reason: `{result.GatePolicy.ReasonCode}` - {result.GatePolicy.Reason}");
        builder.AppendLine($"- Gate Effect: {(result.BlocksAutomation ? "Blocking automation when this case fails." : "Report-only, non-blocking diagnostic output.")}");
        builder.AppendLine($"- Gate Result: `{(result.Passed ? "Passed" : "Failed")}`");
        builder.AppendLine($"- Setup Accepted: `{result.SetupAccepted}`");
        builder.AppendLine($"- Speed Policy: `{result.Conditions.SpeedPolicy}`");
        builder.AppendLine($"- Speed / Mach / Reynolds: `{result.Conditions.SpeedMetersPerSecond:G6}` m/s / `{result.Conditions.AchievedMachNumber:G6}` / `{result.Conditions.AchievedReynoldsNumber:G6}`");
        builder.AppendLine($"- Density / Viscosity / a: `{result.Conditions.DensityKilogramsPerCubicMeter:G6}` / `{result.Conditions.DynamicViscosityPascalSeconds:G6}` / `{result.Conditions.SpeedOfSoundMetersPerSecond:G6}`");
        if (result.Conditions.StaticPressurePascal is not null || result.Conditions.StaticTemperatureKelvin is not null)
        {
            builder.AppendLine($"- Static Pressure / Temperature: `{FormatMetric(result.Conditions.StaticPressurePascal)}` / `{FormatMetric(result.Conditions.StaticTemperatureKelvin)}`");
        }
        builder.AppendLine($"- Medium Provenance: {result.Conditions.MediumPropertyProvenance}");
        if (!string.IsNullOrWhiteSpace(pairedPolarPlotPath))
        {
            builder.AppendLine($"- Paired Polar Plot: `{pairedPolarPlotPath}`");
        }

        builder.AppendLine();
        if (!result.SetupAccepted)
        {
            builder.AppendLine("## Setup Failure");
            builder.AppendLine();
            builder.AppendLine($"- Result Type: `{result.SetupFailure!.GetType().Name}`");
            builder.AppendLine();
        }

        builder.AppendLine("| Alpha | Gate Status | Actual Status | Expected Status | Lift Error | Drag Error | Cx Error | Cy Error |");
        builder.AppendLine("|-------|-------------|---------------|-----------------|-----------:|-----------:|---------:|---------:|");

        foreach (var point in result.Points)
        {
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"| {point.AngleOfAttackDegrees:G} | {point.Status} | {point.ActualStatus} | {point.ExpectedRuntimeStatus} | {FormatMetric(point.Lift.AbsoluteError)} | {FormatMetric(point.Drag.AbsoluteError)} | {FormatMetric(point.Cx.AbsoluteError)} | {FormatMetric(point.Cy.AbsoluteError)} |"));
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
                $"| {point.AngleOfAttackDegrees:G} | {point.Reference.SourceReference.SourceId} | {point.ExpectedRuntimeStatus} | {point.ActualStatus} | {FormatMetric(point.Lift.RemainingMargin)} | {FormatMetric(point.Drag.RemainingMargin)} | {FormatMetric(point.Cx.RemainingMargin)} | {FormatMetric(point.Cy.RemainingMargin)} |"));
        }

        return builder.ToString();
    }

    private static string BuildCsv(BenchmarkCaseRunResult result)
    {
        var builder = new StringBuilder();
        builder.AppendLine("alphaDegrees,gateMode,gateReasonCode,gateStatus,actualStatus,expectedRuntimeStatus,runtimeReasonCode,sourceId,sourceExtractedFrom,sourceUrl,referenceLift,runtimeLift,liftAbsError,liftTolerance,liftRemainingMargin,referenceDrag,runtimeDrag,dragAbsError,dragTolerance,dragRemainingMargin,referenceCx,runtimeCx,cxAbsError,cxTolerance,cxRemainingMargin,referenceCy,runtimeCy,cyAbsError,cyTolerance,cyRemainingMargin");

        foreach (var point in result.Points)
        {
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{point.AngleOfAttackDegrees:G},{result.GateMode},{result.GatePolicy.ReasonCode},{point.Status},{point.ActualStatus},{point.ExpectedRuntimeStatus},{CsvEscape(point.Outcome?.Evidence.Termination.ReasonCode ?? string.Empty)},{CsvEscape(point.Reference.SourceReference.SourceId)},{CsvEscape(point.Reference.SourceReference.ExtractedFrom)},{CsvEscape(point.Reference.SourceReference.SourceUrl)},{point.Reference.Lift:G},{FormatCsvMetric(point.Lift.RuntimeValue)},{FormatCsvMetric(point.Lift.AbsoluteError)},{point.Lift.AllowedAbsoluteError:G},{FormatCsvMetric(point.Lift.RemainingMargin)},{point.Reference.Drag:G},{FormatCsvMetric(point.Drag.RuntimeValue)},{FormatCsvMetric(point.Drag.AbsoluteError)},{point.Drag.AllowedAbsoluteError:G},{FormatCsvMetric(point.Drag.RemainingMargin)},{point.Reference.Cx:G},{FormatCsvMetric(point.Cx.RuntimeValue)},{FormatCsvMetric(point.Cx.AbsoluteError)},{point.Cx.AllowedAbsoluteError:G},{FormatCsvMetric(point.Cx.RemainingMargin)},{point.Reference.Cy:G},{FormatCsvMetric(point.Cy.RuntimeValue)},{FormatCsvMetric(point.Cy.AbsoluteError)},{point.Cy.AllowedAbsoluteError:G},{FormatCsvMetric(point.Cy.RemainingMargin)}"));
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
