using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;
using CustomFoilSolver.Cases.Diagnostics;

namespace CustomFoilSolver.Tests;

public sealed class BenchmarkConvergenceRunTests
{
    [Fact]
    public async Task RunBenchmarkConvergenceAsync_runs_single_element_case_across_four_levels()
    {
        var solver = new CustomFoilSolverFacade();

        var result = await solver.RunBenchmarkConvergenceAsync("naca0012-tmr-wt");

        Assert.Equal("naca0012-tmr-wt", result.CaseId);
        Assert.Equal(BenchmarkConvergenceVerdict.Ready, result.Verdict);
        Assert.Equal(4, result.Levels.Count);
        Assert.Equal(result.BenchmarkCase.AnglesOfAttackDegrees, result.Study.AnglesOfAttackDegrees);
        Assert.All(result.Angles, angle =>
        {
            Assert.Equal(BenchmarkConvergenceVerdict.Ready, angle.Verdict);
            Assert.True(angle.RuntimeStatusStable);
            Assert.Equal(BenchmarkObservedStatus.Converged, angle.StableRuntimeStatus);
        });
        Assert.All(result.Levels, level =>
        {
            Assert.True(level.CaseResult.SetupAccepted);
            Assert.Equal(result.FamilyFingerprint, level.FamilyFingerprint);
            Assert.Equal(level.Definition.LevelId, level.LevelId);
            Assert.Equal(result.BenchmarkCase.AnglesOfAttackDegrees.Count, level.Points.Count);
            Assert.NotNull(level.Definition.MeshOperatingPointHint);
            Assert.Equal(
                result.BenchmarkCase.CandidateTuning.Solver.TerminationCriteria!.MinimumIterationsBeforeStall,
                level.Definition.SolverTuning.TerminationCriteria!.MinimumIterationsBeforeStall);
            Assert.All(level.Points, point =>
            {
                Assert.NotNull(point.Outcome);
                Assert.NotNull(point.ComparisonOutputs);
                Assert.InRange(
                    point.Outcome!.Evidence.Termination.TriggerIteration,
                    level.Definition.SolverTuning.TerminationCriteria!.MinimumIterationsBeforeConvergence,
                    result.BenchmarkCase.IterationCap);
            });
        });

        var orderedLevels = result.Levels
            .OrderBy(level => level.Definition.RefinementRank)
            .ToArray();
        var cellCounts = string.Join(", ", orderedLevels.Select(level => $"{level.LevelId}={level.CellCount}"));
        Assert.All(orderedLevels, level => Assert.True(level.CellCount > 0, cellCounts));
        Assert.True(orderedLevels.Select(level => level.CellCount).Distinct().Count() >= 3, cellCounts);
        Assert.Equal(result.Levels.Count, result.Levels.Select(level => level.MeshFingerprint).Distinct().Count());
    }

    [Fact]
    public async Task RunBenchmarkConvergenceAsync_reuses_one_mesh_setup_per_level_for_multi_element_case()
    {
        var solver = new CustomFoilSolverFacade();
        var progressUpdates = new List<SolverProgress>();
        var progress = new CallbackProgress<SolverProgress>(update => progressUpdates.Add(update));

        var result = await solver.RunBenchmarkConvergenceAsync("high-lift-public", progress);

        Assert.Equal("high-lift-public", result.CaseId);
        Assert.Equal(BenchmarkConvergenceVerdict.Ready, result.Verdict);
        Assert.Equal(4, result.Levels.Count);
        Assert.All(result.Angles, angle =>
        {
            Assert.Equal(BenchmarkConvergenceVerdict.Ready, angle.Verdict);
            Assert.True(angle.RuntimeStatusStable);
            Assert.Equal(BenchmarkObservedStatus.Converged, angle.StableRuntimeStatus);
        });
        Assert.All(result.Levels, level =>
        {
            Assert.True(level.CaseResult.SetupAccepted);
            Assert.Equal(3, level.Points.Count);
            Assert.All(level.Points, point =>
            {
                Assert.Equal(BenchmarkObservedStatus.Converged, point.ActualStatus);
                Assert.Equal(BenchmarkPointReviewStatus.Passed, point.Status);
                Assert.NotNull(point.ComparisonOutputs);
                Assert.Equal(3, point.ComparisonOutputs!.CpByBody.Count);
            });
        });

        Assert.Equal(4, progressUpdates.Count(update => update.Stage == SolverProgressStage.ImportingGeometry));
        Assert.Equal(4, progressUpdates.Count(update => update.Stage == SolverProgressStage.GeneratingMesh));
        Assert.Equal(12, progressUpdates.Count(update => update.Stage == SolverProgressStage.Solving));
        Assert.Equal(12, progressUpdates.Count(update => update.Stage == SolverProgressStage.ValidatingCase));
        Assert.Equal(12, progressUpdates.Count(update => update.Stage == SolverProgressStage.AssemblingResult));
    }

    [Fact]
    public void Facade_interface_exposes_async_benchmark_convergence_entrypoint()
    {
        var method = typeof(ICustomFoilSolver).GetMethod(nameof(ICustomFoilSolver.RunBenchmarkConvergenceAsync));

        Assert.NotNull(method);
        Assert.Equal(typeof(string), method!.GetParameters()[0].ParameterType);
        Assert.Equal(typeof(IProgress<SolverProgress>), method.GetParameters()[1].ParameterType);
        Assert.Equal(typeof(CancellationToken), method.GetParameters()[2].ParameterType);
        Assert.Equal(typeof(Task<BenchmarkConvergenceStudyResult>), method.ReturnType);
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
