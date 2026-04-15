using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;

namespace CustomFoilSolver.Numerics.Tests.Solvers;

public sealed class TurbulentTerminationClassifierTests
{
    [Fact]
    public void Evaluate_returns_converged_when_residuals_improve_and_forces_stabilize()
    {
        var classifier = new TurbulentTerminationClassifier();
        var history = new[]
        {
            Residual(1, 1.0),
            Residual(2, 0.4),
            Residual(3, 0.08),
        };
        var forceHistory = new[]
        {
            Force(1, 0.1000, 0.5000),
            Force(2, 0.1004, 0.5003),
            Force(3, 0.1005, 0.5004),
        };

        var result = classifier.Evaluate(history, forceHistory, iterationLimit: 10);

        Assert.True(result.ShouldStop);
        Assert.Equal(SolveTerminalStatus.Converged, result.TerminalStatus);
        Assert.Equal("ResidualAndForceWindowSatisfied", result.Evidence.ReasonCode);
        Assert.True(result.Evidence.MinimumIterationsSatisfied);
    }

    [Fact]
    public void Evaluate_returns_stalled_when_residuals_plateau_without_runaway_growth()
    {
        var classifier = new TurbulentTerminationClassifier();
        var history = new[]
        {
            Residual(1, 1.0),
            Residual(2, 0.96),
            Residual(3, 0.95),
        };
        var forceHistory = new[]
        {
            Force(1, 0.1000, 0.5000),
            Force(2, 0.1004, 0.5003),
            Force(3, 0.1005, 0.5004),
        };

        var result = classifier.Evaluate(history, forceHistory, iterationLimit: 10);

        Assert.True(result.ShouldStop);
        Assert.Equal(SolveTerminalStatus.Stalled, result.TerminalStatus);
        Assert.Equal("ResidualPlateauDetected", result.Evidence.ReasonCode);
    }

    [Fact]
    public void Evaluate_does_not_stall_when_residuals_plateau_but_forces_are_still_moving()
    {
        var classifier = new TurbulentTerminationClassifier();
        var history = new[]
        {
            Residual(1, 1.0),
            Residual(2, 0.96),
            Residual(3, 0.95),
        };
        var forceHistory = new[]
        {
            Force(1, 0.10, 0.50),
            Force(2, 0.11, 0.52),
            Force(3, 0.12, 0.54),
        };

        var result = classifier.Evaluate(history, forceHistory, iterationLimit: 10);

        Assert.False(result.ShouldStop);
        Assert.Equal("Continue", result.Evidence.ReasonCode);
    }

    [Fact]
    public void Evaluate_returns_converged_when_l2_residual_floor_is_satisfied_and_forces_stabilize()
    {
        var classifier = new TurbulentTerminationClassifier();
        var history = new[]
        {
            Residual(1, 5.8, 0.030),
            Residual(2, 5.8, 0.024),
            Residual(3, 5.8, 0.020),
        };
        var forceHistory = new[]
        {
            Force(1, 0.10, 0.50),
            Force(2, 0.1004, 0.5002),
            Force(3, 0.1005, 0.5003),
        };
        var criteria = new TurbulentTerminationCriteria(
            ConvergedResidualRatioThreshold: 0.15,
            ConvergedForceDeltaThreshold: 0.001,
            ConvergedL2MassResidualThreshold: 0.021);

        var result = classifier.Evaluate(history, forceHistory, iterationLimit: 10, criteria);

        Assert.True(result.ShouldStop);
        Assert.Equal(SolveTerminalStatus.Converged, result.TerminalStatus);
        Assert.Equal("ResidualAndForceWindowSatisfied", result.Evidence.ReasonCode);
    }

    [Fact]
    public void Evaluate_does_not_converge_when_pressure_correction_remains_large()
    {
        var classifier = new TurbulentTerminationClassifier();
        var history = new[]
        {
            Residual(1, 1.0, pressureCorrection: 80.0),
            Residual(2, 0.4, pressureCorrection: 60.0),
            Residual(3, 0.08, pressureCorrection: 40.0),
        };
        var forceHistory = new[]
        {
            Force(1, 0.1000, 0.5000),
            Force(2, 0.1004, 0.5003),
            Force(3, 0.1005, 0.5004),
        };

        var result = classifier.Evaluate(history, forceHistory, iterationLimit: 10);

        Assert.False(result.ShouldStop);
        Assert.Equal("Continue", result.Evidence.ReasonCode);
    }

    [Fact]
    public void Evaluate_does_not_stall_when_pressure_correction_remains_large()
    {
        var classifier = new TurbulentTerminationClassifier();
        var history = new[]
        {
            Residual(1, 1.0, pressureCorrection: 80.0),
            Residual(2, 0.96, pressureCorrection: 65.0),
            Residual(3, 0.95, pressureCorrection: 50.0),
        };
        var forceHistory = new[]
        {
            Force(1, 0.1000, 0.5000),
            Force(2, 0.1004, 0.5003),
            Force(3, 0.1005, 0.5004),
        };

        var result = classifier.Evaluate(history, forceHistory, iterationLimit: 10);

        Assert.False(result.ShouldStop);
        Assert.Equal("Continue", result.Evidence.ReasonCode);
    }

    [Fact]
    public void Evaluate_respects_configured_minimum_iterations_before_stall()
    {
        var classifier = new TurbulentTerminationClassifier();
        var history = new[]
        {
            Residual(1, 1.0),
            Residual(2, 0.96),
            Residual(3, 0.95),
        };
        var forceHistory = new[]
        {
            Force(1, 0.10, 0.50),
            Force(2, 0.11, 0.52),
            Force(3, 0.12, 0.54),
        };
        var criteria = new TurbulentTerminationCriteria(
            MinimumIterationsBeforeConvergence: 3,
            MinimumIterationsBeforeStall: 6);

        var result = classifier.Evaluate(history, forceHistory, iterationLimit: 10, criteria);

        Assert.False(result.ShouldStop);
        Assert.Equal("Continue", result.Evidence.ReasonCode);
        Assert.Equal(3, result.Evidence.TriggerIteration);
    }

    [Fact]
    public void Evaluate_returns_diverged_for_invalid_or_runaway_state()
    {
        var classifier = new TurbulentTerminationClassifier();
        var history = new[]
        {
            Residual(1, 1.0),
            Residual(2, 4.0),
            Residual(3, 25.0),
        };
        var forceHistory = new[]
        {
            Force(1, 0.10, 0.50),
            Force(2, 0.20, 0.90),
            Force(3, 0.70, 2.00),
        };

        var result = classifier.Evaluate(history, forceHistory, iterationLimit: 10);

        Assert.True(result.ShouldStop);
        Assert.Equal(SolveTerminalStatus.Diverged, result.TerminalStatus);
        Assert.Equal("RunawayResidualGrowth", result.Evidence.ReasonCode);
        Assert.NotNull(result.Evidence.RunawayGrowthRatio);
    }

    [Fact]
    public void Evaluate_does_not_flag_runaway_on_a_single_residual_spike_without_pressure_or_force_distress()
    {
        var classifier = new TurbulentTerminationClassifier();
        var history = new[]
        {
            Residual(1, 1.0e-10, pressureCorrection: 100.0),
            Residual(2, 2.0e-10, pressureCorrection: 150.0),
            Residual(3, 2.0e-2, pressureCorrection: 25_000.0, pressureFloorHits: 4, pressureFloorActiveCells: 1),
        };
        var forceHistory = new[]
        {
            Force(1, 0.01540, 0.3977),
            Force(2, 0.01528, 0.4026),
            Force(3, 0.01516, 0.4078),
        };

        var result = classifier.Evaluate(history, forceHistory, iterationLimit: 10);

        Assert.False(result.ShouldStop);
        Assert.Equal("Continue", result.Evidence.ReasonCode);
        Assert.NotNull(result.Evidence.RunawayGrowthRatio);
    }

    [Fact]
    public void Evaluate_does_not_flag_runaway_when_residuals_remain_below_activation_floor()
    {
        var classifier = new TurbulentTerminationClassifier();
        var history = new[]
        {
            Residual(1, 1.0e-10),
            Residual(2, 5.0e-10),
            Residual(3, 9.0e-10),
        };
        var forceHistory = new[]
        {
            Force(1, 0.10, 0.50),
            Force(2, 0.11, 0.52),
            Force(3, 0.12, 0.54),
        };

        var result = classifier.Evaluate(history, forceHistory, iterationLimit: 10);

        Assert.False(result.ShouldStop);
        Assert.Equal("Continue", result.Evidence.ReasonCode);
        Assert.NotNull(result.Evidence.RunawayGrowthRatio);
    }

    [Fact]
    public void Evaluate_returns_diverged_for_invalid_state_signal_without_requiring_finite_samples()
    {
        var classifier = new TurbulentTerminationClassifier();
        var history = new[]
        {
            Residual(1, 1.0),
        };
        var forceHistory = new[]
        {
            Force(1, 0.10, 0.50),
        };

        var result = classifier.Evaluate(history, forceHistory, iterationLimit: 10, invalidStateDetected: true);

        Assert.True(result.ShouldStop);
        Assert.Equal(SolveTerminalStatus.Diverged, result.TerminalStatus);
        Assert.Equal("InvalidState", result.Evidence.ReasonCode);
        Assert.Null(result.Evidence.ResidualImprovementRatio);
        Assert.Null(result.Evidence.MaximumRecentForceDelta);
    }

    [Fact]
    public void Evaluate_returns_iteration_limit_reached_when_cap_is_hit_without_other_terminal_signal()
    {
        var classifier = new TurbulentTerminationClassifier();
        var history = new[]
        {
            Residual(1, 1.0),
            Residual(2, 0.7),
        };
        var forceHistory = new[]
        {
            Force(1, 0.10, 0.50),
            Force(2, 0.11, 0.51),
        };

        var result = classifier.Evaluate(history, forceHistory, iterationLimit: 2);

        Assert.True(result.ShouldStop);
        Assert.Equal(SolveTerminalStatus.IterationLimitReached, result.TerminalStatus);
        Assert.Equal("IterationCapReached", result.Evidence.ReasonCode);
    }

    private static TurbulentIterationSample Residual(
        int iteration,
        double maxResidual,
        double? l2Residual = null,
        double pressureCorrection = 0.0,
        int pressureFloorHits = 0,
        int pressureFloorActiveCells = 0)
    {
        return new TurbulentIterationSample(
            iteration,
            maxResidual,
            l2Residual ?? (maxResidual * 0.5),
            0.0,
            maxResidual * 0.2,
            maxResidual * 0.3,
            1.0,
            1.0,
            1.1,
            MaximumPressureCorrection: pressureCorrection,
            PressureFloorHitCount: pressureFloorHits,
            PressureFloorActiveCellCount: pressureFloorActiveCells);
    }

    private static SingleRunForceSample Force(int iteration, double cx, double cy)
    {
        return new SingleRunForceSample(
            iteration,
            ForceX: cx * 10.0,
            ForceY: cy * 10.0,
            Lift: cy * 10.0,
            Drag: cx * 10.0,
            Cx: cx,
            Cy: cy);
    }
}
