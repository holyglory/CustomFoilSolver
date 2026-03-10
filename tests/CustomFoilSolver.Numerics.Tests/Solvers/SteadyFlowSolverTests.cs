using System.Text.Json;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Solvers;

namespace CustomFoilSolver.Numerics.Tests.Solvers;

public sealed class SteadyFlowSolverTests
{
    public static IEnumerable<object[]> BaselineCases()
    {
        return LoadManifest().Cases.Select(@case => new object[] { @case });
    }

    [Theory]
    [MemberData(nameof(BaselineCases))]
    public void Run_executes_manifest_cases_with_raw_history_and_expected_warnings(FlowRegressionCase entry)
    {
        var simulationCase = CreateSimulationCase(entry, out var topology);
        var solver = new SteadyFlowSolver();

        var result = solver.Run(
            simulationCase,
            topology,
            new SteadyFlowSolverOptions(entry.Iterations));

        var angleRadians = entry.AngleOfAttackDegrees * Math.PI / 180.0;
        var expectedVelocityX = entry.SpeedMetersPerSecond * Math.Cos(angleRadians);
        var expectedVelocityY = entry.SpeedMetersPerSecond * Math.Sin(angleRadians);

        Assert.Equal(Enum.Parse<OperatingEnvelopeStatus>(entry.Expected.EnvelopeStatus), simulationCase.EnvelopeAssessment.Status);
        Assert.Equal(entry.Iterations, result.IterationHistory.Count);
        Assert.Equal(Enumerable.Range(1, entry.Iterations), result.IterationHistory.Select(sample => sample.Iteration));
        Assert.Equal(entry.Expected.WarningCodes, result.Warnings.Select(warning => warning.Code).ToArray());
        Assert.Equal(entry.Expected.RestartHandlePresent, result.RestartHandle is not null);
        Assert.True(result.FreestreamBoundary.FarfieldZoneIndices.Count > 0);
        Assert.Equal(expectedVelocityX, result.FreestreamBoundary.VelocityX, 10);
        Assert.Equal(expectedVelocityY, result.FreestreamBoundary.VelocityY, 10);
        Assert.True(result.IterationHistory[0].MaximumMassResidual >= result.IterationHistory[^1].MaximumMassResidual);
        Assert.True(result.IterationHistory[0].L2MassResidual >= result.IterationHistory[^1].L2MassResidual);
        Assert.All(result.Fields.Density, density => Assert.True(double.IsFinite(density) && density > 0.0));
        Assert.All(result.IterationHistory, sample => Assert.True(double.IsFinite(sample.MaximumMassResidual)));
        foreach (var wallZone in result.Mesh.BoundaryZones.Where(zone => zone.BoundaryType == SolverBoundaryType.Wall))
        {
            foreach (var faceIndex in wallZone.FaceIndices)
            {
                Assert.InRange(Math.Abs(result.Fields.FaceMassFlux[faceIndex]), 0.0, 1.0e-9);
            }
        }

        if (entry.Expected.RestartHandlePresent)
        {
            var restartHandle = Assert.IsType<SteadyRestartHandle>(result.RestartHandle);
            Assert.Equal(entry.Iterations, restartHandle.CompletedIterations);
        }
    }

    [Fact]
    public void Restart_continues_from_in_memory_state_and_appends_history()
    {
        var entry = LoadManifest().Cases.Single(@case => @case.Name == "accepted-baseline-single");
        var simulationCase = CreateSimulationCase(entry, out var topology);
        var solver = new SteadyFlowSolver();

        var initial = solver.Run(
            simulationCase,
            topology,
            new SteadyFlowSolverOptions(IterationCount: 3));
        var restarted = solver.Restart(initial.RestartHandle, additionalIterations: 2);

        Assert.Equal(3, initial.IterationHistory.Count);
        Assert.Equal(5, restarted.IterationHistory.Count);
        Assert.Equal(initial.IterationHistory, restarted.IterationHistory.Take(initial.IterationHistory.Count).ToArray());
        Assert.Equal(5, restarted.RestartHandle.CompletedIterations);
        Assert.True(restarted.IterationHistory[2].MaximumMassResidual >= restarted.IterationHistory[^1].MaximumMassResidual);
        Assert.NotSame(initial.Fields, restarted.Fields);
    }

    private static SimulationCase CreateSimulationCase(FlowRegressionCase entry, out ControlVolumeMesh topology)
    {
        var geometry = ImportAcceptedCase(entry.GeometryCase);
        var preset = Enum.Parse<MeshGenerationPreset>(entry.MeshPreset);
        var meshResult = new SectionMesher().Generate(new MeshGenerationRequest(geometry, preset));
        Assert.True(meshResult.Accepted);
        Assert.NotNull(meshResult.Mesh);

        var mediumPreset = Enum.Parse<WorkingMediumPreset>(entry.MediumPreset);
        var preflight = SimulationCase.TryCreate(
            meshResult.Mesh!,
            WorkingMediumDefinition.FromPreset(mediumPreset),
            new FreestreamDefinition(entry.SpeedMetersPerSecond, entry.AngleOfAttackDegrees));

        Assert.True(preflight.Accepted);
        Assert.NotNull(preflight.Case);

        topology = ControlVolumeMesh.FromSolverMesh(preflight.Case!.Mesh);
        return preflight.Case;
    }

    private static SectionGeometry ImportAcceptedCase(string caseName)
    {
        var entry = LoadGeometryManifest().Cases.Single(candidate => candidate.Name == caseName);
        var importer = new GeometryImporter(new SeligParser());
        var request = entry.Kind switch
        {
            "single-dat" => new GeometryImportRequest(
                entry.PhysicalReferenceChord,
                [new GeometryElementInput(entry.SingleElementId ?? "main", ReadGeometryFixture(entry.Path), entry.SingleElementSourceName)],
                sectionName: entry.SectionName),
            "section-json" => CreateMultiElementRequest(entry),
            _ => throw new InvalidOperationException($"Unsupported fixture kind '{entry.Kind}'."),
        };

        var result = importer.Import(request);
        Assert.True(result.Accepted);
        Assert.NotNull(result.Geometry);
        return result.Geometry!;
    }

    private static GeometryImportRequest CreateMultiElementRequest(GeometryRegressionCase entry)
    {
        var fixture = JsonSerializer.Deserialize<MultiElementFixture>(ReadGeometryFixture(entry.Path), JsonOptions())
            ?? throw new InvalidOperationException($"Failed to deserialize regression fixture '{entry.Path}'.");

        return new GeometryImportRequest(
            fixture.PhysicalReferenceChord,
            fixture.Elements.Select(element => new GeometryElementInput(element.ElementId, element.RawText, element.SourceName)).ToArray(),
            sectionName: fixture.SectionName);
    }

    private static FlowRegressionManifest LoadManifest()
    {
        return JsonSerializer.Deserialize<FlowRegressionManifest>(ReadFlowFixture("baseline-flow-manifest.json"), JsonOptions())
            ?? throw new InvalidOperationException("Failed to load flow regression manifest.");
    }

    private static GeometryRegressionManifest LoadGeometryManifest()
    {
        return JsonSerializer.Deserialize<GeometryRegressionManifest>(
            ReadGeometryFixture(Path.Combine("Geometry", "fixture-manifest.json")),
            JsonOptions()) ?? throw new InvalidOperationException("Failed to load geometry regression manifest.");
    }

    private static JsonSerializerOptions JsonOptions()
    {
        return new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        };
    }

    private static string ReadFlowFixture(string relativePath)
    {
        return File.ReadAllText(Path.Combine(FlowFixtureRoot(), relativePath));
    }

    private static string FlowFixtureRoot()
    {
        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "Fixtures",
            "Flow"));
    }

    private static string ReadGeometryFixture(string relativePath)
    {
        return File.ReadAllText(Path.Combine(GeometryFixtureRoot(), relativePath));
    }

    private static string GeometryFixtureRoot()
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

    public sealed record FlowRegressionManifest(FlowRegressionCase[] Cases);

    public sealed record FlowRegressionCase(
        string Name,
        string GeometryCase,
        string MeshPreset,
        string MediumPreset,
        double SpeedMetersPerSecond,
        double AngleOfAttackDegrees,
        int Iterations,
        FlowRegressionExpectation Expected);

    public sealed record FlowRegressionExpectation(
        string EnvelopeStatus,
        string[] WarningCodes,
        bool RestartHandlePresent);

    private sealed record GeometryRegressionManifest(GeometryRegressionCase[] Cases);

    private sealed record GeometryRegressionCase(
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
