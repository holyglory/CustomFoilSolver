using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using System.Text.Json;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Solvers;

public sealed class TurbulentFlowSolverTests
{
    public static IEnumerable<object[]> ModelSelectionCases()
    {
        return LoadManifest().Cases.Select(@case => new object[] { @case });
    }

    [Theory]
    [MemberData(nameof(ModelSelectionCases))]
    public void Run_executes_manifest_cases_on_the_shared_raw_solve_surface(ModelSelectionCase entry)
    {
        var simulationCase = NumericsTestCaseFactory.CreateFlowManifestCase(entry.FlowCase, out var topology);
        var request = TurbulentRunRequest.Create(
            simulationCase,
            Enum.Parse<TurbulenceModelKind>(entry.ModelKind));
        var solver = new TurbulentFlowSolver();

        var result = solver.Run(
            request,
            topology,
            new TurbulentFlowSolverOptions(IterationCount: entry.Iterations));

        Assert.Equal(Enum.Parse<TurbulenceModelKind>(entry.ModelKind), result.ModelKind);
        Assert.Equal(entry.Iterations, result.IterationHistory.Count);
        Assert.NotNull(result.RestartHandle);
        Assert.Equal(entry.Expected.ModelId, result.ModelId);
        Assert.Equal(entry.Expected.WarningCodes, result.Warnings.Select(warning => warning.Code).ToArray());
        Assert.Equal(entry.Expected.UsesDocumentedDefaultInitialization, request.UsesDocumentedDefaultInitialization);
        Assert.All(result.TurbulenceFields.TurbulentKineticEnergy, value => Assert.True(value > 0.0));
        Assert.All(result.TurbulenceFields.SpecificDissipationRate, value => Assert.True(value > 0.0));
        Assert.All(result.TurbulenceFields.EddyViscosity, value => Assert.True(value >= 0.0));
        Assert.All(result.IterationHistory, sample => Assert.True(sample.MaximumEddyViscosity >= 0.0));
        Assert.Equal(result.ModelKind, result.RestartHandle.Request.ModelKind);
    }

    [Fact]
    public void Run_emits_wall_resolution_warning_when_the_mesh_recipe_is_marginal()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(
            out var topology,
            targetWallYPlus: 2.5);
        var request = TurbulentRunRequest.Create(
            simulationCase,
            TurbulenceModelKind.StandardKOmega);
        var solver = new TurbulentFlowSolver();

        var result = solver.Run(request, topology);

        Assert.Contains(result.Warnings, warning => warning.Code == CaseDiagnosticCodes.WallResolutionWarning);
    }

    private static ModelSelectionManifest LoadManifest()
    {
        return JsonSerializer.Deserialize<ModelSelectionManifest>(
            File.ReadAllText(Path.Combine(FixtureRoot(), "model-selection-manifest.json")),
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
            }) ?? throw new InvalidOperationException("Failed to load turbulence model-selection manifest.");
    }

    private static string FixtureRoot()
    {
        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "Fixtures",
            "Turbulence"));
    }

    public sealed record ModelSelectionManifest(ModelSelectionCase[] Cases);

    public sealed record ModelSelectionCase(
        string Name,
        string FlowCase,
        string ModelKind,
        int Iterations,
        ModelSelectionExpectation Expected);

    public sealed record ModelSelectionExpectation(
        string ModelId,
        string[] WarningCodes,
        bool UsesDocumentedDefaultInitialization);
}
