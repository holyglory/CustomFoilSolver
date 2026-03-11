using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Mesh;

public sealed class ControlVolumeMeshTests
{
    [Fact]
    public void FromSolverMesh_creates_deterministic_compact_topology_for_single_element_mesh()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out _);

        var first = ControlVolumeMesh.FromSolverMesh(simulationCase.Mesh);
        var second = ControlVolumeMesh.FromSolverMesh(simulationCase.Mesh);

        Assert.Equal(FormatTopology(first), FormatTopology(second));
        Assert.Equal(first.CellCount, simulationCase.Mesh.Cells.Count);
        Assert.Equal(first.FaceCount, simulationCase.Mesh.Faces.Count);
        Assert.True(first.CellArea.All(area => area > 0.0));
        Assert.True(first.FaceLength.All(length => length > 0.0));
        Assert.Contains(first.BoundaryZones, zone => zone.BodyId == "main");
    }

    [Fact]
    public void FromSolverMesh_preserves_multi_element_boundary_identity_and_compact_face_mappings()
    {
        var simulationCase = NumericsTestCaseFactory.CreateTwoBodyWallCase(out _);

        var topology = ControlVolumeMesh.FromSolverMesh(simulationCase.Mesh);

        Assert.Equal(simulationCase.Mesh.Cells.Count, topology.CellCount);
        Assert.Equal(simulationCase.Mesh.Faces.Count, topology.FaceCount);
        Assert.Equal(
            new string?[] { "flap", "main" },
            topology.BoundaryZones
                .Where(zone => zone.BodyId is not null)
                .Select(zone => zone.BodyId)
                .OrderBy(bodyId => bodyId, StringComparer.Ordinal)
                .ToArray());

        foreach (var zone in topology.BoundaryZones)
        {
            foreach (var faceIndex in zone.FaceIndices)
            {
                Assert.Equal(zone.ZoneIndex, topology.FaceBoundaryZoneIndices[faceIndex]);
            }
        }
    }

    private static string FormatTopology(ControlVolumeMesh mesh)
    {
        return string.Join(
            "||",
            Enumerable.Range(0, mesh.CellCount).Select(index => string.Join(
                    ":",
                    mesh.OriginalCellIds[index],
                    mesh.CellTypes[index],
                    mesh.CellArea[index].ToString("G17"),
                    mesh.CellCenterX[index].ToString("G17"),
                    mesh.CellCenterY[index].ToString("G17"),
                    string.Join(",", mesh.GetCellFaces(index).ToArray())))
                .Concat(Enumerable.Range(0, mesh.FaceCount).Select(index => string.Join(
                    ":",
                    mesh.OriginalFaceIds[index],
                    mesh.FaceLeftCellIndices[index],
                    mesh.FaceRightCellIndices[index],
                    mesh.FaceBoundaryZoneIndices[index],
                    mesh.FaceCenterX[index].ToString("G17"),
                    mesh.FaceCenterY[index].ToString("G17"),
                    mesh.FaceNormalX[index].ToString("G17"),
                    mesh.FaceNormalY[index].ToString("G17"),
                    mesh.FaceLength[index].ToString("G17"))))
                .Concat(mesh.BoundaryZones.Select(zone => string.Join(
                    ":",
                    zone.ZoneIndex,
                    zone.SegmentId,
                    zone.BoundaryType,
                    zone.BodyId,
                    string.Join(",", zone.FaceIndices)))));
    }
}
