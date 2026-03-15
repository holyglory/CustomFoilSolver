using System.Text.Json;
using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Tests;

public sealed class BenchmarkReviewContractTests
{
    [Fact]
    public async Task RunBenchmarkCaseAsync_keeps_gate_rationale_and_metric_margin_semantics_visible()
    {
        var solver = new CustomFoilSolverFacade();

        var result = await solver.RunBenchmarkCaseAsync("naca0012-tmr-wt");

        Assert.True(result.SetupAccepted);
        Assert.Equal(BenchmarkGateMode.Blocking, result.GateMode);
        Assert.Equal(BenchmarkGateReasonCode.BlockingCriteriaSatisfied, result.GatePolicy.ReasonCode);
        Assert.Contains("blocking", result.GatePolicy.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, result.ToleranceExceededPointCount);
        Assert.Equal(0, result.RuntimeStatusProblemCount);
        Assert.Equal(0, result.FailedPointCount);

        var point = result.Points[0];
        Assert.NotNull(point.Lift.AbsoluteError);
        Assert.NotNull(point.Lift.RemainingMargin);
        Assert.NotNull(point.Drag.AbsoluteError);
        Assert.NotNull(point.Drag.RemainingMargin);
        Assert.Equal(point.Lift.AllowedAbsoluteError - point.Lift.AbsoluteError.Value, point.Lift.RemainingMargin.Value, 12);
        Assert.Equal(point.Drag.AllowedAbsoluteError - point.Drag.AbsoluteError.Value, point.Drag.RemainingMargin.Value, 12);
        Assert.False(point.Lift.Exceeded);
        Assert.False(point.Drag.Exceeded);
        Assert.False(point.Cx.Exceeded);
        Assert.False(point.Cy.Exceeded);
        Assert.True(point.Lift.RemainingMargin > 0.0);
        Assert.True(point.Drag.RemainingMargin > 0.0);
    }

    [Fact]
    public async Task BenchmarkArtifactWriter_projects_gate_rationale_and_metric_reviews_into_synchronized_files()
    {
        var solver = new CustomFoilSolverFacade();
        var writer = new BenchmarkArtifactWriter();
        var outputRoot = Path.Combine(
            Path.GetTempPath(),
            "CustomFoilSolver.BenchmarkReviewContracts",
            Guid.NewGuid().ToString("N"));
        var result = await solver.RunBenchmarkCaseAsync("high-lift-public");

        var artifacts = writer.WriteCaseArtifacts(result, outputRoot);

        Assert.True(File.Exists(artifacts.JsonSummaryPath));
        Assert.True(File.Exists(artifacts.MarkdownReportPath));
        Assert.True(File.Exists(artifacts.CsvPath));
        Assert.NotNull(artifacts.PairedPolarPlotPath);
        Assert.True(File.Exists(artifacts.PairedPolarPlotPath!));
        Assert.Equal(result.Points.Count, artifacts.PointCount);

        var jsonRoot = JsonDocument.Parse(File.ReadAllText(artifacts.JsonSummaryPath)).RootElement;
        var markdown = File.ReadAllText(artifacts.MarkdownReportPath);
        var csv = File.ReadAllText(artifacts.CsvPath);

        Assert.Equal(result.GateMode.ToString(), jsonRoot.GetProperty("gateMode").GetString());
        Assert.Equal(result.GatePolicy.ReasonCode.ToString(), jsonRoot.GetProperty("gateReasonCode").GetString());
        Assert.Equal(BenchmarkGateReasonCode.BlockingCriteriaSatisfied, result.GatePolicy.ReasonCode);
        Assert.True(result.Passed);
        Assert.Equal(0, result.ToleranceExceededPointCount);
        Assert.Equal(0, result.RuntimeStatusProblemCount);
        Assert.Equal(result.Points.Count, jsonRoot.GetProperty("points").GetArrayLength());
        Assert.True(jsonRoot.GetProperty("points")[0].GetProperty("metrics").TryGetProperty("lift", out _));
        Assert.Contains("Gate Reason", markdown, StringComparison.Ordinal);
        Assert.Contains("Remaining Margin", markdown, StringComparison.Ordinal);
        Assert.Contains("blocking", markdown, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("gateReasonCode", csv, StringComparison.Ordinal);
        Assert.Contains("liftRemainingMargin", csv, StringComparison.Ordinal);
        Assert.Contains("Paired Polar", File.ReadAllText(artifacts.PairedPolarPlotPath!), StringComparison.Ordinal);
    }
}
