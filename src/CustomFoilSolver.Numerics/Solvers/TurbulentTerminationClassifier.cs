using CustomFoilSolver.Numerics.Results;

namespace CustomFoilSolver.Numerics.Solvers;

public sealed record TurbulentTerminationDecision(
    bool ShouldStop,
    SolveTerminalStatus TerminalStatus,
    SingleRunTerminationEvidence Evidence);

public sealed class TurbulentTerminationClassifier
{
    private const int MinimumIterations = 3;
    private const int ResidualWindow = 3;
    private const int ForceWindow = 3;
    private const double ConvergedResidualRatioThreshold = 0.15;
    private const double StallResidualRatioThreshold = 0.90;
    private const double DivergedResidualRatioThreshold = 8.0;
    private const double ConvergedForceDeltaThreshold = 1.0e-3;

    public TurbulentTerminationDecision Evaluate(
        IReadOnlyList<TurbulentIterationSample> iterationHistory,
        IReadOnlyList<SingleRunForceSample> forceHistory,
        int iterationLimit,
        bool invalidStateDetected = false)
    {
        ArgumentNullException.ThrowIfNull(iterationHistory);
        ArgumentNullException.ThrowIfNull(forceHistory);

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
                minimumIterationsSatisfied: iterationHistory.Count >= MinimumIterations,
                residualImprovementRatio: null,
                maximumRecentForceDelta: null,
                runawayGrowthRatio: null);
        }

        var minimumIterationsSatisfied = iterationHistory.Count >= MinimumIterations;
        double? residualImprovementRatio = minimumIterationsSatisfied
            ? ComputeResidualImprovementRatio(iterationHistory)
            : null;
        double? maximumRecentForceDelta = minimumIterationsSatisfied
            ? ComputeMaximumRecentForceDelta(forceHistory)
            : null;
        double? runawayGrowthRatio = minimumIterationsSatisfied
            ? ComputeRunawayGrowthRatio(iterationHistory)
            : null;

        if (runawayGrowthRatio is >= DivergedResidualRatioThreshold)
        {
            return Stop(
                SolveTerminalStatus.Diverged,
                "RunawayResidualGrowth",
                triggerIteration,
                minimumIterationsSatisfied,
                residualImprovementRatio,
                maximumRecentForceDelta,
                runawayGrowthRatio);
        }

        if (minimumIterationsSatisfied
            && residualImprovementRatio is <= ConvergedResidualRatioThreshold
            && maximumRecentForceDelta is <= ConvergedForceDeltaThreshold)
        {
            return Stop(
                SolveTerminalStatus.Converged,
                "ResidualAndForceWindowSatisfied",
                triggerIteration,
                minimumIterationsSatisfied,
                residualImprovementRatio,
                maximumRecentForceDelta,
                runawayGrowthRatio);
        }

        if (minimumIterationsSatisfied
            && residualImprovementRatio is >= StallResidualRatioThreshold
            && runawayGrowthRatio is < DivergedResidualRatioThreshold)
        {
            return Stop(
                SolveTerminalStatus.Stalled,
                "ResidualPlateauDetected",
                triggerIteration,
                minimumIterationsSatisfied,
                residualImprovementRatio,
                maximumRecentForceDelta,
                runawayGrowthRatio);
        }

        if (triggerIteration >= iterationLimit)
        {
            return Stop(
                SolveTerminalStatus.IterationLimitReached,
                "IterationCapReached",
                triggerIteration,
                minimumIterationsSatisfied,
                residualImprovementRatio,
                maximumRecentForceDelta,
                runawayGrowthRatio);
        }

        return new TurbulentTerminationDecision(
            false,
            SolveTerminalStatus.IterationLimitReached,
            new SingleRunTerminationEvidence(
                SolveTerminalStatus.IterationLimitReached,
                "Continue",
                ResidualWindow,
                ForceWindow,
                minimumIterationsSatisfied,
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
        double? runawayGrowthRatio)
    {
        return new TurbulentTerminationDecision(
            true,
            status,
            new SingleRunTerminationEvidence(
                status,
                reasonCode,
                ResidualWindow,
                ForceWindow,
                minimumIterationsSatisfied,
                residualImprovementRatio,
                maximumRecentForceDelta,
                runawayGrowthRatio,
                triggerIteration));
    }

    private static double ComputeResidualImprovementRatio(IReadOnlyList<TurbulentIterationSample> history)
    {
        var window = history.Skip(Math.Max(0, history.Count - ResidualWindow)).ToArray();
        var baseline = Math.Max(window[0].MaximumMassResidual, 1.0e-12);
        return window[^1].MaximumMassResidual / baseline;
    }

    private static double ComputeRunawayGrowthRatio(IReadOnlyList<TurbulentIterationSample> history)
    {
        var window = history.Skip(Math.Max(0, history.Count - ResidualWindow)).ToArray();
        var baseline = Math.Max(window[0].MaximumMassResidual, 1.0e-12);
        return window[^1].MaximumMassResidual / baseline;
    }

    private static double ComputeMaximumRecentForceDelta(IReadOnlyList<SingleRunForceSample> history)
    {
        var window = history.Skip(Math.Max(0, history.Count - ForceWindow)).ToArray();
        var deltas = new List<double>(window.Length - 1);
        for (var index = 1; index < window.Length; index++)
        {
            deltas.Add(Math.Abs(window[index].Cx - window[index - 1].Cx));
            deltas.Add(Math.Abs(window[index].Cy - window[index - 1].Cy));
        }

        return deltas.Count == 0 ? 0.0 : deltas.Max();
    }
}
