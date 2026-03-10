using System.Text.Json;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Operators;

namespace CustomFoilSolver.Numerics.Tests.Operators;

public sealed class FiniteVolumeOperatorTests
{
    [Fact]
    public void FlowFieldState_allocate_sizes_compact_buffers_from_topology()
    {
        var topology = CreateTopology("synthetic-noisy-single", MeshGenerationPreset.SolverDefault);

        var fields = FlowFieldState.Allocate(topology);

        Assert.Equal(topology.CellCount, fields.CellCount);
        Assert.Equal(topology.FaceCount, fields.FaceCount);
        Assert.Equal(topology.CellCount, fields.Density.Length);
        Assert.Equal(topology.CellCount, fields.MomentumX.Length);
        Assert.Equal(topology.CellCount, fields.MomentumY.Length);
        Assert.Equal(topology.CellCount, fields.TotalEnergy.Length);
        Assert.Equal(topology.CellCount, fields.MassResidual.Length);
        Assert.Equal(topology.FaceCount, fields.FaceMassFlux.Length);
    }

    [Fact]
    public void ComputeFaceMassFluxes_and_mass_residuals_leave_uniform_state_invariant()
    {
        var topology = CreateTopology("synthetic-noisy-single", MeshGenerationPreset.SolverDefault);
        var fields = FlowFieldState.Allocate(topology);
        fields.FillUniformPrimitiveState(
            density: 1.225,
            velocityX: 42.0,
            velocityY: 5.0,
            pressure: 101_325.0);

        FiniteVolumeOperators.ComputeFaceMassFluxes(topology, fields);
        var firstFluxSnapshot = fields.FaceMassFlux.ToArray();
        var zoneFluxes = new double[topology.BoundaryZoneCount];
        FiniteVolumeOperators.ComputeCellMassResiduals(topology, fields, zoneFluxes);

        Assert.Equal(firstFluxSnapshot, fields.FaceMassFlux);
        Assert.All(fields.MassResidual, residual => Assert.InRange(Math.Abs(residual), 0.0, 1.0e-9));
    }

    [Fact]
    public void ComputeCellMassResiduals_accumulates_boundary_fluxes_by_explicit_zone_index()
    {
        var topology = CreateTopology("synthetic-two-element", MeshGenerationPreset.HighLiftGapAware);
        var fields = FlowFieldState.Allocate(topology);
        fields.FillUniformPrimitiveState(
            density: 1.225,
            velocityX: 35.0,
            velocityY: 0.0,
            pressure: 101_325.0);

        FiniteVolumeOperators.ComputeFaceMassFluxes(topology, fields);
        var zoneFluxes = new double[topology.BoundaryZoneCount];
        FiniteVolumeOperators.ComputeCellMassResiduals(topology, fields, zoneFluxes);

        foreach (var zone in topology.BoundaryZones)
        {
            var expectedFlux = zone.FaceIndices.Sum(faceIndex => fields.FaceMassFlux[faceIndex]);
            Assert.Equal(expectedFlux, zoneFluxes[zone.ZoneIndex], 10);
        }
    }

    private static ControlVolumeMesh CreateTopology(string caseName, MeshGenerationPreset preset)
    {
        var geometry = ImportAcceptedCase(caseName);
        var result = new SectionMesher().Generate(new MeshGenerationRequest(geometry, preset));
        Assert.True(result.Accepted);
        Assert.NotNull(result.Mesh);
        return ControlVolumeMesh.FromSolverMesh(result.Mesh!);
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
