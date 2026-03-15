using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Solvers;

namespace CustomFoilSolver.Contracts;

public sealed record SingleCaseFieldExportRequest(
    GeometryImportRequest Geometry,
    MeshGenerationPreset MeshPreset,
    MeshGenerationOverrides? MeshOverrides,
    MeshOperatingPointHint? MeshOperatingPointHint,
    WorkingMediumDefinition Medium,
    FreestreamDefinition Freestream,
    TurbulenceModelKind ModelKind,
    TurbulenceInitializationPolicy? Initialization,
    TurbulentFlowSolverOptions? SolverOptions,
    string OutputRoot,
    string? ExportId = null)
{
    public GeometryImportRequest Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));

    public MeshGenerationPreset MeshPreset { get; } = Enum.IsDefined(MeshPreset)
        ? MeshPreset
        : throw new ArgumentOutOfRangeException(nameof(MeshPreset), "Mesh preset must be a known enum value.");

    public MeshGenerationOverrides? MeshOverrides { get; } = MeshOverrides;

    public MeshOperatingPointHint? MeshOperatingPointHint { get; } = MeshOperatingPointHint;

    public WorkingMediumDefinition Medium { get; } = Medium ?? throw new ArgumentNullException(nameof(Medium));

    public FreestreamDefinition Freestream { get; } = Freestream ?? throw new ArgumentNullException(nameof(Freestream));

    public TurbulenceModelKind ModelKind { get; } = Enum.IsDefined(ModelKind)
        ? ModelKind
        : throw new ArgumentOutOfRangeException(nameof(ModelKind), "Turbulence model kind must be a known enum value.");

    public TurbulenceInitializationPolicy? Initialization { get; } = Initialization;

    public TurbulentFlowSolverOptions? SolverOptions { get; } = SolverOptions;

    public string OutputRoot { get; } = string.IsNullOrWhiteSpace(OutputRoot)
        ? throw new ArgumentException("Output root is required.", nameof(OutputRoot))
        : OutputRoot;

    public string? ExportId { get; } = ExportId;

    public FlowRegimeKind FlowRegime { get; init; } = FlowRegimeKind.SteadyRans;

    public TransitionModelKind TransitionModel { get; init; } = TransitionModelKind.None;
}
