namespace CustomFoilSolver.Benchmarks;

public sealed record BlockingBenchmarkCaseResult(
    string CaseId,
    BenchmarkGateMode GateMode,
    BenchmarkCaseRunResult? RunResult,
    BlockingBenchmarkFailureKind? FailureKind,
    string Detail)
{
    public string CaseId { get; } = string.IsNullOrWhiteSpace(CaseId)
        ? throw new ArgumentException("Blocking benchmark case id is required.", nameof(CaseId))
        : CaseId;

    public BenchmarkGateMode GateMode { get; } = Enum.IsDefined(GateMode)
        ? GateMode
        : throw new ArgumentOutOfRangeException(nameof(GateMode), "Blocking benchmark gate mode must be a known enum value.");

    public BenchmarkCaseRunResult? RunResult { get; } = RunResult;

    public BlockingBenchmarkFailureKind? FailureKind { get; } = FailureKind is null || Enum.IsDefined(FailureKind.Value)
        ? FailureKind
        : throw new ArgumentOutOfRangeException(nameof(FailureKind), "Blocking benchmark failure kind must be a known enum value.");

    public string Detail { get; } = string.IsNullOrWhiteSpace(Detail)
        ? throw new ArgumentException("Blocking benchmark case detail is required.", nameof(Detail))
        : Detail;

    public bool Executed => RunResult is not null;

    public bool Passed => RunResult?.Passed == true && FailureKind is null;

    public bool Failed => FailureKind is not null;
}

public sealed record BlockingBenchmarkSuiteResult(
    IReadOnlyList<BlockingBenchmarkCaseResult> Cases,
    bool Passed,
    BlockingBenchmarkFailureKind? FailureKind)
{
    public IReadOnlyList<BlockingBenchmarkCaseResult> Cases { get; } = Cases is { Count: > 0 }
        ? Cases
        : throw new ArgumentException("Blocking benchmark suite results must contain at least one case.", nameof(Cases));

    public bool Passed { get; } = Passed;

    public BlockingBenchmarkFailureKind? FailureKind { get; } = FailureKind is null || Enum.IsDefined(FailureKind.Value)
        ? FailureKind
        : throw new ArgumentOutOfRangeException(nameof(FailureKind), "Blocking benchmark failure kind must be a known enum value.");

    public BlockingBenchmarkCaseResult? FailedCase => Cases.FirstOrDefault(candidate => candidate.Failed);

    public bool StoppedOnFailure => FailedCase is not null && Cases.Count < 2;
}
