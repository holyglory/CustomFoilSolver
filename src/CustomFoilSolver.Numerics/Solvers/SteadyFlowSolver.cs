using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Operators;

namespace CustomFoilSolver.Numerics.Solvers;

public sealed class SteadyFlowSolver
{
    private const double ReferencePressurePascals = 101_325.0;

    public SteadySolveState Solve(
        SimulationCase simulationCase,
        SteadySolveControl control,
        SteadyRestartHandle? restartHandle = null)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);
        ArgumentNullException.ThrowIfNull(control);

        var topology = restartHandle?.Topology ?? ControlVolumeMesh.FromSolverMesh(simulationCase.Mesh);
        var fields = restartHandle?.FieldState.CreateCopy() ?? InitializeFieldState(topology, simulationCase);
        var iterationHistory = restartHandle?.IterationHistory.ToList() ?? [];
        var boundaryZoneFluxes = new double[topology.BoundaryZoneCount];

        for (var step = 0; step < control.MaxIterations; step++)
        {
            FiniteVolumeOperators.ComputeFaceMassFluxes(topology, fields);
            FiniteVolumeOperators.ComputeCellMassResiduals(topology, fields, boundaryZoneFluxes);

            var maxMassResidual = 0.0;
            var l2Accumulator = 0.0;
            foreach (var residual in fields.MassResidual)
            {
                var absoluteResidual = Math.Abs(residual);
                if (absoluteResidual > maxMassResidual)
                {
                    maxMassResidual = absoluteResidual;
                }

                l2Accumulator += residual * residual;
            }

            var iteration = iterationHistory.Count + 1;
            var l2MassResidual = fields.CellCount == 0
                ? 0.0
                : Math.Sqrt(l2Accumulator / fields.CellCount);
            iterationHistory.Add(new SteadyIterationSample(iteration, maxMassResidual, l2MassResidual));
        }

        var warningCodes = BuildWarningCodes(simulationCase);
        var finalFieldState = fields.CreateCopy();
        var frozenHistory = iterationHistory.ToArray();
        var restart = new SteadyRestartHandle(topology, finalFieldState.CreateCopy(), frozenHistory);

        return new SteadySolveState(topology, finalFieldState, frozenHistory, restart, warningCodes);
    }

    private static FlowFieldState InitializeFieldState(ControlVolumeMesh topology, SimulationCase simulationCase)
    {
        var fieldState = FlowFieldState.Allocate(topology);
        fieldState.FillUniformPrimitiveState(
            simulationCase.Medium.DensityKilogramsPerCubicMeter,
            simulationCase.Freestream.Direction.X * simulationCase.Freestream.SpeedMetersPerSecond,
            simulationCase.Freestream.Direction.Y * simulationCase.Freestream.SpeedMetersPerSecond,
            ReferencePressurePascals);
        return fieldState;
    }

    private static string[] BuildWarningCodes(SimulationCase simulationCase)
    {
        if (simulationCase.EnvelopeAssessment.Status != OperatingEnvelopeStatus.Warning)
        {
            return [];
        }

        return [CaseDiagnosticCodes.MachLimitExceededWarning];
    }
}
