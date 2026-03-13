using System.Text.Json;
using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Numerics.Tests.Validation;

public sealed class ValidationBenchmarkConvergenceBenchTests
{
    [Fact]
    public async Task Convergence_artifacts_project_from_the_typed_result_for_a_shipped_benchmark_case()
    {
        var solver = new CustomFoilSolverFacade();
        var writer = new BenchmarkConvergenceArtifactWriter();
        var outputRoot = Path.Combine(
            Path.GetTempPath(),
            "CustomFoilSolver.ValidationBenchmarkConvergence",
            Guid.NewGuid().ToString("N"));

        var result = await solver.RunBenchmarkConvergenceAsync("naca0012-tmr-wt");
        var artifacts = writer.WriteStudyArtifacts(result, outputRoot);

        Assert.True(File.Exists(artifacts.JsonSummaryPath));
        Assert.True(File.Exists(artifacts.MarkdownReportPath));
        Assert.True(File.Exists(artifacts.CsvPath));
        Assert.Equal(4, artifacts.PlotPaths.Count);
        Assert.All(artifacts.PlotPaths, path => Assert.True(File.Exists(path)));

        var jsonRoot = JsonDocument.Parse(File.ReadAllText(artifacts.JsonSummaryPath)).RootElement;
        var markdown = File.ReadAllText(artifacts.MarkdownReportPath);
        var csvLines = File.ReadAllLines(artifacts.CsvPath);

        Assert.Equal(result.Verdict.ToString(), jsonRoot.GetProperty("verdict").GetString());
        Assert.Equal(result.Angles.Count, jsonRoot.GetProperty("angles").GetArrayLength());
        Assert.Equal(result.Metrics.Count, jsonRoot.GetProperty("metrics").GetArrayLength());
        Assert.Equal((result.Angles.Count * result.Metrics.Count) + 1, csvLines.Length);
        Assert.Contains("Per-Metric Summary", markdown, StringComparison.Ordinal);
        Assert.Contains(result.CaseId, markdown, StringComparison.Ordinal);
        Assert.Contains("familyFingerprint", csvLines[0], StringComparison.Ordinal);
        Assert.Contains(result.FamilyFingerprint, csvLines[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Selected_multi_element_lane_reports_ready_convergence_evidence_on_the_shipped_path()
    {
        var solver = new CustomFoilSolverFacade();
        var catalog = new BenchmarkCatalog();

        var result = await solver.RunBenchmarkConvergenceAsync("high-lift-public");
        var eligibility = catalog.GetPromotionEligibility("high-lift-public");

        Assert.Equal("high-lift-public", result.CaseId);
        Assert.Equal(BenchmarkConvergenceVerdict.Ready, result.Verdict);
        Assert.NotNull(eligibility.Evidence);
        Assert.Equal(result.FamilyFingerprint, eligibility.Evidence!.FamilyFingerprint);
        Assert.All(result.Angles, angle =>
        {
            Assert.Equal(BenchmarkConvergenceVerdict.Ready, angle.Verdict);
            Assert.True(angle.RuntimeStatusStable);
            Assert.Equal(BenchmarkObservedStatus.Converged, angle.StableRuntimeStatus);
        });
        Assert.All(result.Levels, level =>
        {
            Assert.True(level.CaseResult.Passed);
            Assert.All(level.Points, point =>
            {
                Assert.Equal(BenchmarkObservedStatus.Converged, point.ActualStatus);
                Assert.Equal(BenchmarkPointReviewStatus.Passed, point.Status);
                Assert.NotNull(point.ComparisonOutputs);
                Assert.Equal(3, point.ComparisonOutputs!.CpByBody.Count);
            });
        });
    }
}
