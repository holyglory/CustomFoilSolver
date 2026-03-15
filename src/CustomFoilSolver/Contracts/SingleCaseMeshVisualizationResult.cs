using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;

namespace CustomFoilSolver.Contracts;

public abstract record SingleCaseMeshVisualizationResult
{
    public sealed record GeometryRejected(GeometryImportResult Geometry) : SingleCaseMeshVisualizationResult
    {
        public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));
    }

    public sealed record MeshRejected(
        GeometryImportResult Geometry,
        MeshGenerationResult Mesh,
        MeshVisualizationArtifacts? Artifacts = null,
        MeshVisualizationSummary? Summary = null) : SingleCaseMeshVisualizationResult
    {
        public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));

        public MeshGenerationResult Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));

        public MeshVisualizationArtifacts? Artifacts { get; } = Artifacts;

        public MeshVisualizationSummary? Summary { get; } = Summary;
    }

    public sealed record Completed(
        GeometryImportResult Geometry,
        MeshGenerationResult Mesh,
        MeshVisualizationArtifacts Artifacts,
        MeshVisualizationSummary Summary) : SingleCaseMeshVisualizationResult
    {
        public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));

        public MeshGenerationResult Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));

        public MeshVisualizationArtifacts Artifacts { get; } = Artifacts ?? throw new ArgumentNullException(nameof(Artifacts));

        public MeshVisualizationSummary Summary { get; } = Summary ?? throw new ArgumentNullException(nameof(Summary));
    }
}
