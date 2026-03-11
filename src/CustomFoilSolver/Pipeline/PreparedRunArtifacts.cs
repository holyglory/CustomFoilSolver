using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Mesh;

namespace CustomFoilSolver.Pipeline;

internal sealed record PreparedRunArtifacts(
    GeometryImportResult Geometry,
    MeshGenerationResult Mesh,
    SimulationCasePreflightResult Preflight,
    TurbulentRunRequest RunRequest,
    ControlVolumeMesh Topology)
{
    public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));

    public MeshGenerationResult Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));

    public SimulationCasePreflightResult Preflight { get; } = Preflight ?? throw new ArgumentNullException(nameof(Preflight));

    public TurbulentRunRequest RunRequest { get; } = RunRequest ?? throw new ArgumentNullException(nameof(RunRequest));

    public ControlVolumeMesh Topology { get; } = Topology ?? throw new ArgumentNullException(nameof(Topology));
}
