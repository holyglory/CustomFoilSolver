using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Operators;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Operators;

public sealed class FiniteVolumeOperatorTests
{
    [Fact]
    public void FlowFieldState_allocate_sizes_compact_buffers_from_topology()
    {
        var topology = CreateSingleBodyTopology();

        var fields = FlowFieldState.Allocate(topology);

        Assert.Equal(topology.CellCount, fields.CellCount);
        Assert.Equal(topology.FaceCount, fields.FaceCount);
        Assert.Equal(topology.CellCount, fields.Density.Length);
        Assert.Equal(topology.FaceCount, fields.FaceMassFlux.Length);
    }

    [Fact]
    public void ComputeFaceMassFluxes_and_mass_residuals_leave_uniform_state_invariant()
    {
        var topology = CreateSingleBodyTopology();
        var fields = FlowFieldState.Allocate(topology);
        fields.FillUniformPrimitiveState(1.225, 42.0, 5.0, 101_325.0);

        FiniteVolumeOperators.ComputeFaceMassFluxes(topology, fields);
        var fluxSnapshot = fields.FaceMassFlux.ToArray();
        var zoneFluxes = new double[topology.BoundaryZoneCount];
        FiniteVolumeOperators.ComputeCellMassResiduals(topology, fields, zoneFluxes);

        Assert.Equal(fluxSnapshot, fields.FaceMassFlux);
        Assert.All(fields.MassResidual, residual => Assert.InRange(Math.Abs(residual), 0.0, 1.0e-9));
    }

    [Fact]
    public void ComputeCellMassResiduals_accumulates_boundary_fluxes_by_explicit_zone_index()
    {
        var topology = CreateTwoBodyTopology();
        var fields = FlowFieldState.Allocate(topology);
        fields.FillUniformPrimitiveState(1.225, 35.0, 0.0, 101_325.0);

        FiniteVolumeOperators.ComputeFaceMassFluxes(topology, fields);
        var zoneFluxes = new double[topology.BoundaryZoneCount];
        FiniteVolumeOperators.ComputeCellMassResiduals(topology, fields, zoneFluxes);

        foreach (var zone in topology.BoundaryZones)
        {
            var expectedFlux = zone.FaceIndices.Sum(faceIndex => fields.FaceMassFlux[faceIndex]);
            Assert.Equal(expectedFlux, zoneFluxes[zone.ZoneIndex], 10);
        }
    }

    private static ControlVolumeMesh CreateSingleBodyTopology()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        Assert.NotNull(simulationCase);
        return topology;
    }

    private static ControlVolumeMesh CreateTwoBodyTopology()
    {
        var simulationCase = NumericsTestCaseFactory.CreateTwoBodyWallCase(out var topology);
        Assert.NotNull(simulationCase);
        return topology;
    }
}
