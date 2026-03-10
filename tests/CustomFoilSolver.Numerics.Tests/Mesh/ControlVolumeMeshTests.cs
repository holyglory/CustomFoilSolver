using System.Text.Json;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Numerics.Mesh;

namespace CustomFoilSolver.Numerics.Tests.Mesh;

public sealed class ControlVolumeMeshTests
{
    [Fact]
    public void FromSolverMesh_creates_deterministic_compact_topology_for_single_element_mesh()
    {
        var solverMesh = GenerateMesh("synthetic-noisy-single", MeshGenerationPreset.SolverDefault);

        var first = ControlVolumeMesh.FromSolverMesh(solverMesh);
        var second = ControlVolumeMesh.FromSolverMesh(solverMesh);

        Assert.Equal(FormatTopology(first), FormatTopology(second));
        Assert.Equal(first.CellCount, solverMesh.Cells.Count);
        Assert.Equal(first.FaceCount, solverMesh.Faces.Count);
        Assert.True(first.CellArea.All(area => area > 0.0));
        Assert.True(first.FaceLength.All(length => length > 0.0));
        Assert.Contains(first.BoundaryZones, zone => zone.BoundaryType == SolverBoundaryType.Farfield);
        Assert.Contains(first.BoundaryZones, zone => zone.BoundaryType == SolverBoundaryType.Wall && zone.BodyId == "main");
    }

    [Fact]
    public void FromSolverMesh_preserves_multi_element_boundary_identity_and_compact_face_mappings()
    {
        var solverMesh = GenerateMesh("synthetic-two-element", MeshGenerationPreset.HighLiftGapAware);

        var topology = ControlVolumeMesh.FromSolverMesh(solverMesh);

        Assert.Equal(solverMesh.Cells.Count, topology.CellCount);
        Assert.Equal(solverMesh.Faces.Count, topology.FaceCount);
        Assert.Equal(
            new string?[] { "flap", "main" },
            topology.BoundaryZones
                .Where(zone => zone.BoundaryType == SolverBoundaryType.Wall)
                .Select(zone => zone.BodyId)
                .OrderBy(bodyId => bodyId, StringComparer.Ordinal)
                .ToArray());
        Assert.True(topology.FaceBoundaryZoneIndices.Count(index => index >= 0) > 0);

        foreach (var zone in topology.BoundaryZones)
        {
            foreach (var faceIndex in zone.FaceIndices)
            {
                Assert.Equal(zone.ZoneIndex, topology.FaceBoundaryZoneIndices[faceIndex]);
            }
        }
    }

    private static SolverMesh GenerateMesh(string caseName, MeshGenerationPreset preset)
    {
        var geometry = ImportAcceptedCase(caseName);
        var result = new SectionMesher().Generate(new MeshGenerationRequest(geometry, preset));
        Assert.True(result.Accepted);
        Assert.NotNull(result.Mesh);
        return result.Mesh!;
    }

    private static SectionGeometry ImportAcceptedCase(string caseName)
    {
        var entry = LoadManifest().Cases.Single(candidate => candidate.Name == caseName);
        var importer = new GeometryImporter(new SeligParser());
        var request = entry.Kind switch
        {
            "single-dat" => new GeometryImportRequest(
                entry.PhysicalReferenceChord,
                [new GeometryElementInput(entry.SingleElementId ?? "main", ReadFixture(entry.Path), entry.SingleElementSourceName)],
                sectionName: entry.SectionName),
            "section-json" => CreateMultiElementRequest(entry),
            _ => throw new InvalidOperationException($"Unsupported fixture kind '{entry.Kind}'."),
        };

        var result = importer.Import(request);
        Assert.True(result.Accepted);
        return result.Geometry!;
    }

    private static GeometryImportRequest CreateMultiElementRequest(RegressionCase entry)
    {
        var fixture = JsonSerializer.Deserialize<MultiElementFixture>(ReadFixture(entry.Path), JsonOptions())
            ?? throw new InvalidOperationException($"Failed to deserialize regression fixture '{entry.Path}'.");

        return new GeometryImportRequest(
            fixture.PhysicalReferenceChord,
            fixture.Elements.Select(element => new GeometryElementInput(element.ElementId, element.RawText, element.SourceName)).ToArray(),
            sectionName: fixture.SectionName);
    }

    private static RegressionManifest LoadManifest()
    {
        return JsonSerializer.Deserialize<RegressionManifest>(
            ReadFixture(Path.Combine("Geometry", "fixture-manifest.json")),
            JsonOptions()) ?? throw new InvalidOperationException("Failed to load geometry regression manifest.");
    }

    private static JsonSerializerOptions JsonOptions()
    {
        return new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        };
    }

    private static string ReadFixture(string relativePath)
    {
        return File.ReadAllText(Path.Combine(FixtureRoot(), relativePath));
    }

    private static string FixtureRoot()
    {
        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "CustomFoilSolver.Geometry.Tests",
            "Fixtures"));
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

    private sealed record RegressionManifest(RegressionCase[] Cases);

    private sealed record RegressionCase(
        string Name,
        string Kind,
        string Path,
        string SectionName,
        double PhysicalReferenceChord,
        string? SingleElementId,
        string? SingleElementSourceName);

    private sealed record MultiElementFixture(string SectionName, double PhysicalReferenceChord, FixtureElement[] Elements);

    private sealed record FixtureElement(string ElementId, string SourceName, string RawText);
}
