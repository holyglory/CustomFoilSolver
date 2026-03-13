namespace CustomFoilSolver.Benchmarks;

public enum BenchmarkConvergenceVerdict
{
    Ready,
    Inconclusive,
    Failed,
}

public enum BenchmarkConvergenceReasonCode
{
    ReadyCandidate,
    SetupFailure,
    MissingPointData,
    RuntimeStatusDrift,
    RuntimeStatusNotConverged,
    MetricNotEvaluated,
    MetricTrendNotTightening,
    FineGridChangeTooLarge,
}

public enum BenchmarkConvergenceMetricKind
{
    Lift,
    Drag,
    Cx,
    Cy,
}

public sealed record BenchmarkConvergenceReason(
    BenchmarkConvergenceReasonCode Code,
    BenchmarkConvergenceVerdict Impact,
    string Detail)
{
    public BenchmarkConvergenceReasonCode Code { get; } = Enum.IsDefined(Code)
        ? Code
        : throw new ArgumentOutOfRangeException(nameof(Code), "Benchmark convergence reason code must be a known enum value.");

    public BenchmarkConvergenceVerdict Impact { get; } = Enum.IsDefined(Impact)
        ? Impact
        : throw new ArgumentOutOfRangeException(nameof(Impact), "Benchmark convergence reason impact must be a known enum value.");

    public string Detail { get; } = string.IsNullOrWhiteSpace(Detail)
        ? throw new ArgumentException("Benchmark convergence reason detail is required.", nameof(Detail))
        : Detail;
}

public sealed record BenchmarkConvergenceLevelStatus(
    string LevelId,
    BenchmarkObservedStatus Status,
    BenchmarkPointReviewStatus ReviewStatus)
{
    public string LevelId { get; } = string.IsNullOrWhiteSpace(LevelId)
        ? throw new ArgumentException("Benchmark convergence level id is required.", nameof(LevelId))
        : LevelId;

    public BenchmarkObservedStatus Status { get; } = Enum.IsDefined(Status)
        ? Status
        : throw new ArgumentOutOfRangeException(nameof(Status), "Benchmark observed status must be a known enum value.");

    public BenchmarkPointReviewStatus ReviewStatus { get; } = Enum.IsDefined(ReviewStatus)
        ? ReviewStatus
        : throw new ArgumentOutOfRangeException(nameof(ReviewStatus), "Benchmark point review status must be a known enum value.");
}

public sealed record BenchmarkConvergenceLevelMetricValue(
    string LevelId,
    double? Value,
    bool Evaluated)
{
    public string LevelId { get; } = string.IsNullOrWhiteSpace(LevelId)
        ? throw new ArgumentException("Benchmark convergence level id is required.", nameof(LevelId))
        : LevelId;

    public double? Value { get; } = Value is null || double.IsFinite(Value.Value)
        ? Value
        : throw new ArgumentOutOfRangeException(nameof(Value), "Benchmark convergence metric values must be finite when present.");

    public bool Evaluated { get; } = Evaluated;
}

public sealed record BenchmarkConvergenceMetricDiagnostic(
    BenchmarkConvergenceMetricKind Metric,
    double AngleOfAttackDegrees,
    BenchmarkConvergenceVerdict Verdict,
    IReadOnlyList<BenchmarkConvergenceReason> Reasons,
    double AllowedAbsoluteError,
    IReadOnlyList<BenchmarkConvergenceLevelMetricValue> Values,
    double? CoarseToMediumAbsoluteDelta,
    double? MediumToFineAbsoluteDelta,
    double? FineToExtraFineAbsoluteDelta,
    double? FineToPreviousDeltaRatio,
    double? FineDeltaToToleranceRatio,
    bool StepDeltasNonIncreasing,
    bool FineDeltaWithinReadyThreshold)
{
    public BenchmarkConvergenceMetricKind Metric { get; } = Enum.IsDefined(Metric)
        ? Metric
        : throw new ArgumentOutOfRangeException(nameof(Metric), "Benchmark convergence metric kind must be a known enum value.");

    public double AngleOfAttackDegrees { get; } = double.IsFinite(AngleOfAttackDegrees)
        ? AngleOfAttackDegrees
        : throw new ArgumentOutOfRangeException(nameof(AngleOfAttackDegrees), "Angle of attack must be finite.");

    public BenchmarkConvergenceVerdict Verdict { get; } = Enum.IsDefined(Verdict)
        ? Verdict
        : throw new ArgumentOutOfRangeException(nameof(Verdict), "Benchmark convergence verdict must be a known enum value.");

    public IReadOnlyList<BenchmarkConvergenceReason> Reasons { get; } = Reasons ?? throw new ArgumentNullException(nameof(Reasons));

    public double AllowedAbsoluteError { get; } = AllowedAbsoluteError >= 0.0 && double.IsFinite(AllowedAbsoluteError)
        ? AllowedAbsoluteError
        : throw new ArgumentOutOfRangeException(nameof(AllowedAbsoluteError), "Allowed absolute error must be finite and zero or greater.");

    public IReadOnlyList<BenchmarkConvergenceLevelMetricValue> Values { get; } = Values is { Count: 4 }
        ? Values
        : throw new ArgumentException("Benchmark convergence metric diagnostics must contain exactly four level values.", nameof(Values));

    public double? CoarseToMediumAbsoluteDelta { get; } = ValidateNullableNonNegative(CoarseToMediumAbsoluteDelta, nameof(CoarseToMediumAbsoluteDelta));

    public double? MediumToFineAbsoluteDelta { get; } = ValidateNullableNonNegative(MediumToFineAbsoluteDelta, nameof(MediumToFineAbsoluteDelta));

    public double? FineToExtraFineAbsoluteDelta { get; } = ValidateNullableNonNegative(FineToExtraFineAbsoluteDelta, nameof(FineToExtraFineAbsoluteDelta));

    public double? FineToPreviousDeltaRatio { get; } = FineToPreviousDeltaRatio is null || (FineToPreviousDeltaRatio.Value >= 0.0 && double.IsFinite(FineToPreviousDeltaRatio.Value))
        ? FineToPreviousDeltaRatio
        : throw new ArgumentOutOfRangeException(nameof(FineToPreviousDeltaRatio), "Fine-to-previous delta ratio must be finite and zero or greater when present.");

    public double? FineDeltaToToleranceRatio { get; } = FineDeltaToToleranceRatio is null || (FineDeltaToToleranceRatio.Value >= 0.0 && double.IsFinite(FineDeltaToToleranceRatio.Value))
        ? FineDeltaToToleranceRatio
        : throw new ArgumentOutOfRangeException(nameof(FineDeltaToToleranceRatio), "Fine-delta-to-tolerance ratio must be finite and zero or greater when present.");

    public bool StepDeltasNonIncreasing { get; } = StepDeltasNonIncreasing;

    public bool FineDeltaWithinReadyThreshold { get; } = FineDeltaWithinReadyThreshold;

    public string Detail => Verdict == BenchmarkConvergenceVerdict.Ready
        ? "Metric stayed evaluable across the four-level family and the fine-grid change stayed within the ready threshold."
        : string.Join(" ", Reasons.Select(reason => reason.Detail));

    private static double? ValidateNullableNonNegative(double? value, string paramName)
    {
        return value is null || (value.Value >= 0.0 && double.IsFinite(value.Value))
            ? value
            : throw new ArgumentOutOfRangeException(paramName, "Benchmark convergence metric deltas must be finite and zero or greater when present.");
    }
}

public sealed record BenchmarkConvergenceAngleDiagnostic(
    double AngleOfAttackDegrees,
    BenchmarkConvergenceVerdict Verdict,
    IReadOnlyList<BenchmarkConvergenceReason> Reasons,
    IReadOnlyList<BenchmarkConvergenceLevelStatus> RuntimeStatuses,
    BenchmarkObservedStatus? StableRuntimeStatus,
    bool RuntimeStatusStable,
    IReadOnlyList<BenchmarkConvergenceMetricDiagnostic> Metrics)
{
    public double AngleOfAttackDegrees { get; } = double.IsFinite(AngleOfAttackDegrees)
        ? AngleOfAttackDegrees
        : throw new ArgumentOutOfRangeException(nameof(AngleOfAttackDegrees), "Angle of attack must be finite.");

    public BenchmarkConvergenceVerdict Verdict { get; } = Enum.IsDefined(Verdict)
        ? Verdict
        : throw new ArgumentOutOfRangeException(nameof(Verdict), "Benchmark convergence verdict must be a known enum value.");

    public IReadOnlyList<BenchmarkConvergenceReason> Reasons { get; } = Reasons ?? throw new ArgumentNullException(nameof(Reasons));

    public IReadOnlyList<BenchmarkConvergenceLevelStatus> RuntimeStatuses { get; } = RuntimeStatuses ?? throw new ArgumentNullException(nameof(RuntimeStatuses));

    public BenchmarkObservedStatus? StableRuntimeStatus { get; } = StableRuntimeStatus is null || Enum.IsDefined(StableRuntimeStatus.Value)
        ? StableRuntimeStatus
        : throw new ArgumentOutOfRangeException(nameof(StableRuntimeStatus), "Stable runtime status must be a known enum value when present.");

    public bool RuntimeStatusStable { get; } = RuntimeStatusStable;

    public IReadOnlyList<BenchmarkConvergenceMetricDiagnostic> Metrics { get; } = Metrics is { Count: 4 }
        ? Metrics
        : throw new ArgumentException("Benchmark convergence angle diagnostics must contain the four tracked metrics.", nameof(Metrics));

    public string Detail => Verdict == BenchmarkConvergenceVerdict.Ready
        ? "Runtime status stayed converged across every level and all tracked metrics satisfied the readiness checks."
        : string.Join(" ", Reasons.Select(reason => reason.Detail));
}

public sealed record BenchmarkConvergenceMetricSummary(
    BenchmarkConvergenceMetricKind Metric,
    BenchmarkConvergenceVerdict Verdict,
    int ReadyAngleCount,
    int InconclusiveAngleCount,
    int FailedAngleCount,
    double? WorstFineDeltaToToleranceRatio,
    IReadOnlyList<double> ProblemAngles)
{
    public BenchmarkConvergenceMetricKind Metric { get; } = Enum.IsDefined(Metric)
        ? Metric
        : throw new ArgumentOutOfRangeException(nameof(Metric), "Benchmark convergence metric kind must be a known enum value.");

    public BenchmarkConvergenceVerdict Verdict { get; } = Enum.IsDefined(Verdict)
        ? Verdict
        : throw new ArgumentOutOfRangeException(nameof(Verdict), "Benchmark convergence verdict must be a known enum value.");

    public int ReadyAngleCount { get; } = ReadyAngleCount >= 0
        ? ReadyAngleCount
        : throw new ArgumentOutOfRangeException(nameof(ReadyAngleCount), "Ready angle count must be zero or greater.");

    public int InconclusiveAngleCount { get; } = InconclusiveAngleCount >= 0
        ? InconclusiveAngleCount
        : throw new ArgumentOutOfRangeException(nameof(InconclusiveAngleCount), "Inconclusive angle count must be zero or greater.");

    public int FailedAngleCount { get; } = FailedAngleCount >= 0
        ? FailedAngleCount
        : throw new ArgumentOutOfRangeException(nameof(FailedAngleCount), "Failed angle count must be zero or greater.");

    public double? WorstFineDeltaToToleranceRatio { get; } = WorstFineDeltaToToleranceRatio is null || (WorstFineDeltaToToleranceRatio.Value >= 0.0 && double.IsFinite(WorstFineDeltaToToleranceRatio.Value))
        ? WorstFineDeltaToToleranceRatio
        : throw new ArgumentOutOfRangeException(nameof(WorstFineDeltaToToleranceRatio), "Worst fine-delta ratio must be finite and zero or greater when present.");

    public IReadOnlyList<double> ProblemAngles { get; } = ProblemAngles ?? throw new ArgumentNullException(nameof(ProblemAngles));
}

public sealed record BenchmarkConvergenceAssessment(
    BenchmarkConvergenceVerdict Verdict,
    IReadOnlyList<BenchmarkConvergenceReason> Reasons,
    IReadOnlyList<BenchmarkConvergenceAngleDiagnostic> Angles,
    IReadOnlyList<BenchmarkConvergenceMetricSummary> Metrics,
    bool AllLevelsSetupAccepted)
{
    private const double Epsilon = 1.0e-12;
    private const double FineDeltaReadyToleranceRatio = 1.0;

    public BenchmarkConvergenceVerdict Verdict { get; } = Enum.IsDefined(Verdict)
        ? Verdict
        : throw new ArgumentOutOfRangeException(nameof(Verdict), "Benchmark convergence verdict must be a known enum value.");

    public IReadOnlyList<BenchmarkConvergenceReason> Reasons { get; } = Reasons is { Count: > 0 }
        ? Reasons
        : throw new ArgumentException("Benchmark convergence assessment must contain at least one reason.", nameof(Reasons));

    public IReadOnlyList<BenchmarkConvergenceAngleDiagnostic> Angles { get; } = Angles is { Count: > 0 }
        ? Angles
        : throw new ArgumentException("Benchmark convergence assessment must contain at least one angle diagnostic.", nameof(Angles));

    public IReadOnlyList<BenchmarkConvergenceMetricSummary> Metrics { get; } = Metrics is { Count: 4 }
        ? Metrics
        : throw new ArgumentException("Benchmark convergence assessment must contain the four tracked metric summaries.", nameof(Metrics));

    public bool AllLevelsSetupAccepted { get; } = AllLevelsSetupAccepted;

    public static BenchmarkConvergenceAssessment Create(
        BenchmarkConvergenceStudyDefinition study,
        IReadOnlyList<BenchmarkConvergenceLevelResult> levels)
    {
        ArgumentNullException.ThrowIfNull(study);
        ArgumentNullException.ThrowIfNull(levels);

        var orderedLevels = levels
            .OrderBy(level => level.Definition.RefinementRank)
            .ToArray();

        var angleDiagnostics = study.AnglesOfAttackDegrees
            .Select((angle, angleIndex) => AssessAngle(study, orderedLevels, angleIndex, angle))
            .ToArray();
        var metricSummaries = Enum.GetValues<BenchmarkConvergenceMetricKind>()
            .Select(metric => SummarizeMetric(metric, angleDiagnostics))
            .ToArray();
        var reasons = angleDiagnostics
            .SelectMany(angle => angle.Reasons)
            .Distinct()
            .ToArray();
        var verdict = AggregateVerdict(angleDiagnostics.Select(angle => angle.Verdict));

        if (verdict == BenchmarkConvergenceVerdict.Ready)
        {
            reasons =
            [
                new BenchmarkConvergenceReason(
                    BenchmarkConvergenceReasonCode.ReadyCandidate,
                    BenchmarkConvergenceVerdict.Ready,
                    $"Study '{study.CaseId}' is a candidate for later promotion, but Phase 9 readiness does not itself promote the benchmark to Blocking.")
            ];
        }

        return new BenchmarkConvergenceAssessment(
            verdict,
            reasons,
            angleDiagnostics,
            metricSummaries,
            orderedLevels.All(level => level.CaseResult.SetupAccepted));
    }

    private static BenchmarkConvergenceAngleDiagnostic AssessAngle(
        BenchmarkConvergenceStudyDefinition study,
        IReadOnlyList<BenchmarkConvergenceLevelResult> orderedLevels,
        int angleIndex,
        double angle)
    {
        var reasons = new List<BenchmarkConvergenceReason>();
        var levelStatuses = new List<BenchmarkConvergenceLevelStatus>(orderedLevels.Count);
        var pointReviews = new List<(BenchmarkConvergenceLevelResult Level, BenchmarkPointReview Point)>(orderedLevels.Count);

        foreach (var level in orderedLevels)
        {
            if (!level.CaseResult.SetupAccepted)
            {
                reasons.Add(new BenchmarkConvergenceReason(
                    BenchmarkConvergenceReasonCode.SetupFailure,
                    BenchmarkConvergenceVerdict.Failed,
                    $"Level '{level.LevelId}' did not complete setup, so alpha={angle:G} has no valid convergence evidence."));
                continue;
            }

            if (level.Points.Count <= angleIndex)
            {
                reasons.Add(new BenchmarkConvergenceReason(
                    BenchmarkConvergenceReasonCode.MissingPointData,
                    BenchmarkConvergenceVerdict.Failed,
                    $"Level '{level.LevelId}' is missing point data for alpha={angle:G}."));
                continue;
            }

            var point = level.Points[angleIndex];
            levelStatuses.Add(new BenchmarkConvergenceLevelStatus(level.LevelId, point.ActualStatus, point.Status));
            pointReviews.Add((level, point));
        }

        var runtimeStatusStable =
            levelStatuses.Count == orderedLevels.Count
            && levelStatuses.Select(status => status.Status).Distinct().Count() == 1;
        BenchmarkObservedStatus? stableRuntimeStatus = runtimeStatusStable
            ? levelStatuses[0].Status
            : null;

        if (levelStatuses.Count == orderedLevels.Count && !runtimeStatusStable)
        {
            reasons.Add(new BenchmarkConvergenceReason(
                BenchmarkConvergenceReasonCode.RuntimeStatusDrift,
                BenchmarkConvergenceVerdict.Failed,
                $"Runtime terminal status drifted across the four-level family at alpha={angle:G}."));
        }
        else if (runtimeStatusStable && stableRuntimeStatus != BenchmarkObservedStatus.Converged)
        {
            reasons.Add(new BenchmarkConvergenceReason(
                BenchmarkConvergenceReasonCode.RuntimeStatusNotConverged,
                BenchmarkConvergenceVerdict.Inconclusive,
                $"Alpha={angle:G} stayed runtime-stable, but every level terminated as {stableRuntimeStatus} instead of Converged."));
        }

        var metricDiagnostics = Enum.GetValues<BenchmarkConvergenceMetricKind>()
            .Select(metric => AssessMetric(angle, metric, orderedLevels, pointReviews.Select(pair => pair.Point).ToArray(), study.BenchmarkCase.Tolerances))
            .ToArray();
        reasons.AddRange(metricDiagnostics.SelectMany(metric => metric.Reasons));

        var verdict = AggregateVerdict(
            metricDiagnostics.Select(metric => metric.Verdict)
                .Concat(reasons.Select(reason => reason.Impact)));

        return new BenchmarkConvergenceAngleDiagnostic(
            angle,
            verdict,
            reasons.Count == 0
                ? []
                : reasons.Distinct().ToArray(),
            levelStatuses,
            stableRuntimeStatus,
            runtimeStatusStable,
            metricDiagnostics);
    }

    private static BenchmarkConvergenceMetricDiagnostic AssessMetric(
        double angle,
        BenchmarkConvergenceMetricKind metric,
        IReadOnlyList<BenchmarkConvergenceLevelResult> orderedLevels,
        IReadOnlyList<BenchmarkPointReview> pointReviews,
        BenchmarkMetricTolerances tolerances)
    {
        var levelValues = new List<BenchmarkConvergenceLevelMetricValue>(orderedLevels.Count);
        var reasons = new List<BenchmarkConvergenceReason>();
        var values = new double[orderedLevels.Count];
        var allEvaluated = true;

        for (var index = 0; index < orderedLevels.Count; index++)
        {
            if (index >= pointReviews.Count)
            {
                levelValues.Add(new BenchmarkConvergenceLevelMetricValue(orderedLevels[index].LevelId, null, Evaluated: false));
                allEvaluated = false;
                continue;
            }

            var metricReview = SelectMetric(pointReviews[index], metric);
            if (!metricReview.Evaluated || metricReview.RuntimeValue is null)
            {
                levelValues.Add(new BenchmarkConvergenceLevelMetricValue(orderedLevels[index].LevelId, null, Evaluated: false));
                allEvaluated = false;
                continue;
            }

            values[index] = metricReview.RuntimeValue.Value;
            levelValues.Add(new BenchmarkConvergenceLevelMetricValue(orderedLevels[index].LevelId, values[index], Evaluated: true));
        }

        var allowedAbsoluteError = SelectAllowedAbsoluteError(metric, tolerances);
        double? coarseToMedium = null;
        double? mediumToFine = null;
        double? fineToExtraFine = null;
        double? fineToPreviousRatio = null;
        double? fineToToleranceRatio = null;
        var stepDeltasNonIncreasing = false;
        var fineDeltaWithinReadyThreshold = false;

        if (!allEvaluated)
        {
            reasons.Add(new BenchmarkConvergenceReason(
                BenchmarkConvergenceReasonCode.MetricNotEvaluated,
                BenchmarkConvergenceVerdict.Failed,
                $"{metric} at alpha={angle:G} is not evaluable across all four levels."));
        }
        else
        {
            coarseToMedium = Math.Abs(values[1] - values[0]);
            mediumToFine = Math.Abs(values[2] - values[1]);
            fineToExtraFine = Math.Abs(values[3] - values[2]);
            fineToPreviousRatio = mediumToFine <= Epsilon
                ? 0.0
                : fineToExtraFine / mediumToFine;
            fineToToleranceRatio = allowedAbsoluteError <= Epsilon
                ? fineToExtraFine <= Epsilon
                    ? 0.0
                    : double.PositiveInfinity
                : fineToExtraFine / allowedAbsoluteError;
            stepDeltasNonIncreasing = fineToExtraFine <= mediumToFine + Epsilon;
            fineDeltaWithinReadyThreshold = fineToToleranceRatio <= FineDeltaReadyToleranceRatio + Epsilon;

            if (!stepDeltasNonIncreasing && !fineDeltaWithinReadyThreshold)
            {
                reasons.Add(new BenchmarkConvergenceReason(
                    BenchmarkConvergenceReasonCode.MetricTrendNotTightening,
                    BenchmarkConvergenceVerdict.Inconclusive,
                    $"{metric} at alpha={angle:G} reversed trend across the four-level family and still changed too much between the fine and extra-fine levels."));
            }

            if (!fineDeltaWithinReadyThreshold)
            {
                reasons.Add(new BenchmarkConvergenceReason(
                    BenchmarkConvergenceReasonCode.FineGridChangeTooLarge,
                    BenchmarkConvergenceVerdict.Inconclusive,
                    $"{metric} at alpha={angle:G} still changed too much between the fine and extra-fine levels."));
            }
        }

        var verdict = reasons.Count == 0
            ? BenchmarkConvergenceVerdict.Ready
            : AggregateVerdict(reasons.Select(reason => reason.Impact));

        return new BenchmarkConvergenceMetricDiagnostic(
            metric,
            angle,
            verdict,
            reasons,
            allowedAbsoluteError,
            levelValues,
            coarseToMedium,
            mediumToFine,
            fineToExtraFine,
            fineToPreviousRatio,
            fineToToleranceRatio,
            stepDeltasNonIncreasing,
            fineDeltaWithinReadyThreshold);
    }

    private static BenchmarkConvergenceMetricSummary SummarizeMetric(
        BenchmarkConvergenceMetricKind metric,
        IReadOnlyList<BenchmarkConvergenceAngleDiagnostic> angleDiagnostics)
    {
        var diagnostics = angleDiagnostics
            .Select(angle => angle.Metrics.Single(candidate => candidate.Metric == metric))
            .ToArray();

        return new BenchmarkConvergenceMetricSummary(
            metric,
            AggregateVerdict(diagnostics.Select(diagnostic => diagnostic.Verdict)),
            diagnostics.Count(diagnostic => diagnostic.Verdict == BenchmarkConvergenceVerdict.Ready),
            diagnostics.Count(diagnostic => diagnostic.Verdict == BenchmarkConvergenceVerdict.Inconclusive),
            diagnostics.Count(diagnostic => diagnostic.Verdict == BenchmarkConvergenceVerdict.Failed),
            diagnostics
                .Where(diagnostic => diagnostic.FineDeltaToToleranceRatio is not null && double.IsFinite(diagnostic.FineDeltaToToleranceRatio.Value))
                .Select(diagnostic => diagnostic.FineDeltaToToleranceRatio)
                .DefaultIfEmpty(null)
                .Max(),
            diagnostics
                .Where(diagnostic => diagnostic.Verdict != BenchmarkConvergenceVerdict.Ready)
                .Select(diagnostic => diagnostic.AngleOfAttackDegrees)
                .ToArray());
    }

    private static BenchmarkMetricReview SelectMetric(BenchmarkPointReview pointReview, BenchmarkConvergenceMetricKind metric)
    {
        return metric switch
        {
            BenchmarkConvergenceMetricKind.Lift => pointReview.Lift,
            BenchmarkConvergenceMetricKind.Drag => pointReview.Drag,
            BenchmarkConvergenceMetricKind.Cx => pointReview.Cx,
            BenchmarkConvergenceMetricKind.Cy => pointReview.Cy,
            _ => throw new NotSupportedException($"Unsupported benchmark convergence metric '{metric}'."),
        };
    }

    private static double SelectAllowedAbsoluteError(BenchmarkConvergenceMetricKind metric, BenchmarkMetricTolerances tolerances)
    {
        return metric switch
        {
            BenchmarkConvergenceMetricKind.Lift => tolerances.LiftAbs,
            BenchmarkConvergenceMetricKind.Drag => tolerances.DragAbs,
            BenchmarkConvergenceMetricKind.Cx => tolerances.CxAbs,
            BenchmarkConvergenceMetricKind.Cy => tolerances.CyAbs,
            _ => throw new NotSupportedException($"Unsupported benchmark convergence metric '{metric}'."),
        };
    }

    private static BenchmarkConvergenceVerdict AggregateVerdict(IEnumerable<BenchmarkConvergenceVerdict> verdicts)
    {
        return verdicts.Aggregate(BenchmarkConvergenceVerdict.Ready, static (current, next) =>
            Severity(next) > Severity(current)
                ? next
                : current);
    }

    private static int Severity(BenchmarkConvergenceVerdict verdict)
    {
        return verdict switch
        {
            BenchmarkConvergenceVerdict.Ready => 0,
            BenchmarkConvergenceVerdict.Inconclusive => 1,
            BenchmarkConvergenceVerdict.Failed => 2,
            _ => throw new NotSupportedException($"Unsupported benchmark convergence verdict '{verdict}'."),
        };
    }
}
