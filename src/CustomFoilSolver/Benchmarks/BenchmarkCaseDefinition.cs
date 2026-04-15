using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Solvers;

namespace CustomFoilSolver.Benchmarks;

public enum BenchmarkSourceKind
{
    WindTunnel,
    XFoil,
}

public sealed record BenchmarkSource(
    BenchmarkSourceKind Kind,
    string SourceId,
    string Citation,
    string SourceUrl,
    string Notes)
{
    public BenchmarkSourceKind Kind { get; } = Enum.IsDefined(Kind)
        ? Kind
        : throw new ArgumentOutOfRangeException(nameof(Kind), "Benchmark source kind must be a known enum value.");

    public string SourceId { get; } = string.IsNullOrWhiteSpace(SourceId)
        ? throw new ArgumentException("Benchmark source id is required.", nameof(SourceId))
        : SourceId;

    public string Citation { get; } = string.IsNullOrWhiteSpace(Citation)
        ? throw new ArgumentException("Benchmark citation is required.", nameof(Citation))
        : Citation;

    public string SourceUrl { get; } = string.IsNullOrWhiteSpace(SourceUrl)
        ? throw new ArgumentException("Benchmark source URL is required.", nameof(SourceUrl))
        : SourceUrl;

    public string Notes { get; } = string.IsNullOrWhiteSpace(Notes)
        ? throw new ArgumentException("Benchmark source notes are required.", nameof(Notes))
        : Notes;
}

public sealed record BenchmarkSolverTuning(
    double? RelaxationFactor = null,
    int WarmStartIterations = 3,
    TurbulentTerminationCriteria? TerminationCriteria = null,
    RansNumericalControls? NumericalControls = null)
{
    public static BenchmarkSolverTuning Default { get; } = new();

    public double? RelaxationFactor { get; } = RelaxationFactor is null || (RelaxationFactor > 0.0
        && RelaxationFactor <= 1.0
        && double.IsFinite(RelaxationFactor.Value))
        ? RelaxationFactor
        : throw new ArgumentOutOfRangeException(nameof(RelaxationFactor), "Relaxation factor must be finite and in (0, 1].");

    public int WarmStartIterations { get; } = WarmStartIterations >= 0
        ? WarmStartIterations
        : throw new ArgumentOutOfRangeException(nameof(WarmStartIterations), "Warm-start iterations must be zero or greater.");

    public TurbulentTerminationCriteria? TerminationCriteria { get; } = TerminationCriteria;

    public RansNumericalControls NumericalControls { get; } = NumericalControls ?? RansNumericalControls.Default;

    public TurbulentFlowSolverOptions CreateOptions(int iterationCount)
    {
        return new TurbulentFlowSolverOptions(
            iterationCount,
            RelaxationFactor,
            WarmStartIterations,
            TerminationCriteria,
            NumericalControls);
    }
}

public sealed record BenchmarkCandidateTuning(
    MeshGenerationOverrides? MeshOverrides = null,
    MeshOperatingPointHint? MeshOperatingPointHint = null,
    BenchmarkSolverTuning? Solver = null,
    string? Notes = null)
{
    public static BenchmarkCandidateTuning Default { get; } = new();

    public MeshGenerationOverrides? MeshOverrides { get; } = MeshOverrides;

    public MeshOperatingPointHint? MeshOperatingPointHint { get; } = MeshOperatingPointHint;

    public BenchmarkSolverTuning Solver { get; } = Solver ?? BenchmarkSolverTuning.Default;

    public string? Notes { get; } = string.IsNullOrWhiteSpace(Notes)
        ? null
        : Notes;
}

public sealed record BenchmarkCaseDefinition(
    string CaseId,
    string DisplayName,
    string GeometryCase,
    MeshGenerationPreset MeshPreset,
    WorkingMediumPreset MediumPreset,
    TurbulenceModelKind ModelKind,
    string ReferenceDataPath,
    BenchmarkSource ReferenceSource,
    BenchmarkConditionMapping ConditionMapping,
    IReadOnlyList<double> AnglesOfAttackDegrees,
    int IterationCap,
    BenchmarkCandidateTuning? CandidateTuning,
    BenchmarkGatePolicy GatePolicy,
    BenchmarkMetricTolerances Tolerances)
{
    public string CaseId { get; } = string.IsNullOrWhiteSpace(CaseId)
        ? throw new ArgumentException("Benchmark case id is required.", nameof(CaseId))
        : CaseId;

    public string DisplayName { get; } = string.IsNullOrWhiteSpace(DisplayName)
        ? throw new ArgumentException("Benchmark display name is required.", nameof(DisplayName))
        : DisplayName;

    public string GeometryCase { get; } = string.IsNullOrWhiteSpace(GeometryCase)
        ? throw new ArgumentException("Benchmark geometry case is required.", nameof(GeometryCase))
        : GeometryCase;

    public MeshGenerationPreset MeshPreset { get; } = Enum.IsDefined(MeshPreset)
        ? MeshPreset
        : throw new ArgumentOutOfRangeException(nameof(MeshPreset), "Mesh preset must be a known enum value.");

    public WorkingMediumPreset MediumPreset { get; } = Enum.IsDefined(MediumPreset)
        ? MediumPreset
        : throw new ArgumentOutOfRangeException(nameof(MediumPreset), "Working medium preset must be a known enum value.");

    public TurbulenceModelKind ModelKind { get; } = Enum.IsDefined(ModelKind)
        ? ModelKind
        : throw new ArgumentOutOfRangeException(nameof(ModelKind), "Turbulence model kind must be a known enum value.");

    public string ReferenceDataPath { get; } = string.IsNullOrWhiteSpace(ReferenceDataPath)
        ? throw new ArgumentException("Benchmark reference-data path is required.", nameof(ReferenceDataPath))
        : ReferenceDataPath;

    public BenchmarkSource ReferenceSource { get; } = ReferenceSource ?? throw new ArgumentNullException(nameof(ReferenceSource));

    public BenchmarkConditionMapping ConditionMapping { get; } = ConditionMapping ?? throw new ArgumentNullException(nameof(ConditionMapping));

    public IReadOnlyList<double> AnglesOfAttackDegrees { get; } = AnglesOfAttackDegrees is { Count: > 0 }
        ? AnglesOfAttackDegrees
        : throw new ArgumentException("Benchmark cases must contain at least one angle of attack.", nameof(AnglesOfAttackDegrees));

    public int IterationCap { get; } = IterationCap > 0
        ? IterationCap
        : throw new ArgumentOutOfRangeException(nameof(IterationCap), "Benchmark iteration cap must be positive.");

    public BenchmarkCandidateTuning CandidateTuning { get; } = CandidateTuning ?? BenchmarkCandidateTuning.Default;

    public BenchmarkGatePolicy GatePolicy { get; } = GatePolicy ?? throw new ArgumentNullException(nameof(GatePolicy));

    public BenchmarkMetricTolerances Tolerances { get; } = Tolerances ?? throw new ArgumentNullException(nameof(Tolerances));

    public BenchmarkGateMode GateMode => GatePolicy.Mode;

    public bool IsBlockingGate => GatePolicy.BlocksAutomation;

    public bool IsReportOnly => GatePolicy.Mode == BenchmarkGateMode.ReportOnly;
}

internal sealed record BenchmarkManifest(IReadOnlyList<BenchmarkCaseDefinition> Cases)
{
    public IReadOnlyList<BenchmarkCaseDefinition> Cases { get; } = Cases is { Count: > 0 }
        ? Cases
        : throw new ArgumentException("Benchmark manifest must contain at least one case.", nameof(Cases));
}
