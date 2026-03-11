using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Physics;
using CustomFoilSolver.Numerics.Tests.TestSupport;
using CustomFoilSolver.Numerics.Turbulence;

namespace CustomFoilSolver.Numerics.Tests.Turbulence;

public sealed class SstKOmegaModelTests
{
    [Fact]
    public void Model_exposes_the_documented_sst_variant_identity()
    {
        var model = new SstKOmegaModel();

        Assert.Equal(TurbulenceModelKind.SstKOmega, model.ModelKind);
        Assert.Equal("menter-2003-sst-k-omega", model.ModelId);
    }

    [Fact]
    public void Advance_applies_an_eddy_viscosity_limiter_relative_to_standard_komega()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var freestream = FreestreamBoundaryCondition.Create(topology, simulationCase, LowMachFlowModel.Phase3Baseline);
        var flowFields = FlowFieldState.Allocate(topology);
        flowFields.FillUniformPrimitiveState(
            freestream.Density,
            freestream.VelocityX,
            freestream.VelocityY,
            freestream.StaticPressure);
        var wallDistance = WallDistanceField.Build(topology);
        var initialization = TurbulenceInitializationPolicy.CreateDocumentedDefault(simulationCase.Mesh.Recipe.ReferenceChord);
        var standard = new StandardKOmegaModel();
        var sst = new SstKOmegaModel();
        var standardFields = standard.Initialize(simulationCase, topology, flowFields.Clone(), wallDistance, freestream, initialization);
        var sstFields = sst.Initialize(simulationCase, topology, flowFields.Clone(), wallDistance, freestream, initialization);

        var standardMetrics = standard.Advance(
            simulationCase,
            topology,
            flowFields.Clone(),
            standardFields,
            wallDistance,
            freestream,
            relaxationFactor: 0.35);
        var sstMetrics = sst.Advance(
            simulationCase,
            topology,
            flowFields.Clone(),
            sstFields,
            wallDistance,
            freestream,
            relaxationFactor: 0.35);

        Assert.True(sstMetrics.MaximumEddyViscosity <= standardMetrics.MaximumEddyViscosity);
        Assert.All(sstFields.TurbulentKineticEnergy, value => Assert.True(value > 0.0));
        Assert.All(sstFields.SpecificDissipationRate, value => Assert.True(value > 0.0));
        Assert.All(sstFields.EddyViscosity, value => Assert.True(value >= 0.0));
    }
}
