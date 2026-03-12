using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Mesh;

namespace CustomFoilSolver.Pipeline;

internal sealed record PreparedRunArtifacts(
    GeometryImportResult Geometry,
    MeshGenerationResult Mesh,
    ControlVolumeMesh Topology)
{
    public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));

    public MeshGenerationResult Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));

    public ControlVolumeMesh Topology { get; } = Topology ?? throw new ArgumentNullException(nameof(Topology));
}
