using CustomFoilSolver.Numerics.Results;

namespace CustomFoilSolver.Numerics.Solvers;

public sealed record TurbulentTerminationCriteria(
    int MinimumIterationsBeforeConvergence = 3,
    int MinimumIterationsBeforeStall = 3,
    int ResidualWindow = 3,
    int ForceWindow = 3,
    double ConvergedResidualRatioThreshold = 0.15,
    double StallResidualRatioThreshold = 0.90,
    double StallForceDeltaThreshold = 5.0e-3,
    double DivergedResidualRatioThreshold = 8.0,
    double ConvergedForceDeltaThreshold = 1.0e-3,
    double RunawayResidualActivationThreshold = 1.0e-6,
    double TerminalPressureCorrectionThreshold = 25.0,
    double RunawayPressureCorrectionThreshold = 100_000.0,
    int RunawayPressureFloorHitThreshold = 32,
    int RunawayPressureFloorActiveCellThreshold = 8,
    double RunawayForceDeltaThreshold = 5.0e-2,
    double? ConvergedL2MassResidualThreshold = null)
{
    public static TurbulentTerminationCriteria Default { get; } = new();

    public int MinimumIterationsBeforeConvergence { get; } = MinimumIterationsBeforeConvergence > 0
        ? MinimumIterationsBeforeConvergence
        : throw new ArgumentOutOfRangeException(nameof(MinimumIterationsBeforeConvergence), "Minimum iterations before convergence must be positive.");

    public int MinimumIterationsBeforeStall { get; } = MinimumIterationsBeforeStall > 0
        ? MinimumIterationsBeforeStall
        : throw new ArgumentOutOfRangeException(nameof(MinimumIterationsBeforeStall), "Minimum iterations before stall must be positive.");

    public int ResidualWindow { get; } = ResidualWindow > 0
        ? ResidualWindow
        : throw new ArgumentOutOfRangeException(nameof(ResidualWindow), "Residual window must be positive.");

    public int ForceWindow { get; } = ForceWindow > 0
        ? ForceWindow
        : throw new ArgumentOutOfRangeException(nameof(ForceWindow), "Force window must be positive.");

    public double ConvergedResidualRatioThreshold { get; } = ConvergedResidualRatioThreshold >= 0.0
        && double.IsFinite(ConvergedResidualRatioThreshold)
        ? ConvergedResidualRatioThreshold
        : throw new ArgumentOutOfRangeException(nameof(ConvergedResidualRatioThreshold), "Converged residual ratio threshold must be finite and zero or greater.");

    public double StallResidualRatioThreshold { get; } = StallResidualRatioThreshold >= 0.0
        && double.IsFinite(StallResidualRatioThreshold)
        ? StallResidualRatioThreshold
        : throw new ArgumentOutOfRangeException(nameof(StallResidualRatioThreshold), "Stall residual ratio threshold must be finite and zero or greater.");

    public double StallForceDeltaThreshold { get; } = StallForceDeltaThreshold >= 0.0
        && double.IsFinite(StallForceDeltaThreshold)
        ? StallForceDeltaThreshold
        : throw new ArgumentOutOfRangeException(nameof(StallForceDeltaThreshold), "Stall force delta threshold must be finite and zero or greater.");

    public double DivergedResidualRatioThreshold { get; } = DivergedResidualRatioThreshold > 0.0
        && double.IsFinite(DivergedResidualRatioThreshold)
        ? DivergedResidualRatioThreshold
        : throw new ArgumentOutOfRangeException(nameof(DivergedResidualRatioThreshold), "Diverged residual ratio threshold must be finite and positive.");

    public double ConvergedForceDeltaThreshold { get; } = ConvergedForceDeltaThreshold >= 0.0
        && double.IsFinite(ConvergedForceDeltaThreshold)
        ? ConvergedForceDeltaThreshold
        : throw new ArgumentOutOfRangeException(nameof(ConvergedForceDeltaThreshold), "Converged force delta threshold must be finite and zero or greater.");

    public double RunawayResidualActivationThreshold { get; } = RunawayResidualActivationThreshold >= 0.0
        && double.IsFinite(RunawayResidualActivationThreshold)
        ? RunawayResidualActivationThreshold
        : throw new ArgumentOutOfRangeException(nameof(RunawayResidualActivationThreshold), "Runaway residual activation threshold must be finite and zero or greater.");

    public double TerminalPressureCorrectionThreshold { get; } = TerminalPressureCorrectionThreshold >= 0.0
        && double.IsFinite(TerminalPressureCorrectionThreshold)
        ? TerminalPressureCorrectionThreshold
        : throw new ArgumentOutOfRangeException(nameof(TerminalPressureCorrectionThreshold), "Terminal pressure correction threshold must be finite and zero or greater.");

    public double RunawayPressureCorrectionThreshold { get; } = RunawayPressureCorrectionThreshold >= 0.0
        && double.IsFinite(RunawayPressureCorrectionThreshold)
        ? RunawayPressureCorrectionThreshold
        : throw new ArgumentOutOfRangeException(nameof(RunawayPressureCorrectionThreshold), "Runaway pressure-correction threshold must be finite and zero or greater.");

    public int RunawayPressureFloorHitThreshold { get; } = RunawayPressureFloorHitThreshold >= 0
        ? RunawayPressureFloorHitThreshold
        : throw new ArgumentOutOfRangeException(nameof(RunawayPressureFloorHitThreshold), "Runaway pressure-floor hit threshold must be zero or greater.");

    public int RunawayPressureFloorActiveCellThreshold { get; } = RunawayPressureFloorActiveCellThreshold >= 0
        ? RunawayPressureFloorActiveCellThreshold
        : throw new ArgumentOutOfRangeException(nameof(RunawayPressureFloorActiveCellThreshold), "Runaway pressure-floor active-cell threshold must be zero or greater.");

    public double RunawayForceDeltaThreshold { get; } = RunawayForceDeltaThreshold >= 0.0
        && double.IsFinite(RunawayForceDeltaThreshold)
        ? RunawayForceDeltaThreshold
        : throw new ArgumentOutOfRangeException(nameof(RunawayForceDeltaThreshold), "Runaway force-delta threshold must be finite and zero or greater.");

    public double? ConvergedL2MassResidualThreshold { get; } = ConvergedL2MassResidualThreshold is null
        || (ConvergedL2MassResidualThreshold.Value >= 0.0 && double.IsFinite(ConvergedL2MassResidualThreshold.Value))
        ? ConvergedL2MassResidualThreshold
        : throw new ArgumentOutOfRangeException(nameof(ConvergedL2MassResidualThreshold), "Converged L2 mass residual threshold must be finite and zero or greater when present.");
}

public sealed record TurbulentTerminationDecision(
    bool ShouldStop,
    SolveTerminalStatus TerminalStatus,
    SingleRunTerminationEvidence Evidence);

public sealed class TurbulentTerminationClassifier
{
    public TurbulentTerminationDecision Evaluate(
        IReadOnlyList<TurbulentIterationSample> iterationHistory,
        IReadOnlyList<SingleRunForceSample> forceHistory,
        int iterationLimit,
        TurbulentTerminationCriteria? criteria = null,
        bool invalidStateDetected = false)
    {
        ArgumentNullException.ThrowIfNull(iterationHistory);
        ArgumentNullException.ThrowIfNull(forceHistory);
        criteria ??= TurbulentTerminationCriteria.Default;

        if (iterationHistory.Count == 0 && !invalidStateDetected)
        {
            throw new ArgumentException("Iteration history must contain at least one sample.", nameof(iterationHistory));
        }

        if (forceHistory.Count != iterationHistory.Count)
        {
            throw new ArgumentException("Force history must align with iteration history.", nameof(forceHistory));
        }

        if (iterationLimit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(iterationLimit), "Iteration limit must be positive.");
        }

        var triggerIteration = iterationHistory.Count > 0
            ? iterationHistory[^1].Iteration
            : 1;

        if (invalidStateDetected)
        {
            return Stop(
                SolveTerminalStatus.Diverged,
                "InvalidState",
                triggerIteration,
                minimumIterationsSatisfied: iterationHistory.Count >= criteria.MinimumIterationsBeforeConvergence,
                residualImprovementRatio: null,
                maximumRecentForceDelta: null,
                runawayGrowthRatio: null,
                residualWindow: 0,
                forceWindow: 0);
        }

        var residualWindow = Math.Min(criteria.ResidualWindow, iterationHistory.Count);
        var forceWindow = Math.Min(criteria.ForceWindow, forceHistory.Count);
        var convergenceMinimumIterationsSatisfied = iterationHistory.Count >= criteria.MinimumIterationsBeforeConvergence;
        var stallMinimumIterationsSatisfied = iterationHistory.Count >= criteria.MinimumIterationsBeforeStall;
        double? residualImprovementRatio = convergenceMinimumIterationsSatisfied || stallMinimumIterationsSatisfied
            ? ComputeResidualImprovementRatio(iterationHistory, residualWindow)
            : null;
        var latestL2MassResidual = iterationHistory.Count > 0
            ? iterationHistory[^1].L2MassResidual
            : (double?)null;
        double? maximumRecentForceDelta = convergenceMinimumIterationsSatisfied || stallMinimumIterationsSatisfied
            ? ComputeMaximumRecentForceDelta(forceHistory, forceWindow)
            : null;
        double? runawayGrowthRatio = convergenceMinimumIterationsSatisfied || stallMinimumIterationsSatisfied
            ? ComputeRunawayGrowthRatio(iterationHistory, residualWindow)
            : null;
        var divergenceThreshold = criteria.DivergedResidualRatioThreshold;
        var convergedResidualThreshold = criteria.ConvergedResidualRatioThreshold;
        var convergedForceThreshold = criteria.ConvergedForceDeltaThreshold;
        var convergedL2ResidualThreshold = criteria.ConvergedL2MassResidualThreshold;
        var stallResidualThreshold = criteria.StallResidualRatioThreshold;
        var stallForceThreshold = criteria.StallForceDeltaThreshold;
        var runawayActivationThreshold = criteria.RunawayResidualActivationThreshold;
        var latestMaximumMassResidual = iterationHistory.Count > 0
            ? iterationHistory[^1].MaximumMassResidual
            : 0.0;
        var latestMaximumPressureCorrection = iterationHistory.Count > 0
            ? iterationHistory[^1].MaximumPressureCorrection
            : 0.0;
        var latestPressureFloorHitCount = iterationHistory.Count > 0
            ? iterationHistory[^1].PressureFloorHitCount
            : 0;
        var latestPressureFloorActiveCellCount = iterationHistory.Count > 0
            ? iterationHistory[^1].PressureFloorActiveCellCount
            : 0;
        var pressureCorrectionSettled = latestMaximumPressureCorrection <= criteria.TerminalPressureCorrectionThreshold;
        var runawayDistressDetected = latestMaximumPressureCorrection >= criteria.RunawayPressureCorrectionThreshold
            || latestPressureFloorHitCount >= criteria.RunawayPressureFloorHitThreshold
            || latestPressureFloorActiveCellCount >= criteria.RunawayPressureFloorActiveCellThreshold
            || (maximumRecentForceDelta is not null && maximumRecentForceDelta.Value >= criteria.RunawayForceDeltaThreshold);

        if (runawayGrowthRatio is not null
            && latestMaximumMassResidual >= runawayActivationThreshold
            && runawayDistressDetected
            && runawayGrowthRatio.Value >= divergenceThreshold)
        {
            return Stop(
                SolveTerminalStatus.Diverged,
                "RunawayResidualGrowth",
                triggerIteration,
                convergenceMinimumIterationsSatisfied || stallMinimumIterationsSatisfied,
                residualImprovementRatio,
                maximumRecentForceDelta,
                runawayGrowthRatio,
                residualWindow,
                forceWindow);
        }

        if (convergenceMinimumIterationsSatisfied
            && pressureCorrectionSettled
            && maximumRecentForceDelta is not null
            && ((residualImprovementRatio is not null
                    && residualImprovementRatio.Value <= convergedResidualThreshold)
                || (convergedL2ResidualThreshold is not null
                    && latestL2MassResidual is not null
                    && latestL2MassResidual.Value <= convergedL2ResidualThreshold.Value))
            && maximumRecentForceDelta.Value <= convergedForceThreshold)
        {
            return Stop(
                SolveTerminalStatus.Converged,
                "ResidualAndForceWindowSatisfied",
                triggerIteration,
                minimumIterationsSatisfied: true,
                residualImprovementRatio,
                maximumRecentForceDelta,
                runawayGrowthRatio,
                residualWindow,
                forceWindow);
        }

        if (stallMinimumIterationsSatisfied
            && pressureCorrectionSettled
            && residualImprovementRatio is not null
            && residualImprovementRatio.Value >= stallResidualThreshold
            && maximumRecentForceDelta is not null
            && maximumRecentForceDelta.Value <= stallForceThreshold
            && runawayGrowthRatio is not null
            && runawayGrowthRatio.Value < divergenceThreshold)
        {
            return Stop(
                SolveTerminalStatus.Stalled,
                "ResidualPlateauDetected",
                triggerIteration,
                minimumIterationsSatisfied: true,
                residualImprovementRatio,
                maximumRecentForceDelta,
                runawayGrowthRatio,
                residualWindow,
                forceWindow);
        }

        if (triggerIteration >= iterationLimit)
        {
            return Stop(
                SolveTerminalStatus.IterationLimitReached,
                "IterationCapReached",
                triggerIteration,
                minimumIterationsSatisfied: convergenceMinimumIterationsSatisfied || stallMinimumIterationsSatisfied,
                residualImprovementRatio,
                maximumRecentForceDelta,
                runawayGrowthRatio,
                residualWindow,
                forceWindow);
        }

        return new TurbulentTerminationDecision(
            false,
            SolveTerminalStatus.IterationLimitReached,
            new SingleRunTerminationEvidence(
                SolveTerminalStatus.IterationLimitReached,
                "Continue",
                residualWindow,
                forceWindow,
                convergenceMinimumIterationsSatisfied || stallMinimumIterationsSatisfied,
                residualImprovementRatio,
                maximumRecentForceDelta,
                runawayGrowthRatio,
                triggerIteration));
    }

    private static TurbulentTerminationDecision Stop(
        SolveTerminalStatus status,
        string reasonCode,
        int triggerIteration,
        bool minimumIterationsSatisfied,
        double? residualImprovementRatio,
        double? maximumRecentForceDelta,
        double? runawayGrowthRatio,
        int residualWindow,
        int forceWindow)
    {
        return new TurbulentTerminationDecision(
            true,
            status,
            new SingleRunTerminationEvidence(
                status,
                reasonCode,
                residualWindow,
                forceWindow,
                minimumIterationsSatisfied,
                residualImprovementRatio,
                maximumRecentForceDelta,
                runawayGrowthRatio,
                triggerIteration));
    }

    private static double ComputeResidualImprovementRatio(
        IReadOnlyList<TurbulentIterationSample> history,
        int residualWindow)
    {
        var window = history.Skip(Math.Max(0, history.Count - residualWindow)).ToArray();
        var baseline = Math.Max(window[0].MaximumMassResidual, 1.0e-12);
        return window[^1].MaximumMassResidual / baseline;
    }

    private static double ComputeRunawayGrowthRatio(
        IReadOnlyList<TurbulentIterationSample> history,
        int residualWindow)
    {
        var window = history.Skip(Math.Max(0, history.Count - residualWindow)).ToArray();
        var minimumResidual = Math.Max(window.Min(sample => sample.MaximumMassResidual), 1.0e-12);
        return window[^1].MaximumMassResidual / minimumResidual;
    }

    private static double ComputeMaximumRecentForceDelta(
        IReadOnlyList<SingleRunForceSample> history,
        int forceWindow)
    {
        var window = history.Skip(Math.Max(0, history.Count - forceWindow)).ToArray();
        var deltas = new List<double>(window.Length - 1);
        for (var index = 1; index < window.Length; index++)
        {
            deltas.Add(Math.Abs(window[index].Cx - window[index - 1].Cx));
            deltas.Add(Math.Abs(window[index].Cy - window[index - 1].Cy));
        }

        return deltas.Count == 0 ? 0.0 : deltas.Max();
    }
}
