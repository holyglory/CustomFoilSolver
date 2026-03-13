namespace CustomFoilSolver.Benchmarks;

public enum BenchmarkGateMode
{
    Blocking,
    ReportOnly,
}

public enum BenchmarkGateReasonCode
{
    BlockingCriteriaSatisfied,
    AwaitingConvergenceEvidence,
    AwaitingSolverFidelity,
    AwaitingPaired,
    PublicReferenceDrift,
}

public sealed record BenchmarkGatePolicy(
    BenchmarkGateMode Mode,
    BenchmarkGateReasonCode ReasonCode,
    string Reason)
{
    public BenchmarkGateMode Mode { get; } = Enum.IsDefined(Mode)
        ? Mode
        : throw new ArgumentOutOfRangeException(nameof(Mode), "Benchmark gate mode must be a known enum value.");

    public BenchmarkGateReasonCode ReasonCode { get; } = Enum.IsDefined(ReasonCode)
        ? ReasonCode
        : throw new ArgumentOutOfRangeException(nameof(ReasonCode), "Benchmark gate reason code must be a known enum value.");

    public string Reason { get; } = string.IsNullOrWhiteSpace(Reason)
        ? throw new ArgumentException("Benchmark gate reason is required.", nameof(Reason))
        : Reason;

    public bool BlocksAutomation => Mode == BenchmarkGateMode.Blocking;

    public bool RequiresConvergenceEvidence => Mode == BenchmarkGateMode.Blocking;
}
