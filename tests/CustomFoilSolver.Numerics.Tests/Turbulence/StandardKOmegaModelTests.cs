using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Physics;
using CustomFoilSolver.Numerics.Tests.TestSupport;
using CustomFoilSolver.Numerics.Turbulence;

namespace CustomFoilSolver.Numerics.Tests.Turbulence;

public sealed class StandardKOmegaModelTests
{
    [Fact]
    public void Initialize_seeds_positive_turbulence_fields_from_the_documented_freestream_policy()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var flowModel = LowMachFlowModel.Phase3Baseline;
        var freestream = FreestreamBoundaryCondition.Create(topology, simulationCase, flowModel);
        var fields = FlowFieldState.Allocate(topology);
        fields.FillUniformPrimitiveState(
            freestream.Density,
            freestream.VelocityX,
            freestream.VelocityY,
            freestream.StaticPressure);

        var wallDistance = WallDistanceField.Build(topology);
        var turbulence = new StandardKOmegaModel().Initialize(
            simulationCase,
            topology,
            fields,
            wallDistance,
            freestream,
            TurbulenceInitializationPolicy.CreateDocumentedDefault(simulationCase.Mesh.Recipe.ReferenceChord));

        Assert.Equal(topology.CellCount, turbulence.CellCount);
        Assert.All(turbulence.TurbulentKineticEnergy, value => Assert.True(value > 0.0 && double.IsFinite(value)));
        Assert.All(turbulence.SpecificDissipationRate, value => Assert.True(value > 0.0 && double.IsFinite(value)));
        Assert.All(turbulence.EddyViscosity, value => Assert.True(value >= 0.0 && double.IsFinite(value)));
    }

    [Fact]
    public void Initialize_limits_startup_eddy_viscosity_to_a_mild_multiple_of_molecular_viscosity()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var flowModel = LowMachFlowModel.Phase3Baseline;
        var freestream = FreestreamBoundaryCondition.Create(topology, simulationCase, flowModel);
        var fields = FlowFieldState.Allocate(topology);
        fields.FillUniformPrimitiveState(
            freestream.Density,
            freestream.VelocityX,
            freestream.VelocityY,
            freestream.StaticPressure);

        var wallDistance = WallDistanceField.Build(topology);
        var turbulence = new StandardKOmegaModel().Initialize(
            simulationCase,
            topology,
            fields,
            wallDistance,
            freestream,
            TurbulenceInitializationPolicy.CreateDocumentedDefault(simulationCase.Mesh.Recipe.ReferenceChord));
        var startupCap = simulationCase.Medium.DynamicViscosityPascalSeconds * StandardKOmegaModel.StartupEddyViscosityCapRatio;

        Assert.All(turbulence.EddyViscosity, value => Assert.InRange(value, 0.0, startupCap));
    }

    [Fact]
    public void Advance_clamps_negative_inputs_to_positive_model_bounds()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var flowModel = LowMachFlowModel.Phase3Baseline;
        var freestream = FreestreamBoundaryCondition.Create(topology, simulationCase, flowModel);
        var fields = FlowFieldState.Allocate(topology);
        fields.FillUniformPrimitiveState(
            freestream.Density,
            freestream.VelocityX,
            freestream.VelocityY,
            freestream.StaticPressure);

        var wallDistance = WallDistanceField.Build(topology);
        var model = new StandardKOmegaModel();
        var turbulence = TurbulenceFieldState.Allocate(topology);
        turbulence.TurbulentKineticEnergy[0] = -1.0;
        turbulence.SpecificDissipationRate[0] = 0.0;
        turbulence.EddyViscosity[0] = -5.0;

        var metrics = model.Advance(
            simulationCase,
            topology,
            fields,
            turbulence,
            wallDistance,
            freestream,
            relaxationFactor: 0.35);

        Assert.True(metrics.MaximumKResidual >= 0.0);
        Assert.True(metrics.MaximumOmegaResidual >= 0.0);
        Assert.All(turbulence.TurbulentKineticEnergy, value => Assert.True(value > 0.0));
        Assert.All(turbulence.SpecificDissipationRate, value => Assert.True(value > 0.0));
        Assert.All(turbulence.EddyViscosity, value => Assert.True(value >= 0.0));
    }
}
