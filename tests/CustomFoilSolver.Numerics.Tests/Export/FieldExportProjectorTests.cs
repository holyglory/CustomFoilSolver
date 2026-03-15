using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Numerics.Export;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Export;

public sealed class FieldExportProjectorTests
{
    [Fact]
    public void CreateFieldExportSnapshot_includes_required_cell_centered_channels_and_mesh_metadata()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var request = TurbulentRunRequest.Create(simulationCase, TurbulenceModelKind.StandardKOmega);
        var solver = new TurbulentFlowSolver();
        var solveState = solver.Run(request, topology, new TurbulentFlowSolverOptions(IterationCount: 1));

        var snapshot = solver.CreateFieldExportSnapshot(solveState);

        Assert.Equal(topology.CellCount, snapshot.Cells.Count);
        Assert.Equal(topology.CellCount, snapshot.Metadata.Mesh.CellCount);
        Assert.Equal(topology.FaceCount, snapshot.Metadata.Mesh.FaceCount);
        Assert.Equal(topology.BoundaryZoneCount, snapshot.Metadata.Mesh.BoundaryZoneCount);
        Assert.Equal(request.ModelKind, snapshot.Metadata.ModelKind);
        Assert.Equal(solveState.ModelId, snapshot.Metadata.ModelId);
        Assert.Equal("ApproximateWallShearStressMagnitudePascal", snapshot.Metadata.WallShearQuantityId);
        Assert.True(snapshot.Metadata.ReferenceArea > 0.0);

        foreach (var cell in snapshot.Cells)
        {
            Assert.True(double.IsFinite(cell.CenterX));
            Assert.True(double.IsFinite(cell.CenterY));
            Assert.True(cell.Area > 0.0);
            Assert.True(double.IsFinite(cell.VelocityX));
            Assert.True(double.IsFinite(cell.VelocityY));
            Assert.True(double.IsFinite(cell.SpeedMagnitude));
            Assert.True(cell.SpeedMagnitude >= 0.0);
            Assert.True(double.IsFinite(cell.Pressure));
            Assert.True(cell.Pressure >= 0.0);
            Assert.True(double.IsFinite(cell.TurbulentKineticEnergy));
            Assert.True(cell.TurbulentKineticEnergy >= 0.0);
            Assert.True(double.IsFinite(cell.TurbulenceIntensityPercent));
            Assert.True(cell.TurbulenceIntensityPercent >= 0.0);
            Assert.True(double.IsFinite(cell.SpecificDissipationRate));
            Assert.True(cell.SpecificDissipationRate >= 0.0);
            Assert.True(cell.Vertices.Count >= 3);
        }
    }

    [Fact]
    public void CreateFieldExportSnapshot_preserves_repeatable_surface_series_for_multi_body_cases()
    {
        var simulationCase = NumericsTestCaseFactory.CreateTwoBodyWallCase(out var topology);
        var request = TurbulentRunRequest.Create(simulationCase, TurbulenceModelKind.SstKOmega);
        var solver = new TurbulentFlowSolver();

        var first = solver.CreateFieldExportSnapshot(
            solver.Run(request, topology, new TurbulentFlowSolverOptions(IterationCount: 1)));
        var second = solver.CreateFieldExportSnapshot(
            solver.Run(request, topology, new TurbulentFlowSolverOptions(IterationCount: 1)));

        Assert.Equal(["main", "flap"], first.Surfaces.Select(surface => surface.BodyId).ToArray());
        Assert.Equal(first.Surfaces.Select(surface => surface.BodyId).ToArray(), second.Surfaces.Select(surface => surface.BodyId).ToArray());

        for (var surfaceIndex = 0; surfaceIndex < first.Surfaces.Count; surfaceIndex++)
        {
            var firstSurface = first.Surfaces[surfaceIndex];
            var secondSurface = second.Surfaces[surfaceIndex];
            Assert.Equal(firstSurface.DisplayName, secondSurface.DisplayName);
            Assert.Equal(firstSurface.InputOrder, secondSurface.InputOrder);
            Assert.Equal(firstSurface.Samples.Count, secondSurface.Samples.Count);

            for (var sampleIndex = 0; sampleIndex < firstSurface.Samples.Count; sampleIndex++)
            {
                var firstSample = firstSurface.Samples[sampleIndex];
                var secondSample = secondSurface.Samples[sampleIndex];
                Assert.Equal(firstSample.X, secondSample.X, 12);
                Assert.Equal(firstSample.Y, secondSample.Y, 12);
                Assert.Equal(firstSample.Cp, secondSample.Cp, 12);
                Assert.Equal(
                    firstSample.ApproximateWallShearStressMagnitudePascal,
                    secondSample.ApproximateWallShearStressMagnitudePascal,
                    12);
            }
        }
    }
}
