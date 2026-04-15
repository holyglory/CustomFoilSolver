using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Tests;

public sealed class BlockingBenchmarkSuiteRunnerTests
{
    [Fact]
    public async Task RunBlockingBenchmarkSuiteAsync_runs_only_the_promoted_pair_and_returns_passed_suite()
    {
        var solver = new CustomFoilSolverFacade();

        var result = await solver.RunBlockingBenchmarkSuiteAsync();

        Assert.True(result.Passed);
        Assert.Null(result.FailureKind);
        Assert.Equal(["high-lift-public"], result.Cases.Select(candidate => candidate.CaseId).ToArray());
        Assert.All(result.Cases, candidate =>
        {
            Assert.True(candidate.Executed);
            Assert.True(candidate.Passed);
            Assert.Equal(BenchmarkGateMode.Blocking, candidate.GateMode);
            Assert.NotNull(candidate.RunResult);
            Assert.True(candidate.RunResult!.Passed);
        });
    }

    [Fact]
    public async Task Runner_stops_after_first_benchmark_drift_failure_without_confirmation_rerun()
    {
        var catalog = new BenchmarkCatalog();
        var blockingCaseId = Assert.Single(catalog.LoadBlockingSuiteCases()).CaseId;
        var passing = await new CustomFoilSolverFacade().RunBenchmarkCaseAsync(blockingCaseId);
        var originalPoint = passing.Points[0];
        var driftedLift = new BenchmarkMetricReview(
            originalPoint.Lift.ReferenceValue,
            originalPoint.Lift.AllowedAbsoluteError,
            originalPoint.Reference.Lift + passing.BenchmarkCase.Tolerances.LiftAbs + 0.01,
            passing.BenchmarkCase.Tolerances.LiftAbs + 0.01,
            -0.01,
            Evaluated: true,
            Exceeded: true);
        var driftedPoint = new BenchmarkPointReview(
            originalPoint.Reference,
            originalPoint.Conditions,
            BenchmarkPointReviewStatus.ToleranceExceeded,
            "Synthetic drift for blocking suite test.",
            originalPoint.ActualStatus,
            originalPoint.Result,
            originalPoint.Outcome,
            originalPoint.ComparisonOutputs,
            driftedLift,
            originalPoint.Drag,
            originalPoint.Cx,
            originalPoint.Cy);
        var drifted = new BenchmarkCaseRunResult(
            passing.BenchmarkCase,
            passing.ReferenceData,
            passing.Conditions,
            [driftedPoint, .. passing.Points.Skip(1)]);
        var runner = new FakeBlockingBenchmarkSuiteRunner(
            catalog,
            caseId => Task.FromResult(caseId == blockingCaseId
                ? drifted
                : throw new InvalidOperationException("Runner should stop after first failure.")));

        var result = await runner.RunAsync();

        Assert.False(result.Passed);
        Assert.Equal(BlockingBenchmarkFailureKind.BenchmarkDrift, result.FailureKind);
        Assert.Single(result.Cases);
        Assert.Equal(blockingCaseId, result.FailedCase!.CaseId);
        Assert.Equal(BlockingBenchmarkFailureKind.BenchmarkDrift, result.FailedCase.FailureKind);
    }

    [Fact]
    public async Task Runner_labels_infrastructure_faults_separately_from_benchmark_drift()
    {
        var catalog = new BenchmarkCatalog();
        var blockingCaseId = Assert.Single(catalog.LoadBlockingSuiteCases()).CaseId;
        var runner = new FakeBlockingBenchmarkSuiteRunner(
            catalog,
            caseId => throw new InvalidOperationException($"Synthetic infrastructure fault for {caseId}."));

        var result = await runner.RunAsync();

        Assert.False(result.Passed);
        Assert.Equal(BlockingBenchmarkFailureKind.InfrastructureFault, result.FailureKind);
        Assert.Single(result.Cases);
        Assert.Equal(blockingCaseId, result.FailedCase!.CaseId);
        Assert.Equal(BlockingBenchmarkFailureKind.InfrastructureFault, result.FailedCase.FailureKind);
        Assert.False(result.FailedCase.Executed);
        Assert.Contains("Infrastructure fault", result.FailedCase.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Facade_interface_exposes_async_blocking_benchmark_suite_entrypoint()
    {
        var method = typeof(ICustomFoilSolver).GetMethod(nameof(ICustomFoilSolver.RunBlockingBenchmarkSuiteAsync));

        Assert.NotNull(method);
        Assert.Equal(typeof(IProgress<SolverProgress>), method!.GetParameters()[0].ParameterType);
        Assert.Equal(typeof(CancellationToken), method.GetParameters()[1].ParameterType);
        Assert.Equal(typeof(Task<BlockingBenchmarkSuiteResult>), method.ReturnType);
    }

    private sealed class FakeBlockingBenchmarkSuiteRunner(
        BenchmarkCatalog catalog,
        Func<string, Task<BenchmarkCaseRunResult>> execute) : BlockingBenchmarkSuiteRunner(new CustomFoilSolverFacade(), catalog)
    {
        private readonly Func<string, Task<BenchmarkCaseRunResult>> execute = execute;

        protected override Task<BenchmarkCaseRunResult> ExecuteCaseAsync(
            string caseId,
            IProgress<SolverProgress>? progress,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return execute(caseId);
        }
    }
}
