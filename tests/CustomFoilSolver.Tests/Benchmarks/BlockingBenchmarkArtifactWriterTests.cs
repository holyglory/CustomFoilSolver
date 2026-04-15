using System.Text.Json;
using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Tests;

public sealed class BlockingBenchmarkArtifactWriterTests
{
    [Fact]
    public async Task WriteFailureArtifacts_emits_full_bundle_with_expected_vs_actual_summary_for_drift_failures()
    {
        var catalog = new BenchmarkCatalog();
        var writer = new BlockingBenchmarkArtifactWriter(catalog);
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.BlockingBenchmarkArtifacts", Guid.NewGuid().ToString("N"));
        var result = await CreateDriftFailureAsync();
        var blockingCaseId = Assert.Single(catalog.LoadBlockingSuiteCases()).CaseId;

        var evidence = writer.WriteFailureArtifacts(result, outputRoot);

        Assert.True(File.Exists(evidence.SummaryJsonPath));
        Assert.True(File.Exists(evidence.SummaryMarkdownPath));
        Assert.True(File.Exists(evidence.SummaryCsvPath));
        Assert.NotNull(evidence.BenchmarkArtifacts);
        Assert.True(File.Exists(evidence.BenchmarkArtifacts!.JsonSummaryPath));
        Assert.True(File.Exists(evidence.BenchmarkArtifacts.MarkdownReportPath));
        Assert.True(File.Exists(evidence.BenchmarkArtifacts.CsvPath));

        var jsonRoot = JsonDocument.Parse(File.ReadAllText(evidence.SummaryJsonPath)).RootElement;
        var markdown = File.ReadAllText(evidence.SummaryMarkdownPath);
        var csv = File.ReadAllText(evidence.SummaryCsvPath);

        Assert.Equal(blockingCaseId, jsonRoot.GetProperty("caseId").GetString());
        Assert.Equal("BenchmarkDrift", jsonRoot.GetProperty("failureKind").GetString());
        Assert.True(jsonRoot.TryGetProperty("benchmarkFingerprint", out _));
        Assert.True(jsonRoot.TryGetProperty("convergenceFingerprint", out _));
        Assert.Contains("Expected vs Actual", markdown, StringComparison.Ordinal);
        Assert.Contains("Benchmark Fingerprint", markdown, StringComparison.Ordinal);
        Assert.Contains("Convergence Fingerprint", markdown, StringComparison.Ordinal);
        Assert.Contains("failureKind", csv, StringComparison.Ordinal);
        Assert.Contains("benchmarkFingerprint", csv, StringComparison.Ordinal);
        Assert.Contains("convergenceFingerprint", csv, StringComparison.Ordinal);
    }

    [Fact]
    public void WriteFailureArtifacts_replaces_the_previous_latest_failure_bundle()
    {
        var catalog = new BenchmarkCatalog();
        var writer = new BlockingBenchmarkArtifactWriter(catalog);
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.BlockingBenchmarkArtifacts", Guid.NewGuid().ToString("N"));
        var firstFailure = new BlockingBenchmarkSuiteResult(
            [
                new BlockingBenchmarkCaseResult(
                    "naca0012-tmr-wt",
                    BenchmarkGateMode.Blocking,
                    RunResult: null,
                    BlockingBenchmarkFailureKind.InfrastructureFault,
                    "Synthetic infrastructure fault.")
            ],
            Passed: false,
            BlockingBenchmarkFailureKind.InfrastructureFault);
        var firstEvidence = writer.WriteFailureArtifacts(firstFailure, outputRoot);
        var markerPath = Path.Combine(firstEvidence.OutputDirectory, "stale.txt");
        File.WriteAllText(markerPath, "stale");

        var secondFailure = new BlockingBenchmarkSuiteResult(
            [
                new BlockingBenchmarkCaseResult(
                    "high-lift-public",
                    BenchmarkGateMode.Blocking,
                    RunResult: null,
                    BlockingBenchmarkFailureKind.InfrastructureFault,
                    "Replacement infrastructure fault.")
            ],
            Passed: false,
            BlockingBenchmarkFailureKind.InfrastructureFault);

        var secondEvidence = writer.WriteFailureArtifacts(secondFailure, outputRoot);

        Assert.True(secondEvidence.ReplacedPreviousFailure);
        Assert.False(File.Exists(markerPath));
        Assert.DoesNotContain("naca0012-tmr-wt", Directory.GetDirectories(outputRoot), StringComparer.Ordinal);
        Assert.Equal("high-lift-public", secondEvidence.CaseId);
    }

    private static async Task<BlockingBenchmarkSuiteResult> CreateDriftFailureAsync()
    {
        var catalog = new BenchmarkCatalog();
        var blockingCaseId = Assert.Single(catalog.LoadBlockingSuiteCases()).CaseId;
        var passing = await new CustomFoilSolverFacade().RunBenchmarkCaseAsync(blockingCaseId);
        var originalPoint = passing.Points[0];
        var driftedPoint = new BenchmarkPointReview(
            originalPoint.Reference,
            originalPoint.Conditions,
            BenchmarkPointReviewStatus.ToleranceExceeded,
            "Synthetic blocking drift for artifact writer test.",
            originalPoint.ActualStatus,
            originalPoint.Result,
            originalPoint.Outcome,
            originalPoint.ComparisonOutputs,
            new BenchmarkMetricReview(
                originalPoint.Lift.ReferenceValue,
                originalPoint.Lift.AllowedAbsoluteError,
                originalPoint.Reference.Lift + passing.BenchmarkCase.Tolerances.LiftAbs + 0.01,
                passing.BenchmarkCase.Tolerances.LiftAbs + 0.01,
                -0.01,
                Evaluated: true,
                Exceeded: true),
            originalPoint.Drag,
            originalPoint.Cx,
            originalPoint.Cy);
        var driftedRun = new BenchmarkCaseRunResult(
            passing.BenchmarkCase,
            passing.ReferenceData,
            passing.Conditions,
            [driftedPoint, .. passing.Points.Skip(1)]);

        return new BlockingBenchmarkSuiteResult(
            [
                new BlockingBenchmarkCaseResult(
                    passing.BenchmarkCase.CaseId,
                    passing.GateMode,
                    driftedRun,
                    BlockingBenchmarkFailureKind.BenchmarkDrift,
                    "Synthetic benchmark drift.")
            ],
            Passed: false,
            BlockingBenchmarkFailureKind.BenchmarkDrift);
    }
}
