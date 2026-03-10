using System.Text.Json;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Numerics.Solvers;

namespace CustomFoilSolver.Numerics.Tests.Solvers;

public sealed class SteadyFlowSolverTests
{
    [Fact]
    public void Solve_executes_deterministic_baseline_iterations_and_returns_typed_state_surface()
    {
        var simulationCase = CreateAcceptedCase(
            "synthetic-noisy-single",
            MeshGenerationPreset.SolverDefault,
            WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air),
            new FreestreamDefinition(speedMetersPerSecond: 55.0, angleOfAttackDegrees: 4.0));

        var solver = new SteadyFlowSolver();

        var first = solver.Solve(simulationCase, new SteadySolveControl(maxIterations: 4));
        var second = solver.Solve(simulationCase, new SteadySolveControl(maxIterations: 4));

        Assert.Equal(4, first.CompletedIterations);
        Assert.Equal(first.CompletedIterations, first.IterationHistory.Count);
        Assert.NotNull(first.FieldState);
        Assert.NotNull(first.RestartHandle);
        Assert.Equal(first.IterationHistory.Select(FormatSample), second.IterationHistory.Select(FormatSample));
        Assert.Equal(first.FieldState.Density, second.FieldState.Density);
        Assert.Equal(first.FieldState.MomentumX, second.FieldState.MomentumX);
        Assert.Equal(first.FieldState.MomentumY, second.FieldState.MomentumY);
        Assert.All(first.IterationHistory, sample =>
        {
            Assert.True(sample.Iteration > 0);
            Assert.True(double.IsFinite(sample.MaxMassResidual));
            Assert.True(double.IsFinite(sample.L2MassResidual));
        });
    }

    [Fact]
    public void Solve_can_resume_from_typed_in_memory_restart_state_without_disk_restart_payload()
    {
        var simulationCase = CreateAcceptedCase(
            "synthetic-noisy-single",
            MeshGenerationPreset.SolverDefault,
            WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air),
            new FreestreamDefinition(speedMetersPerSecond: 40.0, angleOfAttackDegrees: 2.0));

        var solver = new SteadyFlowSolver();
        var initial = solver.Solve(simulationCase, new SteadySolveControl(maxIterations: 2));

        var resumed = solver.Solve(
            simulationCase,
            new SteadySolveControl(maxIterations: 2),
            initial.RestartHandle);

        Assert.Equal(2, initial.CompletedIterations);
        Assert.Equal(4, resumed.CompletedIterations);
        Assert.Equal(2, initial.IterationHistory.Count);
        Assert.Equal(4, resumed.IterationHistory.Count);
        Assert.Equal(initial.IterationHistory.Select(FormatSample), resumed.IterationHistory.Take(2).Select(FormatSample));
        Assert.NotSame(initial.FieldState, resumed.FieldState);
        Assert.NotSame(initial.RestartHandle, resumed.RestartHandle);
    }

    private static SimulationCase CreateAcceptedCase(
        string caseName,
        MeshGenerationPreset preset,
        WorkingMediumDefinition medium,
        FreestreamDefinition freestream)
    {
        var geometry = ImportAcceptedCase(caseName);
        var meshResult = new SectionMesher().Generate(new MeshGenerationRequest(geometry, preset));
        Assert.True(meshResult.Accepted);
        Assert.NotNull(meshResult.Mesh);

        var caseResult = SimulationCase.TryCreate(meshResult.Mesh!, medium, freestream);
        Assert.True(caseResult.Accepted);
        Assert.NotNull(caseResult.Case);
        return caseResult.Case!;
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

    private static string FormatSample(SteadyIterationSample sample)
    {
        return string.Join(
            ":",
            sample.Iteration,
            sample.MaxMassResidual.ToString("G17"),
            sample.L2MassResidual.ToString("G17"));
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
