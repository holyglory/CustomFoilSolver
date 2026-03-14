using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Tests;

public sealed class BenchmarkVisualizationArtifactTests
{
    [Fact]
    public async Task ExportBenchmarkVisualizationAsync_emits_visualization_bundles_for_the_promoted_pair()
    {
        var solver = new CustomFoilSolverFacade();
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.BenchmarkVisualizationArtifacts", Guid.NewGuid().ToString("N"));

        var single = await solver.ExportBenchmarkVisualizationAsync("naca0012-tmr-wt", outputRoot);
        var multi = await solver.ExportBenchmarkVisualizationAsync("high-lift-public", outputRoot);

        Assert.Equal("naca0012-tmr-wt", single.CaseId);
        Assert.Equal(3, single.Points.Count);
        Assert.All(single.Points, AssertPointArtifacts);
        Assert.True(File.Exists(single.JsonSummaryPath));
        Assert.True(File.Exists(single.MarkdownReportPath));

        Assert.Equal("high-lift-public", multi.CaseId);
        Assert.Equal(3, multi.Points.Count);
        Assert.All(multi.Points, AssertPointArtifacts);
        Assert.True(File.Exists(multi.JsonSummaryPath));
        Assert.True(File.Exists(multi.MarkdownReportPath));

        var singleJson = File.ReadAllText(single.JsonSummaryPath);
        var multiMarkdown = File.ReadAllText(multi.MarkdownReportPath);

        Assert.Contains("\"CaseId\": \"naca0012-tmr-wt\"", singleJson, StringComparison.Ordinal);
        Assert.Contains("Point Bundles", multiMarkdown, StringComparison.Ordinal);
        Assert.Contains("pressure-contour", multiMarkdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Facade_interface_exposes_async_benchmark_visualization_entrypoint_with_progress_and_cancellation()
    {
        var method = typeof(ICustomFoilSolver).GetMethod(nameof(ICustomFoilSolver.ExportBenchmarkVisualizationAsync));

        Assert.NotNull(method);
        Assert.Equal(typeof(string), method!.GetParameters()[0].ParameterType);
        Assert.Equal(typeof(string), method.GetParameters()[1].ParameterType);
        Assert.Equal(typeof(IProgress<SolverProgress>), method.GetParameters()[2].ParameterType);
        Assert.Equal(typeof(CancellationToken), method.GetParameters()[3].ParameterType);
        Assert.Equal(typeof(Task<BenchmarkVisualizationArtifacts>), method.ReturnType);
    }

    private static void AssertPointArtifacts(BenchmarkVisualizationPointArtifacts point)
    {
        Assert.Equal(BenchmarkPointReviewStatus.Passed, point.Status);
        Assert.Equal(BenchmarkObservedStatus.Converged, point.ActualStatus);
        Assert.True(File.Exists(point.Artifacts.GridCsvPath));
        Assert.True(File.Exists(point.Artifacts.SurfaceCsvPath));
        Assert.True(File.Exists(point.Artifacts.PressureContourPath));
        Assert.True(File.Exists(point.Artifacts.SpeedContourPath));
        Assert.True(File.Exists(point.Artifacts.CpPlotPath));
        Assert.True(File.Exists(point.Artifacts.WallShearPlotPath));
    }
}
