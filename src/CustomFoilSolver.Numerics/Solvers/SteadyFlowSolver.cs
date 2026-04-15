using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Physics;
using CustomFoilSolver.Numerics.Turbulence;

namespace CustomFoilSolver.Numerics.Solvers;

public sealed record SteadyFlowSolverOptions(
    int IterationCount = 6,
    double RelaxationFactor = 0.45,
    RansNumericalControls? NumericalControls = null)
{
    public int IterationCount { get; } = IterationCount > 0
        ? IterationCount
        : throw new ArgumentOutOfRangeException(nameof(IterationCount), "Iteration count must be positive.");

    public double RelaxationFactor { get; } = RelaxationFactor > 0.0
        && RelaxationFactor <= 1.0
        && double.IsFinite(RelaxationFactor)
        ? RelaxationFactor
        : throw new ArgumentOutOfRangeException(nameof(RelaxationFactor), "Relaxation factor must be finite and in (0, 1].");

    public RansNumericalControls NumericalControls { get; } = NumericalControls ?? RansNumericalControls.Default;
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
        SeedWallDampedVelocityProfile(simulationCase, mesh, fields, freestreamBoundary);

        if (flowModel.InitializationPerturbationFraction > 1.0e-12)
        {
            SeedDeterministicPerturbation(
                mesh,
                fields,
                freestreamBoundary.PrimitiveState,
                simulationCase.Mesh.Recipe.ReferenceChord,
                cancellationToken);
        }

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
        var core = new SegregatedFlowSolverCore(mesh, flowModel);

        for (var iteration = 0; iteration < options.IterationCount; iteration++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var metrics = core.Advance(
                simulationCase,
                fields,
                freestreamBoundary,
                ReadOnlySpan<double>.Empty,
                options.NumericalControls,
                options.RelaxationFactor,
                useSecondOrder: options.NumericalControls.EnableSecondOrderAfterStartup
                    && iteration >= options.NumericalControls.StartupFirstOrderIterations);

            history.Add(new IterationSample(
                history.Count + 1,
                metrics.MaximumMassResidual,
                metrics.L2MassResidual,
                metrics.BoundaryMassImbalance,
                metrics.MinimumDensity,
                metrics.MaximumDensity,
                metrics.MaximumMomentumXResidual,
                metrics.MaximumMomentumYResidual,
                metrics.MaximumPressureCorrection,
                metrics.MomentumXLinearSolve,
                metrics.MomentumYLinearSolve,
                metrics.PressureCorrectionLinearSolve,
                metrics.PressureCorrectionSweepCount,
                metrics.IterationSolveMilliseconds,
                metrics.TransportScheme,
                metrics.MinimumGaugePressure,
                metrics.MaximumGaugePressure,
                metrics.PressureFloorHitCount,
                metrics.PressureFloorActiveCellCount,
                metrics.MinimumAppliedPressureCorrection,
                metrics.MaximumAppliedPressureCorrection));
        }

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

    private static void SeedWallDampedVelocityProfile(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh,
        FlowFieldState fields,
        FreestreamBoundaryCondition freestreamBoundary)
    {
        if (mesh.BoundaryZones.All(zone => zone.BoundaryType != SolverBoundaryType.Wall))
        {
            return;
        }

        var wallDistance = WallDistanceField.Build(mesh);
        var firstLayerHeight = simulationCase.Mesh.Recipe.WallSpacing.FirstLayerHeight;
        var dampingLength = Math.Max(
            firstLayerHeight * 200.0,
            simulationCase.Mesh.Recipe.ReferenceChord * 2.5e-3);
        for (var cellIndex = 0; cellIndex < fields.CellCount; cellIndex++)
        {
            var normalizedDistance = Math.Clamp(wallDistance.DistanceToWall[cellIndex] / Math.Max(dampingLength, 1.0e-9), 0.0, 1.0);
            var damping = normalizedDistance * normalizedDistance * (3.0 - (2.0 * normalizedDistance));
            fields.SetPrimitiveState(
                cellIndex,
                freestreamBoundary.Density,
                freestreamBoundary.VelocityX * damping,
                freestreamBoundary.VelocityY * damping,
                freestreamBoundary.StaticPressure);
        }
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

    private static double Lerp(double current, double target, double relaxationFactor)
    {
        return current + (relaxationFactor * (target - current));
    }
}
