using CustomFoilSolver.Contracts;
using CustomFoilSolver.Numerics.Results;

namespace CustomFoilSolver.Benchmarks;

public enum BenchmarkPointReviewStatus
{
    Passed,
    RuntimeStatusProblem,
    ToleranceExceeded,
}

public enum BenchmarkObservedStatus
{
    GeometryRejected,
    MeshRejected,
    CaseRejected,
    Converged,
    Stalled,
    Diverged,
    IterationLimitReached,
}

public sealed record BenchmarkMetricReview(
    double ReferenceValue,
    double AllowedAbsoluteError,
    double? RuntimeValue,
    double? AbsoluteError,
    double? RemainingMargin,
    bool Evaluated,
    bool Exceeded)
{
    public double ReferenceValue { get; } = double.IsFinite(ReferenceValue)
        ? ReferenceValue
        : throw new ArgumentOutOfRangeException(nameof(ReferenceValue), "Benchmark reference value must be finite.");

    public double AllowedAbsoluteError { get; } = AllowedAbsoluteError >= 0.0 && double.IsFinite(AllowedAbsoluteError)
        ? AllowedAbsoluteError
        : throw new ArgumentOutOfRangeException(nameof(AllowedAbsoluteError), "Allowed absolute error must be finite and zero or greater.");

    public double? RuntimeValue { get; } = RuntimeValue switch
    {
        null when Evaluated => throw new ArgumentException("Runtime value is required when the metric review is evaluated.", nameof(RuntimeValue)),
        null => null,
        _ when !double.IsFinite(RuntimeValue.Value) => throw new ArgumentOutOfRangeException(nameof(RuntimeValue), "Runtime value must be finite when present."),
        _ => RuntimeValue,
    };

    public double? AbsoluteError { get; } = AbsoluteError switch
    {
        null when Evaluated => throw new ArgumentException("Absolute error is required when the metric review is evaluated.", nameof(AbsoluteError)),
        null => null,
        < 0.0 => throw new ArgumentOutOfRangeException(nameof(AbsoluteError), "Absolute error must be zero or greater when present."),
        _ when !double.IsFinite(AbsoluteError.Value) => throw new ArgumentOutOfRangeException(nameof(AbsoluteError), "Absolute error must be finite when present."),
        _ => AbsoluteError,
    };

    public double? RemainingMargin { get; } = RemainingMargin switch
    {
        null when Evaluated => throw new ArgumentException("Remaining margin is required when the metric review is evaluated.", nameof(RemainingMargin)),
        null => null,
        _ when !double.IsFinite(RemainingMargin.Value) => throw new ArgumentOutOfRangeException(nameof(RemainingMargin), "Remaining margin must be finite when present."),
        _ => RemainingMargin,
    };

    public bool Evaluated { get; } = Evaluated;

    public bool Exceeded { get; } = Evaluated
        ? Exceeded
        : Exceeded
            ? throw new ArgumentException("Non-evaluated metric reviews cannot exceed tolerance.", nameof(Exceeded))
            : false;

    public bool Passed => Evaluated && !Exceeded;
}

public sealed record BenchmarkPointReview(
    BenchmarkReferencePoint Reference,
    BenchmarkResolvedConditions Conditions,
    BenchmarkPointReviewStatus Status,
    string StatusDetail,
    BenchmarkObservedStatus ActualStatus,
    SingleCaseSolveResult Result,
    SingleRunOutcome? Outcome,
    SingleRunResult? ComparisonOutputs,
    BenchmarkMetricReview Lift,
    BenchmarkMetricReview Drag,
    BenchmarkMetricReview Cx,
    BenchmarkMetricReview Cy)
{
    public BenchmarkReferencePoint Reference { get; } = Reference ?? throw new ArgumentNullException(nameof(Reference));

    public BenchmarkResolvedConditions Conditions { get; } = Conditions ?? throw new ArgumentNullException(nameof(Conditions));

    public BenchmarkPointReviewStatus Status { get; } = Enum.IsDefined(Status)
        ? Status
        : throw new ArgumentOutOfRangeException(nameof(Status), "Benchmark point review status must be a known enum value.");

    public string StatusDetail { get; } = string.IsNullOrWhiteSpace(StatusDetail)
        ? throw new ArgumentException("Benchmark point status detail is required.", nameof(StatusDetail))
        : StatusDetail;

    public BenchmarkObservedStatus ActualStatus { get; } = Enum.IsDefined(ActualStatus)
        ? ActualStatus
        : throw new ArgumentOutOfRangeException(nameof(ActualStatus), "Benchmark observed status must be a known enum value.");

    public SingleCaseSolveResult Result { get; } = Result ?? throw new ArgumentNullException(nameof(Result));

    public SingleRunOutcome? Outcome { get; } = Result is SingleCaseSolveResult.Completed
        ? Outcome ?? throw new ArgumentNullException(nameof(Outcome), "Completed benchmark reviews must keep runtime outcome detail.")
        : Outcome;

    public SingleRunResult? ComparisonOutputs { get; } = ComparisonOutputs;

    public BenchmarkMetricReview Lift { get; } = Lift ?? throw new ArgumentNullException(nameof(Lift));

    public BenchmarkMetricReview Drag { get; } = Drag ?? throw new ArgumentNullException(nameof(Drag));

    public BenchmarkMetricReview Cx { get; } = Cx ?? throw new ArgumentNullException(nameof(Cx));

    public BenchmarkMetricReview Cy { get; } = Cy ?? throw new ArgumentNullException(nameof(Cy));

    public double AngleOfAttackDegrees => Reference.AngleOfAttackDegrees;

    public SolveTerminalStatus ExpectedRuntimeStatus => Reference.ExpectedRuntimeStatus;

    public bool Passed => Status == BenchmarkPointReviewStatus.Passed;
}
