using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Solvers;

public sealed class TurbulentFlowSolverTests
{
    [Fact]
    public void Run_executes_standard_komega_on_the_shared_raw_solve_surface()
    {
        var simulationCase = NumericsTestCaseFactory.CreateFlowManifestCase("warning-baseline-multi", out var topology);
        var request = TurbulentRunRequest.Create(
            simulationCase,
            TurbulenceModelKind.StandardKOmega);
        var solver = new TurbulentFlowSolver();

        var result = solver.Run(
            request,
            topology,
            new TurbulentFlowSolverOptions(IterationCount: 4));

        Assert.Equal(TurbulenceModelKind.StandardKOmega, result.ModelKind);
        Assert.Equal(4, result.IterationHistory.Count);
        Assert.NotNull(result.RestartHandle);
        Assert.Contains(result.Warnings, warning => warning.Code == CaseDiagnosticCodes.MachLimitExceededWarning);
        Assert.All(result.TurbulenceFields.TurbulentKineticEnergy, value => Assert.True(value > 0.0));
        Assert.All(result.TurbulenceFields.SpecificDissipationRate, value => Assert.True(value > 0.0));
        Assert.All(result.TurbulenceFields.EddyViscosity, value => Assert.True(value >= 0.0));
        Assert.All(result.IterationHistory, sample => Assert.True(sample.MaximumEddyViscosity >= 0.0));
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
}
