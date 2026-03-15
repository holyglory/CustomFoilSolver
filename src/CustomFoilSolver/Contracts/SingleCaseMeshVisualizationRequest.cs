using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;

namespace CustomFoilSolver.Contracts;

public sealed record SingleCaseMeshVisualizationRequest(
    GeometryImportRequest Geometry,
    MeshGenerationPreset MeshPreset,
    MeshGenerationOverrides? MeshOverrides,
    MeshOperatingPointHint? MeshOperatingPointHint,
    MeshVisualizationRequestOptions Visualization,
    string OutputRoot,
    string? ArtifactId = null)
{
    public GeometryImportRequest Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));

    public MeshGenerationPreset MeshPreset { get; } = Enum.IsDefined(MeshPreset)
        ? MeshPreset
        : throw new ArgumentOutOfRangeException(nameof(MeshPreset), "Mesh preset must be a known enum value.");

    public MeshGenerationOverrides? MeshOverrides { get; } = MeshOverrides;

    public MeshOperatingPointHint? MeshOperatingPointHint { get; } = MeshOperatingPointHint;

    public MeshVisualizationRequestOptions Visualization { get; } = Visualization ?? throw new ArgumentNullException(nameof(Visualization));

    public string OutputRoot { get; } = string.IsNullOrWhiteSpace(OutputRoot)
        ? throw new ArgumentException("Output root is required.", nameof(OutputRoot))
        : OutputRoot;

    public string? ArtifactId { get; } = ArtifactId;
}
