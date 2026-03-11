using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Results;

public sealed class SingleRunResultTests
{
    [Fact]
    public void CreateSingleRunResult_preserves_the_finite_leaf_for_converged_like_raw_states()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var request = TurbulentRunRequest.Create(simulationCase, TurbulenceModelKind.StandardKOmega);
        var solver = new TurbulentFlowSolver();

        var solveState = solver.Run(
            request,
            topology,
            new TurbulentFlowSolverOptions(IterationCount: 1));
        var result = solver.CreateSingleRunResult(solveState);

        Assert.Equal(request.ModelKind, result.ModelKind);
        Assert.Equal(solveState.ModelId, result.ModelId);
        Assert.True(result.ReferenceArea > 0.0);
        Assert.NotEmpty(result.CpByBody);
    }

    [Fact]
    public void CreateSingleRunResult_preserves_body_order_and_repeatable_cp_series()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var request = TurbulentRunRequest.Create(simulationCase, TurbulenceModelKind.SstKOmega);
        var solver = new TurbulentFlowSolver();

        var first = solver.CreateSingleRunResult(solver.Run(request, topology, new TurbulentFlowSolverOptions(IterationCount: 1)));
        var second = solver.CreateSingleRunResult(solver.Run(request, topology, new TurbulentFlowSolverOptions(IterationCount: 1)));

        Assert.Equal(first.CpByBody.Select(series => series.BodyId).ToArray(), second.CpByBody.Select(series => series.BodyId).ToArray());
        Assert.Equal(first.CpByBody.Count, second.CpByBody.Count);

        for (var bodyIndex = 0; bodyIndex < first.CpByBody.Count; bodyIndex++)
        {
            var firstSeries = first.CpByBody[bodyIndex];
            var secondSeries = second.CpByBody[bodyIndex];
            Assert.Equal(firstSeries.Samples.Count, secondSeries.Samples.Count);

            for (var sampleIndex = 0; sampleIndex < firstSeries.Samples.Count; sampleIndex++)
            {
                Assert.Equal(firstSeries.Samples[sampleIndex].X, secondSeries.Samples[sampleIndex].X, 12);
                Assert.Equal(firstSeries.Samples[sampleIndex].Y, secondSeries.Samples[sampleIndex].Y, 12);
                Assert.Equal(firstSeries.Samples[sampleIndex].Cp, secondSeries.Samples[sampleIndex].Cp, 12);
            }
        }
    }
}
