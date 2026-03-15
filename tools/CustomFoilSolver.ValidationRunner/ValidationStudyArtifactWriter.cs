using System.Globalization;
using System.Text;
using System.Text.Json;
using CustomFoilSolver.Benchmarks;

internal sealed record ValidationStudyCaseBundle(
    BenchmarkCaseRunResult Result,
    BenchmarkArtifacts ComparisonArtifacts,
    BenchmarkVisualizationArtifacts VisualizationArtifacts);

internal sealed record ValidationStudyArtifacts(
    string JsonSummaryPath,
    string MarkdownReportPath,
    string CsvPath,
    string WorkbookPath,
    int CaseCount,
    int PointCount);

internal sealed class ValidationStudyArtifactWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
    };

    public ValidationStudyArtifacts Write(
        string outputRoot,
        IReadOnlyList<ValidationStudyCaseBundle> bundles)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRoot);
        ArgumentNullException.ThrowIfNull(bundles);

        Directory.CreateDirectory(outputRoot);

        var jsonSummaryPath = Path.Combine(outputRoot, "uiuc-validation-study-summary.json");
        var markdownReportPath = Path.Combine(outputRoot, "uiuc-validation-study-report.md");
        var csvPath = Path.Combine(outputRoot, "uiuc-validation-study-points.csv");
        var workbookPath = Path.Combine(outputRoot, "uiuc-validation-study.xlsx");

        File.WriteAllText(jsonSummaryPath, JsonSerializer.Serialize(ToSerializableSummary(outputRoot, bundles), SerializerOptions));
        File.WriteAllText(markdownReportPath, BuildMarkdown(outputRoot, bundles));
        File.WriteAllText(csvPath, BuildCsv(outputRoot, bundles));
        new OpenXmlWorkbookWriter().Write(workbookPath, BuildWorkbook(outputRoot, bundles));

        return new ValidationStudyArtifacts(
            jsonSummaryPath,
            markdownReportPath,
            csvPath,
            workbookPath,
            bundles.Count,
            bundles.Sum(bundle => bundle.Result.Points.Count));
    }

    private static object ToSerializableSummary(string outputRoot, IReadOnlyList<ValidationStudyCaseBundle> bundles)
    {
        return new
        {
            generatedUtc = DateTime.UtcNow,
            caseCount = bundles.Count,
            pointCount = bundles.Sum(bundle => bundle.Result.Points.Count),
            cases = bundles.Select(bundle => new
            {
                bundle.Result.BenchmarkCase.CaseId,
                bundle.Result.BenchmarkCase.DisplayName,
                bundle.Result.BenchmarkCase.ReferenceSource.SourceId,
                bundle.Result.Conditions.PublishedReynoldsNumber,
                bundle.Result.Conditions.PublishedMachNumber,
                bundle.Result.Passed,
                bundle.Result.FailedPointCount,
                bundle.Result.RuntimeStatusProblemCount,
                bundle.Result.ToleranceExceededPointCount,
                comparison = new
                {
                    summaryJson = Path.GetRelativePath(outputRoot, bundle.ComparisonArtifacts.JsonSummaryPath),
                    reportMarkdown = Path.GetRelativePath(outputRoot, bundle.ComparisonArtifacts.MarkdownReportPath),
                    comparisonCsv = Path.GetRelativePath(outputRoot, bundle.ComparisonArtifacts.CsvPath),
                    pairedPolarPlot = bundle.ComparisonArtifacts.PairedPolarPlotPath is null
                        ? null
                        : Path.GetRelativePath(outputRoot, bundle.ComparisonArtifacts.PairedPolarPlotPath),
                },
                visualization = new
                {
                    summaryJson = Path.GetRelativePath(outputRoot, bundle.VisualizationArtifacts.JsonSummaryPath),
                    reportMarkdown = Path.GetRelativePath(outputRoot, bundle.VisualizationArtifacts.MarkdownReportPath),
                    pointCount = bundle.VisualizationArtifacts.Points.Count,
                },
            }),
        };
    }

    private static string BuildMarkdown(string outputRoot, IReadOnlyList<ValidationStudyCaseBundle> bundles)
    {
        var builder = new StringBuilder();
        builder.AppendLine("# UIUC Validation Study");
        builder.AppendLine();
        builder.AppendLine($"- Cases: `{bundles.Count}`");
        builder.AppendLine($"- Points: `{bundles.Sum(bundle => bundle.Result.Points.Count)}`");
        builder.AppendLine($"- Generated (UTC): `{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}`");
        builder.AppendLine();
        builder.AppendLine("| Case | Source | Re | Points | Failed Points | Runtime Status Problems | Tolerance Exceeded | Polar | Visualization |");
        builder.AppendLine("|------|--------|---:|-------:|--------------:|------------------------:|-------------------:|-------|---------------|");

        foreach (var bundle in bundles)
        {
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"| {bundle.Result.BenchmarkCase.CaseId} | {bundle.Result.BenchmarkCase.ReferenceSource.SourceId} | {bundle.Result.Conditions.PublishedReynoldsNumber:G} | {bundle.Result.Points.Count} | {bundle.Result.FailedPointCount} | {bundle.Result.RuntimeStatusProblemCount} | {bundle.Result.ToleranceExceededPointCount} | {Path.GetFileName(bundle.ComparisonArtifacts.PairedPolarPlotPath)} | {Path.GetFileName(bundle.VisualizationArtifacts.MarkdownReportPath)} |"));
        }

        builder.AppendLine();
        builder.AppendLine("## Case Bundles");
        builder.AppendLine();
        foreach (var bundle in bundles)
        {
            builder.AppendLine($"### {bundle.Result.BenchmarkCase.DisplayName}");
            builder.AppendLine();
            builder.AppendLine($"- Comparison JSON: `{Path.GetRelativePath(outputRoot, bundle.ComparisonArtifacts.JsonSummaryPath)}`");
            builder.AppendLine($"- Comparison Markdown: `{Path.GetRelativePath(outputRoot, bundle.ComparisonArtifacts.MarkdownReportPath)}`");
            builder.AppendLine($"- Comparison CSV: `{Path.GetRelativePath(outputRoot, bundle.ComparisonArtifacts.CsvPath)}`");
            builder.AppendLine($"- Paired Polar: `{Path.GetRelativePath(outputRoot, bundle.ComparisonArtifacts.PairedPolarPlotPath!)}`");
            builder.AppendLine($"- Visualization Summary: `{Path.GetRelativePath(outputRoot, bundle.VisualizationArtifacts.JsonSummaryPath)}`");
            builder.AppendLine($"- Visualization Report: `{Path.GetRelativePath(outputRoot, bundle.VisualizationArtifacts.MarkdownReportPath)}`");
            builder.AppendLine();
        }

        return builder.ToString();
    }

    private static string BuildCsv(string outputRoot, IReadOnlyList<ValidationStudyCaseBundle> bundles)
    {
        var builder = new StringBuilder();
        builder.AppendLine("caseId,displayName,sourceId,alphaDegrees,gateStatus,actualStatus,expectedStatus,referenceLift,runtimeLift,liftAbsError,liftTolerance,referenceDrag,runtimeDrag,dragAbsError,dragTolerance,referenceCx,runtimeCx,cxAbsError,cxTolerance,referenceCy,runtimeCy,cyAbsError,cyTolerance,sourceUrl,comparisonDirectory,visualizationDirectory");

        foreach (var bundle in bundles)
        {
            var visualizationByAngle = bundle.VisualizationArtifacts.Points.ToDictionary(point => point.AngleOfAttackDegrees);
            foreach (var point in bundle.Result.Points)
            {
                visualizationByAngle.TryGetValue(point.AngleOfAttackDegrees, out var visualizationPoint);
                builder.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{CsvEscape(bundle.Result.BenchmarkCase.CaseId)},{CsvEscape(bundle.Result.BenchmarkCase.DisplayName)},{CsvEscape(bundle.Result.BenchmarkCase.ReferenceSource.SourceId)},{point.AngleOfAttackDegrees:G},{point.Status},{point.ActualStatus},{point.ExpectedRuntimeStatus},{point.Reference.Lift:G},{FormatMetric(point.Lift.RuntimeValue)},{FormatMetric(point.Lift.AbsoluteError)},{point.Lift.AllowedAbsoluteError:G},{point.Reference.Drag:G},{FormatMetric(point.Drag.RuntimeValue)},{FormatMetric(point.Drag.AbsoluteError)},{point.Drag.AllowedAbsoluteError:G},{point.Reference.Cx:G},{FormatMetric(point.Cx.RuntimeValue)},{FormatMetric(point.Cx.AbsoluteError)},{point.Cx.AllowedAbsoluteError:G},{point.Reference.Cy:G},{FormatMetric(point.Cy.RuntimeValue)},{FormatMetric(point.Cy.AbsoluteError)},{point.Cy.AllowedAbsoluteError:G},{CsvEscape(point.Reference.SourceReference.SourceUrl)},{CsvEscape(Path.GetRelativePath(outputRoot, Path.GetDirectoryName(bundle.ComparisonArtifacts.JsonSummaryPath)!))},{CsvEscape(visualizationPoint is null ? string.Empty : Path.GetRelativePath(outputRoot, visualizationPoint.Artifacts.OutputDirectory))}"));
            }
        }

        return builder.ToString();
    }

    private static IReadOnlyList<WorkbookSheet> BuildWorkbook(string outputRoot, IReadOnlyList<ValidationStudyCaseBundle> bundles)
    {
        var summaryRows = new List<IReadOnlyList<object?>>
        {
            new object?[] { "Case ID", "Display Name", "Source ID", "Published Re", "Published Mach", "Point Count", "Failed Points", "Runtime Status Problems", "Tolerance Exceeded", "Summary JSON", "Report Markdown", "Comparison CSV", "Paired Polar", "Visualization Summary", "Visualization Report" },
        };

        foreach (var bundle in bundles)
        {
            summaryRows.Add(
            new object?[] {
                bundle.Result.BenchmarkCase.CaseId,
                bundle.Result.BenchmarkCase.DisplayName,
                bundle.Result.BenchmarkCase.ReferenceSource.SourceId,
                bundle.Result.Conditions.PublishedReynoldsNumber,
                bundle.Result.Conditions.PublishedMachNumber,
                bundle.Result.Points.Count,
                bundle.Result.FailedPointCount,
                bundle.Result.RuntimeStatusProblemCount,
                bundle.Result.ToleranceExceededPointCount,
                Path.GetRelativePath(outputRoot, bundle.ComparisonArtifacts.JsonSummaryPath),
                Path.GetRelativePath(outputRoot, bundle.ComparisonArtifacts.MarkdownReportPath),
                Path.GetRelativePath(outputRoot, bundle.ComparisonArtifacts.CsvPath),
                bundle.ComparisonArtifacts.PairedPolarPlotPath is null ? null : Path.GetRelativePath(outputRoot, bundle.ComparisonArtifacts.PairedPolarPlotPath),
                Path.GetRelativePath(outputRoot, bundle.VisualizationArtifacts.JsonSummaryPath),
                Path.GetRelativePath(outputRoot, bundle.VisualizationArtifacts.MarkdownReportPath),
            });
        }

        var pointRows = new List<IReadOnlyList<object?>>
        {
            new object?[] { "Case ID", "Display Name", "Alpha (deg)", "Gate Status", "Actual Status", "Expected Status", "Reference Lift", "Runtime Lift", "Lift Abs Error", "Lift Tol", "Reference Drag", "Runtime Drag", "Drag Abs Error", "Drag Tol", "Reference Cx", "Runtime Cx", "Cx Abs Error", "Cx Tol", "Reference Cy", "Runtime Cy", "Cy Abs Error", "Cy Tol", "Source ID", "Source URL", "Visualization Bundle" },
        };

        foreach (var bundle in bundles)
        {
            var visualizationByAngle = bundle.VisualizationArtifacts.Points.ToDictionary(point => point.AngleOfAttackDegrees);
            foreach (var point in bundle.Result.Points)
            {
                visualizationByAngle.TryGetValue(point.AngleOfAttackDegrees, out var visualizationPoint);
                pointRows.Add(
                new object?[] {
                    bundle.Result.BenchmarkCase.CaseId,
                    bundle.Result.BenchmarkCase.DisplayName,
                    point.AngleOfAttackDegrees,
                    point.Status.ToString(),
                    point.ActualStatus.ToString(),
                    point.ExpectedRuntimeStatus.ToString(),
                    point.Reference.Lift,
                    point.Lift.RuntimeValue,
                    point.Lift.AbsoluteError,
                    point.Lift.AllowedAbsoluteError,
                    point.Reference.Drag,
                    point.Drag.RuntimeValue,
                    point.Drag.AbsoluteError,
                    point.Drag.AllowedAbsoluteError,
                    point.Reference.Cx,
                    point.Cx.RuntimeValue,
                    point.Cx.AbsoluteError,
                    point.Cx.AllowedAbsoluteError,
                    point.Reference.Cy,
                    point.Cy.RuntimeValue,
                    point.Cy.AbsoluteError,
                    point.Cy.AllowedAbsoluteError,
                    point.Reference.SourceReference.SourceId,
                    point.Reference.SourceReference.SourceUrl,
                    visualizationPoint is null ? null : Path.GetRelativePath(outputRoot, visualizationPoint.Artifacts.OutputDirectory),
                });
            }
        }

        return
        [
            new WorkbookSheet("Summary", summaryRows),
            new WorkbookSheet("Points", pointRows),
        ];
    }

    private static string FormatMetric(double? value)
    {
        return value?.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static string CsvEscape(string value)
    {
        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
