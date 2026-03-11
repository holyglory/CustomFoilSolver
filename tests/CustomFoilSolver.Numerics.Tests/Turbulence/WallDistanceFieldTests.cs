using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Numerics.Tests.TestSupport;
using CustomFoilSolver.Numerics.Turbulence;

namespace CustomFoilSolver.Numerics.Tests.Turbulence;

public sealed class WallDistanceFieldTests
{
    [Fact]
    public void Build_tracks_the_nearest_wall_zone_for_each_cell()
    {
        var simulationCase = NumericsTestCaseFactory.CreateSimulationCase(
            geometryCase: "synthetic-noisy-single",
            preset: Meshing.Contracts.MeshGenerationPreset.SolverDefault,
            mediumPreset: WorkingMediumPreset.Air,
            speedMetersPerSecond: 42.0,
            angleOfAttackDegrees: 5.0,
            out var topology);

        var wallDistance = WallDistanceField.Build(topology);

        Assert.Equal(topology.CellCount, wallDistance.CellCount);
        Assert.All(wallDistance.DistanceToWall, distance => Assert.True(distance > 0.0 && double.IsFinite(distance)));
        Assert.All(
            wallDistance.NearestWallZoneIndices,
            zoneIndex => Assert.InRange(zoneIndex, 0, topology.BoundaryZoneCount - 1));
        Assert.All(wallDistance.NearestBodyIds, bodyId => Assert.Equal("main", bodyId));
        Assert.True(wallDistance.MinimumDistance > 0.0);
        Assert.NotNull(simulationCase);
    }
}
