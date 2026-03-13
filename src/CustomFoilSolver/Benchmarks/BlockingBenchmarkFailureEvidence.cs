namespace CustomFoilSolver.Benchmarks;

public sealed record BlockingBenchmarkFailureEvidence(
    string CaseId,
    BlockingBenchmarkFailureKind FailureKind,
    string BenchmarkFingerprint,
    string ConvergenceFingerprint,
    string OutputDirectory,
    string SummaryJsonPath,
    string SummaryMarkdownPath,
    string SummaryCsvPath,
    BenchmarkArtifacts? BenchmarkArtifacts,
    bool ReplacedPreviousFailure)
{
    public string CaseId { get; } = string.IsNullOrWhiteSpace(CaseId)
        ? throw new ArgumentException("Blocking benchmark failure case id is required.", nameof(CaseId))
        : CaseId;

    public BlockingBenchmarkFailureKind FailureKind { get; } = Enum.IsDefined(FailureKind)
        ? FailureKind
        : throw new ArgumentOutOfRangeException(nameof(FailureKind), "Blocking benchmark failure kind must be a known enum value.");

    public string BenchmarkFingerprint { get; } = string.IsNullOrWhiteSpace(BenchmarkFingerprint)
        ? throw new ArgumentException("Benchmark fingerprint is required.", nameof(BenchmarkFingerprint))
        : BenchmarkFingerprint;

    public string ConvergenceFingerprint { get; } = string.IsNullOrWhiteSpace(ConvergenceFingerprint)
        ? throw new ArgumentException("Convergence fingerprint is required.", nameof(ConvergenceFingerprint))
        : ConvergenceFingerprint;

    public string OutputDirectory { get; } = string.IsNullOrWhiteSpace(OutputDirectory)
        ? throw new ArgumentException("Output directory is required.", nameof(OutputDirectory))
        : OutputDirectory;

    public string SummaryJsonPath { get; } = string.IsNullOrWhiteSpace(SummaryJsonPath)
        ? throw new ArgumentException("Summary JSON path is required.", nameof(SummaryJsonPath))
        : SummaryJsonPath;

    public string SummaryMarkdownPath { get; } = string.IsNullOrWhiteSpace(SummaryMarkdownPath)
        ? throw new ArgumentException("Summary markdown path is required.", nameof(SummaryMarkdownPath))
        : SummaryMarkdownPath;

    public string SummaryCsvPath { get; } = string.IsNullOrWhiteSpace(SummaryCsvPath)
        ? throw new ArgumentException("Summary CSV path is required.", nameof(SummaryCsvPath))
        : SummaryCsvPath;

    public BenchmarkArtifacts? BenchmarkArtifacts { get; } = BenchmarkArtifacts;

    public bool ReplacedPreviousFailure { get; } = ReplacedPreviousFailure;
}
