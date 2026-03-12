using CustomFoilSolver.Contracts;

namespace CustomFoilSolver.Benchmarks;

public sealed record BenchmarkCaseRunResult(
    BenchmarkCaseDefinition BenchmarkCase,
    BenchmarkReferenceData ReferenceData,
    BenchmarkResolvedConditions Conditions,
    IReadOnlyList<BenchmarkPointReview> Points,
    SingleCaseSolveResult? SetupFailure = null)
{
    public BenchmarkCaseDefinition BenchmarkCase { get; } = BenchmarkCase ?? throw new ArgumentNullException(nameof(BenchmarkCase));

    public BenchmarkReferenceData ReferenceData { get; } = ReferenceData ?? throw new ArgumentNullException(nameof(ReferenceData));

    public BenchmarkResolvedConditions Conditions { get; } = Conditions ?? throw new ArgumentNullException(nameof(Conditions));

    public IReadOnlyList<BenchmarkPointReview> Points { get; } = Points switch
    {
        null => throw new ArgumentNullException(nameof(Points)),
        { Count: 0 } when SetupFailure is null => throw new ArgumentException(
            "Benchmark run results must contain at least one point when setup succeeded.",
            nameof(Points)),
        { Count: > 0 } when SetupFailure is not null => throw new ArgumentException(
            "Benchmark setup failures cannot coexist with point reviews.",
            nameof(Points)),
        _ => Points,
    };

    public SingleCaseSolveResult? SetupFailure { get; } = SetupFailure;

    public BenchmarkGatePolicy GatePolicy => BenchmarkCase.GatePolicy;

    public BenchmarkGateMode GateMode => BenchmarkCase.GateMode;

    public bool BlocksAutomation => BenchmarkCase.IsBlockingGate;

    public bool SetupAccepted => SetupFailure is null;

    public bool Passed => SetupFailure is null && Points.All(point => point.Passed);

    public int FailedPointCount => Points.Count(point => !point.Passed);

    public int RuntimeStatusProblemCount => Points.Count(point => point.Status == BenchmarkPointReviewStatus.RuntimeStatusProblem);

    public int ToleranceExceededPointCount => Points.Count(point => point.Status == BenchmarkPointReviewStatus.ToleranceExceeded);
}
