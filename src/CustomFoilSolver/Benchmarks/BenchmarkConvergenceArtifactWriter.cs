using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CustomFoilSolver.Benchmarks;

public sealed class BenchmarkConvergenceArtifactWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter(),
        },
    };

    public BenchmarkConvergenceArtifacts WriteStudyArtifacts(
        BenchmarkConvergenceStudyResult result,
        string outputRoot)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRoot);

        var caseDirectory = Path.Combine(outputRoot, result.CaseId);
        Directory.CreateDirectory(caseDirectory);

        var jsonPath = Path.Combine(caseDirectory, $"{result.CaseId}-convergence-summary.json");
        var markdownPath = Path.Combine(caseDirectory, $"{result.CaseId}-convergence-report.md");
        var csvPath = Path.Combine(caseDirectory, $"{result.CaseId}-convergence-diagnostics.csv");
        var plotPaths = Enum.GetValues<BenchmarkConvergenceMetricKind>()
            .Select(metric => WriteMetricPlot(result, caseDirectory, metric))
            .ToArray();

        File.WriteAllText(jsonPath, JsonSerializer.Serialize(ToSerializableSummary(result), SerializerOptions));
        File.WriteAllText(markdownPath, BuildMarkdown(result, plotPaths));
        File.WriteAllText(csvPath, BuildCsv(result));

        return new BenchmarkConvergenceArtifacts(
            jsonPath,
            markdownPath,
            csvPath,
            plotPaths,
            result.Levels.Count,
            result.Angles.Count);
    }

    private static object ToSerializableSummary(BenchmarkConvergenceStudyResult result)
    {
        return new
        {
            caseId = result.CaseId,
            displayName = result.BenchmarkCase.DisplayName,
            verdict = result.Verdict,
            reasons = result.Reasons.Select(reason => new
            {
                code = reason.Code,
                impact = reason.Impact,
                detail = reason.Detail,
            }),
            allLevelsSetupAccepted = result.Assessment.AllLevelsSetupAccepted,
            familyFingerprint = result.FamilyFingerprint,
            levels = result.Levels.Select(level => new
            {
                levelId = level.LevelId,
                refinementRank = level.Definition.RefinementRank,
                cellCount = level.CellCount,
                meshFingerprint = level.MeshFingerprint,
                setupAccepted = level.CaseResult.SetupAccepted,
            }),
            angles = result.Angles.Select(angle => new
            {
                alphaDegrees = angle.AngleOfAttackDegrees,
                verdict = angle.Verdict,
                runtimeStatusStable = angle.RuntimeStatusStable,
                stableRuntimeStatus = angle.StableRuntimeStatus,
                reasons = angle.Reasons.Select(reason => new
                {
                    code = reason.Code,
                    impact = reason.Impact,
                    detail = reason.Detail,
                }),
                runtimeStatuses = angle.RuntimeStatuses.Select(status => new
                {
                    levelId = status.LevelId,
                    status = status.Status,
                    reviewStatus = status.ReviewStatus,
                }),
                metrics = angle.Metrics.Select(metric => new
                {
                    metric = metric.Metric,
                    verdict = metric.Verdict,
                    detail = metric.Detail,
                    allowedAbsoluteError = metric.AllowedAbsoluteError,
                    coarseToMediumAbsDelta = metric.CoarseToMediumAbsoluteDelta,
                    mediumToFineAbsDelta = metric.MediumToFineAbsoluteDelta,
                    fineToExtraFineAbsDelta = metric.FineToExtraFineAbsoluteDelta,
                    fineToPreviousDeltaRatio = metric.FineToPreviousDeltaRatio,
                    fineDeltaToToleranceRatio = metric.FineDeltaToToleranceRatio,
                    stepDeltasNonIncreasing = metric.StepDeltasNonIncreasing,
                    fineDeltaWithinReadyThreshold = metric.FineDeltaWithinReadyThreshold,
                    values = metric.Values.Select(value => new
                    {
                        levelId = value.LevelId,
                        value = value.Value,
                        evaluated = value.Evaluated,
                    }),
                }),
            }),
            metrics = result.Metrics.Select(metric => new
            {
                metric = metric.Metric,
                verdict = metric.Verdict,
                readyAngleCount = metric.ReadyAngleCount,
                inconclusiveAngleCount = metric.InconclusiveAngleCount,
                failedAngleCount = metric.FailedAngleCount,
                worstFineDeltaToToleranceRatio = metric.WorstFineDeltaToToleranceRatio,
                problemAngles = metric.ProblemAngles,
            }),
        };
    }

    private static string BuildMarkdown(
        BenchmarkConvergenceStudyResult result,
        IReadOnlyList<string> plotPaths)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"# {result.BenchmarkCase.DisplayName} Convergence Review");
        builder.AppendLine();
        builder.AppendLine($"- Case ID: `{result.CaseId}`");
        builder.AppendLine($"- Verdict: `{result.Verdict}`");
        builder.AppendLine($"- Family Fingerprint: `{result.FamilyFingerprint}`");
        builder.AppendLine($"- Levels: `{result.Levels.Count}`");
        builder.AppendLine($"- Angles: `{result.Angles.Count}`");
        builder.AppendLine($"- Promotion Note: {(result.Verdict == BenchmarkConvergenceVerdict.Ready
            ? "Ready means candidate for promotion only; it does not automatically promote the benchmark to Blocking."
            : "This study is not yet a candidate for promotion.")}");
        builder.AppendLine();
        builder.AppendLine("## Verdict Reasons");
        builder.AppendLine();

        foreach (var reason in result.Reasons)
        {
            builder.AppendLine($"- `{reason.Code}` ({reason.Impact}): {reason.Detail}");
        }

        builder.AppendLine();
        builder.AppendLine("## Per-Angle Diagnostics");
        builder.AppendLine();
        builder.AppendLine("| Alpha | Verdict | Runtime Stable | Stable Status | Reasons |");
        builder.AppendLine("|------:|---------|----------------|---------------|---------|");

        foreach (var angle in result.Angles)
        {
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"| {angle.AngleOfAttackDegrees:G} | {angle.Verdict} | {angle.RuntimeStatusStable} | {angle.StableRuntimeStatus?.ToString() ?? "n/a"} | {EscapeMarkdown(angle.Detail)} |"));
        }

        builder.AppendLine();
        builder.AppendLine("## Per-Metric Summary");
        builder.AppendLine();
        builder.AppendLine("| Metric | Verdict | Ready Angles | Inconclusive Angles | Failed Angles | Worst Fine/Tolerance Ratio |");
        builder.AppendLine("|--------|---------|-------------:|--------------------:|--------------:|---------------------------:|");

        foreach (var metric in result.Metrics)
        {
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"| {metric.Metric} | {metric.Verdict} | {metric.ReadyAngleCount} | {metric.InconclusiveAngleCount} | {metric.FailedAngleCount} | {FormatMetric(metric.WorstFineDeltaToToleranceRatio)} |"));
        }

        builder.AppendLine();
        builder.AppendLine("## Detailed Metric Diagnostics");
        builder.AppendLine();
        builder.AppendLine("| Alpha | Metric | Verdict | d01 | d12 | d23 | d23/d12 | d23/tol | Tightening | Fine Threshold |");
        builder.AppendLine("|------:|--------|---------|----:|----:|----:|--------:|--------:|------------|----------------|");

        foreach (var angle in result.Angles)
        {
            foreach (var metric in angle.Metrics)
            {
                builder.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"| {angle.AngleOfAttackDegrees:G} | {metric.Metric} | {metric.Verdict} | {FormatMetric(metric.CoarseToMediumAbsoluteDelta)} | {FormatMetric(metric.MediumToFineAbsoluteDelta)} | {FormatMetric(metric.FineToExtraFineAbsoluteDelta)} | {FormatMetric(metric.FineToPreviousDeltaRatio)} | {FormatMetric(metric.FineDeltaToToleranceRatio)} | {metric.StepDeltasNonIncreasing} | {metric.FineDeltaWithinReadyThreshold} |"));
            }
        }

        builder.AppendLine();
        builder.AppendLine("## Plot Suite");
        builder.AppendLine();
        foreach (var plotPath in plotPaths)
        {
            builder.AppendLine($"- `{plotPath}`");
        }

        return builder.ToString();
    }

    private static string BuildCsv(BenchmarkConvergenceStudyResult result)
    {
        var builder = new StringBuilder();
        builder.AppendLine("caseId,familyFingerprint,alphaDegrees,angleVerdict,metric,metricVerdict,runtimeStatusStable,stableRuntimeStatus,allowedAbsoluteError,coarseValue,mediumValue,fineValue,extraFineValue,coarseToMediumAbsDelta,mediumToFineAbsDelta,fineToExtraFineAbsDelta,fineToPreviousDeltaRatio,fineDeltaToToleranceRatio,stepDeltasNonIncreasing,fineDeltaWithinReadyThreshold,reasons");

        foreach (var angle in result.Angles)
        {
            foreach (var metric in angle.Metrics)
            {
                var values = metric.Values.ToArray();
                builder.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{result.CaseId},{CsvEscape(result.FamilyFingerprint)},{angle.AngleOfAttackDegrees:G},{angle.Verdict},{metric.Metric},{metric.Verdict},{angle.RuntimeStatusStable},{CsvEscape(angle.StableRuntimeStatus?.ToString() ?? string.Empty)},{metric.AllowedAbsoluteError:G},{FormatCsvMetric(values[0].Value)},{FormatCsvMetric(values[1].Value)},{FormatCsvMetric(values[2].Value)},{FormatCsvMetric(values[3].Value)},{FormatCsvMetric(metric.CoarseToMediumAbsoluteDelta)},{FormatCsvMetric(metric.MediumToFineAbsoluteDelta)},{FormatCsvMetric(metric.FineToExtraFineAbsoluteDelta)},{FormatCsvMetric(metric.FineToPreviousDeltaRatio)},{FormatCsvMetric(metric.FineDeltaToToleranceRatio)},{metric.StepDeltasNonIncreasing},{metric.FineDeltaWithinReadyThreshold},{CsvEscape(metric.Detail)}"));
            }
        }

        return builder.ToString();
    }

    private static string WriteMetricPlot(
        BenchmarkConvergenceStudyResult result,
        string outputDirectory,
        BenchmarkConvergenceMetricKind metric)
    {
        var levels = result.Levels
            .OrderBy(level => level.Definition.RefinementRank)
            .Select(level => level.LevelId)
            .ToArray();
        var diagnostics = result.Angles
            .Select(angle => angle.Metrics.Single(candidate => candidate.Metric == metric))
            .ToArray();
        var allValues = diagnostics
            .SelectMany(diagnostic => diagnostic.Values)
            .Where(value => value.Value is not null)
            .Select(value => value.Value!.Value)
            .DefaultIfEmpty(0.0)
            .ToArray();
        var minValue = allValues.Min();
        var maxValue = allValues.Max();
        var width = 900.0;
        var height = 520.0;
        const double padding = 70.0;

        double ScaleX(int index)
        {
            var span = Math.Max(levels.Length - 1, 1);
            return padding + (index / (double)span * (width - (padding * 2.0)));
        }

        double ScaleY(double value)
        {
            var span = Math.Max(maxValue - minValue, 1.0e-6);
            return height - padding - ((value - minValue) / span * (height - (padding * 2.0)));
        }

        var palette = new[]
        {
            "#1f6f8b",
            "#c84c09",
            "#5a9367",
            "#8f3b76",
            "#6c5b7b",
            "#dd6e42",
        };
        var builder = new StringBuilder();
        builder.AppendLine("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"900\" height=\"520\" viewBox=\"0 0 900 520\">");
        builder.AppendLine("  <rect width=\"900\" height=\"520\" fill=\"#f7f4ea\" />");
        builder.AppendLine("  <rect x=\"50\" y=\"40\" width=\"800\" height=\"420\" fill=\"#fffdf7\" stroke=\"#d4cab2\" stroke-width=\"1.5\" rx=\"12\" />");
        builder.AppendLine($"  <text x=\"70\" y=\"78\" font-family=\"Consolas, monospace\" font-size=\"20\" fill=\"#2f3a2f\">{metric} Convergence Trend</text>");
        builder.AppendLine($"  <text x=\"70\" y=\"102\" font-family=\"Consolas, monospace\" font-size=\"12\" fill=\"#5c665c\">Verdict: {result.Verdict} | Case: {Escape(result.BenchmarkCase.DisplayName)}</text>");
        builder.AppendLine($"  <line x1=\"{padding.ToString("G", CultureInfo.InvariantCulture)}\" y1=\"{(height - padding).ToString("G", CultureInfo.InvariantCulture)}\" x2=\"{(width - padding).ToString("G", CultureInfo.InvariantCulture)}\" y2=\"{(height - padding).ToString("G", CultureInfo.InvariantCulture)}\" stroke=\"#6d7a6d\" stroke-width=\"1.5\" />");
        builder.AppendLine($"  <line x1=\"{padding.ToString("G", CultureInfo.InvariantCulture)}\" y1=\"{padding.ToString("G", CultureInfo.InvariantCulture)}\" x2=\"{padding.ToString("G", CultureInfo.InvariantCulture)}\" y2=\"{(height - padding).ToString("G", CultureInfo.InvariantCulture)}\" stroke=\"#6d7a6d\" stroke-width=\"1.5\" />");

        for (var index = 0; index < levels.Length; index++)
        {
            var x = ScaleX(index);
            builder.AppendLine($"  <line x1=\"{x.ToString("G", CultureInfo.InvariantCulture)}\" y1=\"{padding.ToString("G", CultureInfo.InvariantCulture)}\" x2=\"{x.ToString("G", CultureInfo.InvariantCulture)}\" y2=\"{(height - padding).ToString("G", CultureInfo.InvariantCulture)}\" stroke=\"#ebe4d5\" stroke-width=\"1\" />");
            builder.AppendLine($"  <text x=\"{x.ToString("G", CultureInfo.InvariantCulture)}\" y=\"472\" text-anchor=\"middle\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#3d483d\">{Escape(levels[index])}</text>");
        }

        for (var index = 0; index < diagnostics.Length; index++)
        {
            var diagnostic = diagnostics[index];
            var color = palette[index % palette.Length];
            var points = diagnostic.Values
                .Select((value, levelIndex) => value.Value is null
                    ? null
                    : string.Create(
                        CultureInfo.InvariantCulture,
                        $"{ScaleX(levelIndex):G},{ScaleY(value.Value.Value):G}"))
                .Where(point => point is not null)
                .Cast<string>()
                .ToArray();

            if (points.Length > 0)
            {
                builder.AppendLine($"  <polyline fill=\"none\" stroke=\"{color}\" stroke-width=\"3\" points=\"{string.Join(" ", points)}\" />");
            }

            foreach (var value in diagnostic.Values.Select((value, levelIndex) => (value, levelIndex)))
            {
                if (value.value.Value is null)
                {
                    continue;
                }

                builder.AppendLine($"  <circle cx=\"{ScaleX(value.levelIndex).ToString("G", CultureInfo.InvariantCulture)}\" cy=\"{ScaleY(value.value.Value.Value).ToString("G", CultureInfo.InvariantCulture)}\" r=\"4.5\" fill=\"{color}\" />");
            }

            builder.AppendLine($"  <text x=\"620\" y=\"{88 + (index * 18)}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"{color}\">a={diagnostic.AngleOfAttackDegrees.ToString("G", CultureInfo.InvariantCulture)} : {diagnostic.Verdict}</text>");
        }

        builder.AppendLine("</svg>");

        var path = Path.Combine(outputDirectory, $"{result.CaseId}-{metric.ToString().ToLowerInvariant()}-convergence.svg");
        File.WriteAllText(path, builder.ToString());
        return path;
    }

    private static string FormatMetric(double? value)
    {
        return value?.ToString("G4", CultureInfo.InvariantCulture) ?? "n/a";
    }

    private static string FormatCsvMetric(double? value)
    {
        return value?.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static string EscapeMarkdown(string value)
    {
        return value.Replace("|", "\\|", StringComparison.Ordinal);
    }

    private static string CsvEscape(string value)
    {
        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private static string Escape(string value)
    {
        return value
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);
    }
}
