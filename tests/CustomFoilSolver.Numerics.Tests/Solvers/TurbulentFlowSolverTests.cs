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

    [Fact]
    public void RunWarmStarted_seeds_a_changed_angle_run_without_carrying_forward_old_history()
    {
        var seedCase = NumericsTestCaseFactory.CreateMinimalWallCase(
            out var seedTopology,
            angleOfAttackDegrees: 2.0);
        var seedRequest = TurbulentRunRequest.Create(seedCase, TurbulenceModelKind.StandardKOmega);
        var solver = new TurbulentFlowSolver();

        var seedState = solver.Run(
            seedRequest,
            seedTopology,
            new TurbulentFlowSolverOptions(IterationCount: 1));

        var changedAngleCase = NumericsTestCaseFactory.CreateMinimalWallCase(
            out var changedAngleTopology,
            angleOfAttackDegrees: 8.0);
        var changedAngleRequest = TurbulentRunRequest.Create(changedAngleCase, TurbulenceModelKind.StandardKOmega);

        var warmStarted = solver.RunWarmStarted(
            changedAngleRequest,
            changedAngleTopology,
            seedState.RestartHandle,
            new TurbulentFlowSolverOptions(IterationCount: 1));

        Assert.Equal(8.0, warmStarted.Case.Freestream.AngleOfAttackDegrees);
        Assert.Single(warmStarted.IterationHistory);
        Assert.Single(warmStarted.ForceHistory);
        Assert.Equal(1, warmStarted.RestartHandle.CompletedIterations);
        Assert.Equal(changedAngleRequest.ModelKind, warmStarted.ModelKind);
    }

    [Fact]
    public void RunSingle_returns_explicit_unsupported_flow_regime_diagnostic()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var request = TurbulentRunRequest.Create(
            simulationCase,
            TurbulenceModelKind.SstKOmega,
            initialization: null,
            flowRegime: FlowRegimeKind.DualTimeUrans,
            transitionModel: TransitionModelKind.None);
        var solver = new TurbulentFlowSolver();

        var outcome = solver.RunSingle(request, topology, new TurbulentFlowSolverOptions(IterationCount: 4));

        Assert.Equal(SolveTerminalStatus.Diverged, outcome.Status);
        Assert.Null(outcome.Outputs);
        Assert.Equal(CaseDiagnosticCodes.UnsupportedFlowRegimeError, outcome.Evidence.Termination.ReasonCode);
        Assert.Contains(outcome.Warnings, warning => warning.Code == CaseDiagnosticCodes.UnsupportedFlowRegimeError);
    }

    [Fact]
    public void RunSingle_returns_explicit_unsupported_transition_diagnostic()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var request = TurbulentRunRequest.Create(
            simulationCase,
            TurbulenceModelKind.SstKOmega,
            initialization: null,
            flowRegime: FlowRegimeKind.SteadyRans,
            transitionModel: TransitionModelKind.LangtryMenter2009);
        var solver = new TurbulentFlowSolver();

        var outcome = solver.RunSingle(request, topology, new TurbulentFlowSolverOptions(IterationCount: 4));

        Assert.Equal(SolveTerminalStatus.Diverged, outcome.Status);
        Assert.Null(outcome.Outputs);
        Assert.Equal(CaseDiagnosticCodes.UnsupportedTransitionModelError, outcome.Evidence.Termination.ReasonCode);
        Assert.Contains(outcome.Warnings, warning => warning.Code == CaseDiagnosticCodes.UnsupportedTransitionModelError);
    }

    [Fact]
    public void RunSingle_surfaces_per_equation_linear_solve_evidence_in_residual_history()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var request = TurbulentRunRequest.Create(simulationCase, TurbulenceModelKind.SstKOmega);
        var solver = new TurbulentFlowSolver();

        var outcome = solver.RunSingle(
            request,
            topology,
            new TurbulentFlowSolverOptions(
                IterationCount: 1,
                NumericalControls: new RansNumericalControls(
                    StartupFirstOrderIterations: 0,
                    EnableSecondOrderAfterStartup: true,
                    MaximumPressureCorrectionIterations: 3)));

        var sample = Assert.Single(outcome.Evidence.ResidualHistory);
        Assert.NotNull(sample.MomentumXLinearSolve);
        Assert.NotNull(sample.MomentumYLinearSolve);
        Assert.NotNull(sample.PressureCorrectionLinearSolve);
        Assert.NotNull(sample.KLinearSolve);
        Assert.NotNull(sample.OmegaLinearSolve);
        Assert.True(sample.PressureCorrectionSweepCount > 0);
        Assert.True(sample.IterationSolveMilliseconds >= 0.0);
        Assert.Equal(TransportDiscretizationKind.BoundedSecondOrderUpwind, sample.TransportScheme);
    }
}
