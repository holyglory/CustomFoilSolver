using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Tests.TestSupport;
using CustomFoilSolver.Meshing.Domain;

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

    [Fact]
    public void FromSolverMesh_reconstructs_cell_polygons_when_face_ids_are_not_loop_ordered()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out _);
        var reference = ControlVolumeMesh.FromSolverMesh(simulationCase.Mesh);
        var shuffledMesh = new SolverMesh(
            simulationCase.Mesh.Cells
                .Select(cell => new SolverCell(
                    cell.Id,
                    cell.FaceIds.OrderByDescending(faceId => faceId).ToArray(),
                    cell.CellType))
                .ToArray(),
            simulationCase.Mesh.Faces,
            simulationCase.Mesh.Boundaries,
            simulationCase.Mesh.BodyIdentities,
            simulationCase.Mesh.Recipe);

        var reconstructed = ControlVolumeMesh.FromSolverMesh(shuffledMesh);

        Assert.Equal(reference.CellCount, reconstructed.CellCount);
        for (var cellIndex = 0; cellIndex < reference.CellCount; cellIndex++)
        {
            Assert.Equal(reference.CellArea[cellIndex], reconstructed.CellArea[cellIndex], 12);
            Assert.Equal(reference.CellCenterX[cellIndex], reconstructed.CellCenterX[cellIndex], 12);
            Assert.Equal(reference.CellCenterY[cellIndex], reconstructed.CellCenterY[cellIndex], 12);
        }
    }

    [Fact]
    public void FromSolverMesh_assigns_generated_farfield_zone_to_unclassified_open_faces()
    {
        var recipe = NumericsTestCaseFactory.CreateMinimalWallCase(out _).Mesh.Recipe;
        var solverMesh = new SolverMesh(
            Cells:
            [
                new SolverCell(0, [0, 1, 2, 3], SolverCellType.Fluid),
            ],
            Faces:
            [
                new SolverFace(0, new SolverPoint(0.0, 0.0), new SolverPoint(1.0, 0.0), 0, null, "bottom"),
                new SolverFace(1, new SolverPoint(1.0, 0.0), new SolverPoint(1.0, 1.0), 0, null, "right"),
                new SolverFace(2, new SolverPoint(1.0, 1.0), new SolverPoint(0.0, 1.0), 0, null, null),
                new SolverFace(3, new SolverPoint(0.0, 1.0), new SolverPoint(0.0, 0.0), 0, null, "left"),
            ],
            Boundaries:
            [
                new SolverBoundarySegment("bottom", SolverBoundaryType.Farfield, null, [0]),
                new SolverBoundarySegment("right", SolverBoundaryType.Farfield, null, [1]),
                new SolverBoundarySegment("left", SolverBoundaryType.Farfield, null, [3]),
            ],
            BodyIdentities: [],
            Recipe: recipe);

        var topology = ControlVolumeMesh.FromSolverMesh(solverMesh);
        var generatedZone = Assert.Single(
            topology.BoundaryZones,
            zone => zone.SegmentId == "__generated_farfield_unclassified__");

        Assert.Equal(SolverBoundaryType.Farfield, generatedZone.BoundaryType);
        Assert.Equal([2], generatedZone.FaceIndices);
        Assert.Equal(generatedZone.ZoneIndex, topology.FaceBoundaryZoneIndices[2]);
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
