using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Tests;

public sealed class BenchmarkRunTests
{
    [Fact]
    public async Task RunBenchmarkCaseAsync_runs_single_element_case_with_exact_conditions_and_point_review_data()
    {
        var solver = new CustomFoilSolverFacade();

        var result = await solver.RunBenchmarkCaseAsync("naca0012-tmr-wt");

        Assert.True(result.SetupAccepted);
        Assert.Equal("naca0012-tmr-wt", result.BenchmarkCase.CaseId);
        Assert.Equal(BenchmarkGateMode.Blocking, result.GateMode);
        Assert.True(result.BlocksAutomation);
        Assert.Equal(BenchmarkGateReasonCode.BlockingCriteriaSatisfied, result.GatePolicy.ReasonCode);
        Assert.Contains("blocking", result.GatePolicy.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0.15, result.Conditions.PublishedMachNumber, 12);
        Assert.Equal(6_000_000.0, result.Conditions.PublishedReynoldsNumber, 3);
        Assert.Equal(3, result.Points.Count);
        Assert.Equal(result.BenchmarkCase.AnglesOfAttackDegrees, result.Points.Select(point => point.AngleOfAttackDegrees).ToArray());

        Assert.All(result.Points, point =>
        {
            Assert.Equal(BenchmarkObservedStatus.Converged, point.ActualStatus);
            Assert.Equal(BenchmarkPointReviewStatus.Passed, point.Status);
            Assert.IsType<SingleCaseSolveResult.Completed>(point.Result);
            Assert.NotNull(point.Outcome);
            Assert.NotNull(point.ComparisonOutputs);
            Assert.NotEmpty(point.Outcome!.Evidence.ResidualHistory);
            Assert.InRange(
                point.Outcome.Evidence.Termination.TriggerIteration,
                result.BenchmarkCase.CandidateTuning.Solver.TerminationCriteria!.MinimumIterationsBeforeConvergence,
                result.BenchmarkCase.IterationCap);
            Assert.True(point.Outcome.Evidence.Termination.MinimumIterationsSatisfied);
            Assert.Equal(result.BenchmarkCase.IterationCap, point.Outcome.Provenance.IterationCap);
            Assert.Equal(result.Conditions.ReferenceChordMeters, point.Conditions.ReferenceChordMeters, 12);
            Assert.Equal(point.Reference.ExpectedRuntimeStatus, point.Outcome.Status);
            Assert.True(point.Lift.Evaluated);
            Assert.True(point.Drag.Evaluated);
            Assert.True(point.Cx.Evaluated);
            Assert.True(point.Cy.Evaluated);
            Assert.NotNull(point.ComparisonOutputs);
            Assert.Equal(point.ComparisonOutputs!.Cy, point.Lift.RuntimeValue!.Value, 12);
            Assert.Equal(point.ComparisonOutputs.Cx, point.Drag.RuntimeValue!.Value, 12);
            Assert.Equal(point.Reference.Drag, point.Reference.Cx, 12);
            Assert.Equal(point.Reference.Lift, point.Reference.Cy, 12);
        });

        Assert.True(result.Passed);
        Assert.Equal(0, result.ToleranceExceededPointCount);
        Assert.Equal(0, result.RuntimeStatusProblemCount);
        Assert.Equal(0, result.FailedPointCount);
    }

    [Fact]
    public async Task RunBenchmarkCaseAsync_runs_multi_element_case_and_preserves_multi_body_review_outputs()
    {
        var solver = new CustomFoilSolverFacade();
        var progressUpdates = new List<SolverProgress>();
        var progress = new CallbackProgress<SolverProgress>(update => progressUpdates.Add(update));

        var result = await solver.RunBenchmarkCaseAsync("high-lift-public", progress);

        Assert.True(result.SetupAccepted);
        Assert.Equal("high-lift-public", result.BenchmarkCase.CaseId);
        Assert.Equal(BenchmarkGateMode.Blocking, result.GateMode);
        Assert.True(result.BlocksAutomation);
        Assert.Equal(BenchmarkGateReasonCode.BlockingCriteriaSatisfied, result.GatePolicy.ReasonCode);
        Assert.Contains("blocking", result.GatePolicy.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1.0, result.Conditions.ReferenceChordMeters, 12);
        Assert.Equal(3, result.Points.Count);
        Assert.Contains(progressUpdates, update => update.Stage == SolverProgressStage.ImportingGeometry);
        Assert.Contains(progressUpdates, update => update.Stage == SolverProgressStage.GeneratingMesh);
        Assert.Contains(progressUpdates, update => update.Stage == SolverProgressStage.Solving && update.SweepPointCount == 3);

        Assert.All(result.Points, point =>
        {
            Assert.Equal(BenchmarkObservedStatus.Converged, point.ActualStatus);
            Assert.NotNull(point.ComparisonOutputs);
            Assert.Equal(3, point.ComparisonOutputs!.CpByBody.Count);
            Assert.Equal(point.Reference.ExpectedRuntimeStatus, point.Outcome!.Status);
            Assert.InRange(
                point.Outcome!.Evidence.Termination.TriggerIteration,
                result.BenchmarkCase.CandidateTuning.Solver.TerminationCriteria!.MinimumIterationsBeforeConvergence,
                result.BenchmarkCase.IterationCap);
            Assert.Equal(BenchmarkPointReviewStatus.Passed, point.Status);
            Assert.True(point.Cy.RuntimeValue > 0.0);
            Assert.True(point.Cx.RuntimeValue >= 0.0);
        });

        Assert.True(result.Passed);
        Assert.Equal(0, result.ToleranceExceededPointCount);
        Assert.Equal(0, result.RuntimeStatusProblemCount);
        Assert.Equal(0, result.FailedPointCount);
    }

    [Fact]
    public void Facade_interface_exposes_async_benchmark_entrypoint_with_progress_and_cancellation()
    {
        var method = typeof(ICustomFoilSolver).GetMethod(nameof(ICustomFoilSolver.RunBenchmarkCaseAsync));

        Assert.NotNull(method);
        Assert.Equal(typeof(string), method!.GetParameters()[0].ParameterType);
        Assert.Equal(typeof(IProgress<SolverProgress>), method.GetParameters()[1].ParameterType);
        Assert.Equal(typeof(CancellationToken), method.GetParameters()[2].ParameterType);
        Assert.Equal(typeof(Task<BenchmarkCaseRunResult>), method.ReturnType);
    }

    [Fact]
    public async Task RunBlockingBenchmarkSuiteAsync_matches_the_current_promoted_blocking_pair()
    {
        var solver = new CustomFoilSolverFacade();

        var result = await solver.RunBlockingBenchmarkSuiteAsync();

        Assert.True(result.Passed);
        Assert.Equal(["naca0012-tmr-wt", "high-lift-public"], result.Cases.Select(candidate => candidate.CaseId).ToArray());
        Assert.All(result.Cases, candidate => Assert.True(candidate.RunResult!.BlocksAutomation));
    }

    private sealed class CallbackProgress<T>(Action<T> callback) : IProgress<T>
    {
        private readonly Action<T> callback = callback ?? throw new ArgumentNullException(nameof(callback));

        public void Report(T value)
        {
            callback(value);
        }
    }
}
