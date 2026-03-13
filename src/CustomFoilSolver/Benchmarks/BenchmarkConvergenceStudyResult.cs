using CustomFoilSolver.Numerics.Results;

namespace CustomFoilSolver.Benchmarks;

public sealed record BenchmarkConvergenceStudyResult(
    BenchmarkConvergenceStudyDefinition Study,
    IReadOnlyList<BenchmarkConvergenceLevelResult> Levels)
{
    public BenchmarkConvergenceStudyDefinition Study { get; } = Study ?? throw new ArgumentNullException(nameof(Study));

    public IReadOnlyList<BenchmarkConvergenceLevelResult> Levels { get; } = Levels is { Count: 4 }
        ? Levels
        : throw new ArgumentException("Benchmark convergence results must contain exactly four levels.", nameof(Levels));

    public string CaseId => Study.CaseId;

    public string FamilyFingerprint => Study.FamilyFingerprint;

    public BenchmarkCaseDefinition BenchmarkCase => Study.BenchmarkCase;

    public BenchmarkConvergenceAssessment Assessment { get; } = BenchmarkConvergenceAssessment.Create(Study, Levels);

    public BenchmarkConvergenceVerdict Verdict => Assessment.Verdict;

    public IReadOnlyList<BenchmarkConvergenceReason> Reasons => Assessment.Reasons;

    public IReadOnlyList<BenchmarkConvergenceAngleDiagnostic> Angles => Assessment.Angles;

    public IReadOnlyList<BenchmarkConvergenceMetricSummary> Metrics => Assessment.Metrics;
}

public sealed record BenchmarkConvergenceLevelResult(
    BenchmarkConvergenceLevelDefinition Definition,
    string FamilyFingerprint,
    string MeshFingerprint,
    int CellCount,
    BenchmarkCaseRunResult CaseResult)
{
    public BenchmarkConvergenceLevelDefinition Definition { get; } = Definition ?? throw new ArgumentNullException(nameof(Definition));

    public string FamilyFingerprint { get; } = string.IsNullOrWhiteSpace(FamilyFingerprint)
        ? throw new ArgumentException("Benchmark convergence family fingerprint is required.", nameof(FamilyFingerprint))
        : FamilyFingerprint;

    public string MeshFingerprint { get; } = string.IsNullOrWhiteSpace(MeshFingerprint)
        ? throw new ArgumentException("Benchmark convergence mesh fingerprint is required.", nameof(MeshFingerprint))
        : MeshFingerprint;

    public int CellCount { get; } = CellCount >= 0
        ? CellCount
        : throw new ArgumentOutOfRangeException(nameof(CellCount), "Benchmark convergence cell count must be zero or greater.");

    public BenchmarkCaseRunResult CaseResult { get; } = CaseResult ?? throw new ArgumentNullException(nameof(CaseResult));

    public IReadOnlyList<BenchmarkPointReview> Points => CaseResult.Points;

    public string LevelId => Definition.LevelId;

    public IReadOnlyList<BenchmarkObservedStatus> RuntimeStatuses => CaseResult.Points
        .Select(point => point.ActualStatus)
        .ToArray();

    public IReadOnlyList<SingleRunResult?> Outputs => CaseResult.Points
        .Select(point => point.ComparisonOutputs)
        .ToArray();
}
