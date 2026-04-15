using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Solvers;

public sealed class SteadyFlowSolverTests
{
    [Fact]
    public void Run_executes_on_the_shared_raw_solve_surface()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var solver = new SteadyFlowSolver();

        var result = solver.Run(
            simulationCase,
            topology,
            new SteadyFlowSolverOptions(IterationCount: 4));

        Assert.Equal(4, result.IterationHistory.Count);
        Assert.Equal(Enumerable.Range(1, 4), result.IterationHistory.Select(sample => sample.Iteration));
        Assert.NotNull(result.RestartHandle);
        Assert.True(result.FreestreamBoundary.FarfieldZoneIndices.Count > 0);
        Assert.All(result.Fields.Density, density => Assert.True(double.IsFinite(density) && density > 0.0));
    }

    [Fact]
    public void Run_enforces_zero_wall_flux_on_wall_boundaries()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(
            out var topology,
            targetWallYPlus: 2.5);
        var solver = new SteadyFlowSolver();

        var result = solver.Run(
            simulationCase,
            topology,
            new SteadyFlowSolverOptions(IterationCount: 2));

        foreach (var wallZone in result.Mesh.BoundaryZones.Where(zone => zone.BoundaryType == Meshing.Domain.SolverBoundaryType.Wall))
        {
            foreach (var faceIndex in wallZone.FaceIndices)
            {
                Assert.InRange(Math.Abs(result.Fields.FaceMassFlux[faceIndex]), 0.0, 1.0e-9);
            }
        }
    }

    [Fact]
    public void Restart_continues_from_in_memory_state_and_appends_history()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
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
    }

    [Fact]
    public void Run_records_linear_solve_and_transport_scheme_diagnostics()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var solver = new SteadyFlowSolver();

        var result = solver.Run(
            simulationCase,
            topology,
            new SteadyFlowSolverOptions(
                IterationCount: 1,
                NumericalControls: new RansNumericalControls(
                    StartupFirstOrderIterations: 0,
                    EnableSecondOrderAfterStartup: true,
                    MaximumPressureCorrectionIterations: 3)));

        var sample = Assert.Single(result.IterationHistory);
        Assert.NotNull(sample.MomentumXLinearSolve);
        Assert.NotNull(sample.MomentumYLinearSolve);
        Assert.NotNull(sample.PressureCorrectionLinearSolve);
        Assert.True(sample.PressureCorrectionSweepCount > 0);
        Assert.True(sample.IterationSolveMilliseconds >= 0.0);
        Assert.Equal(TransportDiscretizationKind.BoundedSecondOrderUpwind, sample.TransportScheme);
    }
}
