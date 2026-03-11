using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Solvers;

public sealed class TurbulentFlowSolverTests
{
    [Fact]
    public void Run_captures_force_history_and_iteration_limit_evidence_when_the_cap_is_hit()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var request = TurbulentRunRequest.Create(simulationCase, TurbulenceModelKind.StandardKOmega);
        var solver = new TurbulentFlowSolver();

        var result = solver.Run(
            request,
            topology,
            new TurbulentFlowSolverOptions(IterationCount: 1));

        Assert.Equal(SolveTerminalStatus.IterationLimitReached, result.Status);
        Assert.Single(result.IterationHistory);
        Assert.Single(result.ForceHistory);
        Assert.Equal(result.IterationHistory.Count, result.RestartHandle.IterationHistory.Count);
        Assert.Equal(result.ForceHistory.Count, result.RestartHandle.ForceHistory.Count);
        Assert.Equal("IterationCapReached", result.TerminationEvidence.ReasonCode);
        Assert.Equal(result.Status, result.TerminationEvidence.Status);
    }

    [Fact]
    public void RunSingle_returns_truthful_non_success_outcome_without_fabricated_outputs()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(
            out var topology,
            targetWallYPlus: 2.5);
        var request = TurbulentRunRequest.Create(simulationCase, TurbulenceModelKind.StandardKOmega);
        var solver = new TurbulentFlowSolver();

        var outcome = solver.RunSingle(
            request,
            topology,
            new TurbulentFlowSolverOptions(IterationCount: 1));

        Assert.Equal(SolveTerminalStatus.IterationLimitReached, outcome.Status);
        Assert.Null(outcome.Outputs);
        Assert.Single(outcome.Evidence.ResidualHistory);
        Assert.Single(outcome.Evidence.ForceHistory);
        Assert.Equal(request.ModelKind, outcome.Provenance.Turbulence.ModelKind);
        Assert.Contains(outcome.Warnings, warning => warning.Code == CaseDiagnosticCodes.WallResolutionWarning);
    }

    [Fact]
    public void Restart_returns_diverged_when_live_fields_are_non_finite_before_sample_materialization()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var request = TurbulentRunRequest.Create(simulationCase, TurbulenceModelKind.StandardKOmega);
        var solver = new TurbulentFlowSolver();

        var baseline = solver.Run(
            request,
            topology,
            new TurbulentFlowSolverOptions(IterationCount: 1));
        baseline.RestartHandle.Fields.Density[0] = double.NaN;

        var result = solver.Restart(baseline.RestartHandle, additionalIterations: 1);

        Assert.Equal(SolveTerminalStatus.Diverged, result.Status);
        Assert.Equal("InvalidState", result.TerminationEvidence.ReasonCode);
        Assert.Single(result.IterationHistory);
        Assert.Single(result.ForceHistory);
        Assert.Equal(result.IterationHistory.Count, result.RestartHandle.IterationHistory.Count);
        Assert.Equal(result.ForceHistory.Count, result.RestartHandle.ForceHistory.Count);
    }

    [Fact]
    public void RunSingle_returns_diverged_outcome_with_evidence_and_without_outputs_for_invalid_live_state()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var request = TurbulentRunRequest.Create(simulationCase, TurbulenceModelKind.StandardKOmega);
        var solver = new TurbulentFlowSolver();

        var baseline = solver.Run(
            request,
            topology,
            new TurbulentFlowSolverOptions(IterationCount: 1));
        baseline.RestartHandle.Fields.Density[0] = double.PositiveInfinity;

        var outcome = solver.CreateSingleRunOutcome(solver.Restart(baseline.RestartHandle, additionalIterations: 1));

        Assert.Equal(SolveTerminalStatus.Diverged, outcome.Status);
        Assert.Null(outcome.Outputs);
        Assert.Equal("InvalidState", outcome.Evidence.Termination.ReasonCode);
        Assert.Single(outcome.Evidence.ResidualHistory);
        Assert.Single(outcome.Evidence.ForceHistory);
        Assert.Equal(request.ModelKind, outcome.Provenance.Turbulence.ModelKind);
    }
}
