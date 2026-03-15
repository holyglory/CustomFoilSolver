using CustomFoilSolver.Contracts;

namespace CustomFoilSolver.Benchmarks;

public sealed record BenchmarkVisualizationArtifacts(
    string CaseId,
    string DisplayName,
    string OutputDirectory,
    string JsonSummaryPath,
    string MarkdownReportPath,
    MeshVisualizationArtifacts MeshArtifacts,
    bool ReviewPassed,
    int ReviewFailedPointCount,
    IReadOnlyList<BenchmarkVisualizationPointArtifacts> Points)
{
    public string CaseId { get; } = string.IsNullOrWhiteSpace(CaseId)
        ? throw new ArgumentException("Benchmark case id is required.", nameof(CaseId))
        : CaseId;

    public string DisplayName { get; } = string.IsNullOrWhiteSpace(DisplayName)
        ? throw new ArgumentException("Benchmark display name is required.", nameof(DisplayName))
        : DisplayName;

    public string OutputDirectory { get; } = ValidatePath(OutputDirectory, nameof(OutputDirectory));

    public string JsonSummaryPath { get; } = ValidatePath(JsonSummaryPath, nameof(JsonSummaryPath));

    public string MarkdownReportPath { get; } = ValidatePath(MarkdownReportPath, nameof(MarkdownReportPath));

    public MeshVisualizationArtifacts MeshArtifacts { get; } = MeshArtifacts ?? throw new ArgumentNullException(nameof(MeshArtifacts));

    public bool ReviewPassed { get; } = ReviewPassed;

    public int ReviewFailedPointCount { get; } = ReviewFailedPointCount >= 0
        ? ReviewFailedPointCount
        : throw new ArgumentOutOfRangeException(nameof(ReviewFailedPointCount), "Review failed point count must be zero or greater.");

    public IReadOnlyList<BenchmarkVisualizationPointArtifacts> Points { get; } = Points is { Count: > 0 }
        ? Points
        : throw new ArgumentException("At least one benchmark visualization point artifact is required.", nameof(Points));

    private static string ValidatePath(string value, string paramName)
    {
        return string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Artifact path is required.", paramName)
            : value;
    }
}

public sealed record BenchmarkVisualizationPointArtifacts(
    double AngleOfAttackDegrees,
    BenchmarkPointReviewStatus Status,
    BenchmarkObservedStatus ActualStatus,
    VisualizationRealizedQuality Quality,
    VisualizationArtifacts Artifacts)
{
    public double AngleOfAttackDegrees { get; } = double.IsFinite(AngleOfAttackDegrees)
        ? AngleOfAttackDegrees
        : throw new ArgumentOutOfRangeException(nameof(AngleOfAttackDegrees), "Angle of attack must be finite.");

    public BenchmarkPointReviewStatus Status { get; } = Enum.IsDefined(Status)
        ? Status
        : throw new ArgumentOutOfRangeException(nameof(Status), "Benchmark point review status must be a known enum value.");

    public BenchmarkObservedStatus ActualStatus { get; } = Enum.IsDefined(ActualStatus)
        ? ActualStatus
        : throw new ArgumentOutOfRangeException(nameof(ActualStatus), "Benchmark observed status must be a known enum value.");

    public VisualizationRealizedQuality Quality { get; } = Quality ?? throw new ArgumentNullException(nameof(Quality));

    public VisualizationArtifacts Artifacts { get; } = Artifacts ?? throw new ArgumentNullException(nameof(Artifacts));
}
