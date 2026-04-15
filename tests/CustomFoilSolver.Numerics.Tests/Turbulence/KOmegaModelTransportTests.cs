using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Physics;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Tests.TestSupport;
using CustomFoilSolver.Numerics.Turbulence;

namespace CustomFoilSolver.Numerics.Tests.Turbulence;

public sealed class KOmegaModelTransportTests
{
    [Fact]
    public void Standard_model_advances_with_positive_bounded_fields()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var steady = new SteadyFlowSolver().Run(
            simulationCase,
            topology,
            new SteadyFlowSolverOptions(IterationCount: 2));
        var freestreamBoundary = FreestreamBoundaryCondition.Create(topology, simulationCase, LowMachFlowModel.Phase3Baseline);
        var wallDistance = WallDistanceField.Build(topology);
        var model = new StandardKOmegaModel();
        var turbulence = model.Initialize(
            simulationCase,
            topology,
            steady.Fields,
            wallDistance,
            freestreamBoundary,
            TurbulenceInitializationPolicy.CreateDocumentedDefault(simulationCase.Mesh.Recipe.ReferenceChord));

        var metrics = model.Advance(
            simulationCase,
            topology,
            steady.Fields,
            turbulence,
            wallDistance,
            freestreamBoundary,
            relaxationFactor: 0.35,
            numericalControls: RansNumericalControls.Default);

        Assert.All(turbulence.TurbulentKineticEnergy, value => Assert.True(double.IsFinite(value) && value > 0.0));
        Assert.All(turbulence.SpecificDissipationRate, value => Assert.True(double.IsFinite(value) && value > 0.0));
        Assert.All(turbulence.EddyViscosity, value => Assert.True(double.IsFinite(value) && value >= 0.0));
        Assert.True(metrics.MaximumKResidual >= 0.0);
        Assert.True(metrics.MaximumOmegaResidual >= 0.0);
        Assert.NotNull(metrics.KLinearSolve);
        Assert.NotNull(metrics.OmegaLinearSolve);
    }

    [Fact]
    public void Sst_model_limits_eddy_viscosity_to_physical_bounds()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var steady = new SteadyFlowSolver().Run(
            simulationCase,
            topology,
            new SteadyFlowSolverOptions(IterationCount: 2));
        var freestreamBoundary = FreestreamBoundaryCondition.Create(topology, simulationCase, LowMachFlowModel.Phase3Baseline);
        var wallDistance = WallDistanceField.Build(topology);
        var model = new SstKOmegaModel();
        var turbulence = model.Initialize(
            simulationCase,
            topology,
            steady.Fields,
            wallDistance,
            freestreamBoundary,
            TurbulenceInitializationPolicy.CreateDocumentedDefault(simulationCase.Mesh.Recipe.ReferenceChord));

        var metrics = model.Advance(
            simulationCase,
            topology,
            steady.Fields,
            turbulence,
            wallDistance,
            freestreamBoundary,
            relaxationFactor: 0.32,
            numericalControls: RansNumericalControls.Default);

        var viscosityLimit = simulationCase.Medium.DynamicViscosityPascalSeconds * 250.0;
        Assert.All(turbulence.EddyViscosity, value => Assert.InRange(value, 0.0, viscosityLimit + 1.0e-12));
        Assert.NotNull(metrics.KLinearSolve);
        Assert.NotNull(metrics.OmegaLinearSolve);
    }
}
