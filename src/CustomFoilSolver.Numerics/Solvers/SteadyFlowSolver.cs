using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Operators;
using CustomFoilSolver.Numerics.Physics;
using CustomFoilSolver.Numerics.Surface;

namespace CustomFoilSolver.Numerics.Solvers;

public sealed record SteadyFlowSolverOptions(
    int IterationCount = 6,
    double RelaxationFactor = 0.45)
{
    public int IterationCount { get; } = IterationCount > 0
        ? IterationCount
        : throw new ArgumentOutOfRangeException(nameof(IterationCount), "Iteration count must be positive.");

    public double RelaxationFactor { get; } = RelaxationFactor > 0.0
        && RelaxationFactor <= 1.0
        && double.IsFinite(RelaxationFactor)
        ? RelaxationFactor
        : throw new ArgumentOutOfRangeException(nameof(RelaxationFactor), "Relaxation factor must be finite and in (0, 1].");
}

public sealed class SteadyFlowSolver
{
    private readonly LowMachFlowModel flowModel;

    public SteadyFlowSolver(LowMachFlowModel? flowModel = null)
    {
        this.flowModel = flowModel ?? LowMachFlowModel.Phase3Baseline;
    }

    public SteadySolveState Run(
        SimulationCase simulationCase,
        SteadyFlowSolverOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);
        cancellationToken.ThrowIfCancellationRequested();

        return Run(
            simulationCase,
            ControlVolumeMesh.FromSolverMesh(simulationCase.Mesh, cancellationToken),
            options,
            cancellationToken);
    }

    public SteadySolveState Run(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh,
        SteadyFlowSolverOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);
        ArgumentNullException.ThrowIfNull(mesh);
        cancellationToken.ThrowIfCancellationRequested();

        var effectiveOptions = options ?? new SteadyFlowSolverOptions(
            IterationCount: 6,
            RelaxationFactor: flowModel.DefaultRelaxationFactor);
        var freestreamBoundary = FreestreamBoundaryCondition.Create(mesh, simulationCase, flowModel);
        var fields = FlowFieldState.Allocate(mesh);
        fields.FillUniformPrimitiveState(
            freestreamBoundary.Density,
            freestreamBoundary.VelocityX,
            freestreamBoundary.VelocityY,
            freestreamBoundary.StaticPressure);

        SeedDeterministicPerturbation(
            mesh,
            fields,
            freestreamBoundary.PrimitiveState,
            simulationCase.Mesh.Recipe.ReferenceChord,
            cancellationToken);

        return RunCore(
            simulationCase,
            mesh,
            fields,
            freestreamBoundary,
            [],
            effectiveOptions,
            flowModel.CreateSolveWarnings(simulationCase),
            cancellationToken);
    }

    public SteadySolveState Restart(
        SteadyRestartHandle restartHandle,
        int additionalIterations,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(restartHandle);
        cancellationToken.ThrowIfCancellationRequested();

        var options = new SteadyFlowSolverOptions(
            additionalIterations,
            restartHandle.FlowModel.DefaultRelaxationFactor);

        return RunCore(
            restartHandle.Case,
            restartHandle.Mesh,
            restartHandle.Fields.Clone(),
            restartHandle.FreestreamBoundary,
            restartHandle.IterationHistory.ToArray(),
            options,
            restartHandle.Warnings,
            cancellationToken);
    }

    private SteadySolveState RunCore(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh,
        FlowFieldState fields,
        FreestreamBoundaryCondition freestreamBoundary,
        IReadOnlyList<IterationSample> historySeed,
        SteadyFlowSolverOptions options,
        IReadOnlyList<CaseValidationDiagnostic> warnings,
        CancellationToken cancellationToken)
    {
        var history = historySeed.ToList();
        var boundaryZoneMassFluxes = new double[mesh.BoundaryZoneCount];
        var freestreamState = freestreamBoundary.PrimitiveState;

        for (var iteration = 0; iteration < options.IterationCount; iteration++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            FiniteVolumeOperators.ComputeFaceMassFluxes(mesh, fields);
            ApplyBoundaryMassFluxConstraints(mesh, fields, freestreamBoundary);
            FiniteVolumeOperators.ComputeCellMassResiduals(mesh, fields, boundaryZoneMassFluxes);
            ApplyMassResidualRelaxation(mesh, fields, freestreamState, options.RelaxationFactor * 0.18);
            FiniteVolumeOperators.ComputeFaceMassFluxes(mesh, fields);
            ApplyBoundaryMassFluxConstraints(mesh, fields, freestreamBoundary);
            FiniteVolumeOperators.ComputeCellMassResiduals(mesh, fields, boundaryZoneMassFluxes);

            history.Add(CreateIterationSample(history.Count + 1, fields, boundaryZoneMassFluxes));
            RelaxTowardFreestream(fields, freestreamState, options.RelaxationFactor);
        }

        cancellationToken.ThrowIfCancellationRequested();
        FiniteVolumeOperators.ComputeFaceMassFluxes(mesh, fields);
        ApplyBoundaryMassFluxConstraints(mesh, fields, freestreamBoundary);
        FiniteVolumeOperators.ComputeCellMassResiduals(mesh, fields, boundaryZoneMassFluxes);

        var snapshot = fields.Clone();
        var historySnapshot = history.ToArray();
        var warningSnapshot = warnings.ToArray();
        var restartHandle = new SteadyRestartHandle(
            simulationCase,
            mesh,
            flowModel,
            freestreamBoundary,
            snapshot,
            historySnapshot,
            warningSnapshot);

        return new SteadySolveState(
            simulationCase,
            mesh,
            fields,
            flowModel,
            freestreamBoundary,
            historySnapshot,
            restartHandle,
            warningSnapshot);
    }

    private void SeedDeterministicPerturbation(
        ControlVolumeMesh mesh,
        FlowFieldState fields,
        LowMachPrimitiveState freestreamState,
        double referenceChord,
        CancellationToken cancellationToken)
    {
        var lengthScale = Math.Max(referenceChord, 1.0e-9);

        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var phase = ((mesh.CellCenterX[cellIndex] + (0.5 * mesh.CellCenterY[cellIndex])) / lengthScale)
                + (0.25 * (cellIndex + 1));
            var densityFactor = 1.0 + (flowModel.InitializationPerturbationFraction * Math.Sin(phase));
            var velocityFactor = 1.0 - (0.5 * flowModel.InitializationPerturbationFraction * Math.Cos(phase));

            fields.SetPrimitiveState(
                cellIndex,
                freestreamState.Density * densityFactor,
                freestreamState.VelocityX * velocityFactor,
                freestreamState.VelocityY * velocityFactor,
                freestreamState.StaticPressure);
        }
    }

    private static void RelaxTowardFreestream(
        FlowFieldState fields,
        LowMachPrimitiveState freestreamState,
        double relaxationFactor)
    {
        var targetEnergy = freestreamState.TotalEnergy(LowMachFlowModel.Phase3HeatCapacityRatio);

        for (var cellIndex = 0; cellIndex < fields.CellCount; cellIndex++)
        {
            fields.Density[cellIndex] = Lerp(fields.Density[cellIndex], freestreamState.Density, relaxationFactor);
            fields.MomentumX[cellIndex] = Lerp(fields.MomentumX[cellIndex], freestreamState.MomentumX, relaxationFactor);
            fields.MomentumY[cellIndex] = Lerp(fields.MomentumY[cellIndex], freestreamState.MomentumY, relaxationFactor);
            fields.TotalEnergy[cellIndex] = Lerp(fields.TotalEnergy[cellIndex], targetEnergy, relaxationFactor);
        }
    }

    private static IterationSample CreateIterationSample(
        int iteration,
        FlowFieldState fields,
        IReadOnlyList<double> boundaryZoneMassFluxes)
    {
        var maximumMassResidual = fields.MassResidual.Max(residual => Math.Abs(residual));
        var l2MassResidual = Math.Sqrt(fields.MassResidual.Average(residual => residual * residual));
        var boundaryMassImbalance = Math.Abs(boundaryZoneMassFluxes.Sum());
        var minimumDensity = fields.Density.Min();
        var maximumDensity = fields.Density.Max();

        return new IterationSample(
            iteration,
            maximumMassResidual,
            l2MassResidual,
            boundaryMassImbalance,
            minimumDensity,
            maximumDensity);
    }

    private static void ApplyBoundaryMassFluxConstraints(
        ControlVolumeMesh mesh,
        FlowFieldState fields,
        FreestreamBoundaryCondition freestreamBoundary)
    {
        foreach (var zone in mesh.BoundaryZones)
        {
            foreach (var faceIndex in zone.FaceIndices)
            {
                fields.FaceMassFlux[faceIndex] = zone.BoundaryType switch
                {
                    SolverBoundaryType.Wall or SolverBoundaryType.Symmetry => 0.0,
                    SolverBoundaryType.Farfield => freestreamBoundary.Density
                        * ((freestreamBoundary.VelocityX * mesh.FaceNormalX[faceIndex])
                            + (freestreamBoundary.VelocityY * mesh.FaceNormalY[faceIndex]))
                        * mesh.FaceLength[faceIndex],
                    _ => fields.FaceMassFlux[faceIndex],
                };
            }
        }
    }

    private static void ApplyMassResidualRelaxation(
        ControlVolumeMesh mesh,
        FlowFieldState fields,
        LowMachPrimitiveState freestreamState,
        double relaxationFactor)
    {
        if (relaxationFactor <= 0.0)
        {
            return;
        }

        var freestreamSpeed = Math.Sqrt(
            (freestreamState.VelocityX * freestreamState.VelocityX)
            + (freestreamState.VelocityY * freestreamState.VelocityY));
        var fallbackDirectionX = freestreamSpeed > 1.0e-12 ? freestreamState.VelocityX / freestreamSpeed : 1.0;
        var fallbackDirectionY = freestreamSpeed > 1.0e-12 ? freestreamState.VelocityY / freestreamSpeed : 0.0;

        for (var cellIndex = 0; cellIndex < fields.CellCount; cellIndex++)
        {
            var density = Math.Max(fields.Density[cellIndex], freestreamState.Density * 0.5);
            var pressure = SurfaceFieldSampling.ComputeStaticPressure(
                fields,
                cellIndex,
                LowMachFlowModel.Phase3HeatCapacityRatio);
            var velocityX = fields.GetVelocityX(cellIndex);
            var velocityY = fields.GetVelocityY(cellIndex);
            var speed = Math.Sqrt((velocityX * velocityX) + (velocityY * velocityY));
            var directionX = speed > 1.0e-12 ? velocityX / speed : fallbackDirectionX;
            var directionY = speed > 1.0e-12 ? velocityY / speed : fallbackDirectionY;
            var correctionMagnitude = fields.MassResidual[cellIndex] / Math.Max(density * mesh.CellArea[cellIndex], 1.0e-9);
            var limitedCorrection = Math.Clamp(
                relaxationFactor * correctionMagnitude,
                -Math.Max(freestreamSpeed * 0.25, 1.0),
                Math.Max(freestreamSpeed * 0.25, 1.0));

            fields.SetPrimitiveState(
                cellIndex,
                density,
                velocityX - (limitedCorrection * directionX),
                velocityY - (limitedCorrection * directionY),
                Math.Max(pressure, freestreamState.StaticPressure * 0.5));
        }
    }

    private static double Lerp(double current, double target, double relaxationFactor)
    {
        return current + (relaxationFactor * (target - current));
    }
}
