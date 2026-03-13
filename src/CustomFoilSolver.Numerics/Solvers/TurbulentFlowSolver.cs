using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Export;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Operators;
using CustomFoilSolver.Numerics.Physics;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Surface;
using CustomFoilSolver.Numerics.Turbulence;

namespace CustomFoilSolver.Numerics.Solvers;

public sealed record TurbulentFlowSolverOptions(
    int IterationCount = 6,
    double? RelaxationFactor = null,
    int WarmStartIterations = 3,
    TurbulentTerminationCriteria? TerminationCriteria = null)
{
    public int IterationCount { get; } = IterationCount > 0
        ? IterationCount
        : throw new ArgumentOutOfRangeException(nameof(IterationCount), "Iteration count must be positive.");

    public double? RelaxationFactor { get; } = RelaxationFactor is null || (RelaxationFactor > 0.0
        && RelaxationFactor <= 1.0
        && double.IsFinite(RelaxationFactor.Value))
        ? RelaxationFactor
        : throw new ArgumentOutOfRangeException(nameof(RelaxationFactor), "Relaxation factor must be finite and in (0, 1].");

    public int WarmStartIterations { get; } = WarmStartIterations >= 0
        ? WarmStartIterations
        : throw new ArgumentOutOfRangeException(nameof(WarmStartIterations), "Warm-start iterations must be zero or greater.");

    public TurbulentTerminationCriteria TerminationCriteria { get; } = TerminationCriteria ?? TurbulentTerminationCriteria.Default;
}

public sealed class TurbulentFlowSolver
{
    private readonly LowMachFlowModel flowModel;
    private readonly SteadyFlowSolver steadyWarmStartSolver;
    private readonly TurbulentTerminationClassifier terminationClassifier;

    public TurbulentFlowSolver(
        LowMachFlowModel? flowModel = null,
        SteadyFlowSolver? steadyWarmStartSolver = null,
        TurbulentTerminationClassifier? terminationClassifier = null)
    {
        this.flowModel = flowModel ?? LowMachFlowModel.Phase3Baseline;
        this.steadyWarmStartSolver = steadyWarmStartSolver ?? new SteadyFlowSolver(this.flowModel);
        this.terminationClassifier = terminationClassifier ?? new TurbulentTerminationClassifier();
    }

    public TurbulentSolveState Run(
        TurbulentRunRequest request,
        TurbulentFlowSolverOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        return Run(
            request,
            ControlVolumeMesh.FromSolverMesh(request.Case.Mesh, cancellationToken),
            options,
            cancellationToken);
    }

    public SingleRunOutcome RunSingle(
        TurbulentRunRequest request,
        TurbulentFlowSolverOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        return RunSingle(
            request,
            ControlVolumeMesh.FromSolverMesh(request.Case.Mesh, cancellationToken),
            options,
            cancellationToken);
    }

    public TurbulentSolveState Run(
        TurbulentRunRequest request,
        ControlVolumeMesh mesh,
        TurbulentFlowSolverOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(mesh);
        cancellationToken.ThrowIfCancellationRequested();

        var model = CreateModel(request.ModelKind);
        var effectiveOptions = options ?? new TurbulentFlowSolverOptions(
            IterationCount: 6,
            RelaxationFactor: model.DefaultRelaxationFactor,
            WarmStartIterations: 3,
            TerminationCriteria: null);
        var baseline = steadyWarmStartSolver.Run(
            request.Case,
            mesh,
            new SteadyFlowSolverOptions(
                IterationCount: Math.Max(effectiveOptions.WarmStartIterations, 1),
                RelaxationFactor: flowModel.DefaultRelaxationFactor),
            cancellationToken);
        var wallDistance = WallDistanceField.Build(mesh);
        var turbulence = model.Initialize(
            request.Case,
            mesh,
            baseline.Fields,
            wallDistance,
            baseline.FreestreamBoundary,
            request.Initialization);
        var warnings = MergeWarnings(
            baseline.Warnings,
            CreateTurbulenceWarnings(request, wallDistance));

        return RunCore(
            request,
            mesh,
            baseline.Fields.Clone(),
            turbulence,
            wallDistance,
            baseline.FreestreamBoundary,
            [],
            [],
            effectiveOptions,
            warnings,
            model,
            cancellationToken);
    }

    public TurbulentSolveState RunWarmStarted(
        TurbulentRunRequest request,
        ControlVolumeMesh mesh,
        TurbulentRestartHandle warmStartSeed,
        TurbulentFlowSolverOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(warmStartSeed);
        cancellationToken.ThrowIfCancellationRequested();

        EnsureCompatibleWarmStartSeed(request, mesh, warmStartSeed);

        var model = CreateModel(request.ModelKind);
        var effectiveOptions = options ?? new TurbulentFlowSolverOptions(
            IterationCount: 6,
            RelaxationFactor: model.DefaultRelaxationFactor,
            WarmStartIterations: 0,
            TerminationCriteria: null);
        var freestreamBoundary = FreestreamBoundaryCondition.Create(mesh, request.Case, flowModel);
        var warnings = MergeWarnings(
            warmStartSeed.Warnings,
            CreateTurbulenceWarnings(request, warmStartSeed.WallDistance));

        return RunCore(
            request,
            mesh,
            warmStartSeed.Fields.Clone(),
            warmStartSeed.TurbulenceFields.Clone(),
            warmStartSeed.WallDistance,
            freestreamBoundary,
            [],
            [],
            effectiveOptions,
            warnings,
            model,
            cancellationToken);
    }

    public SingleRunOutcome RunSingle(
        TurbulentRunRequest request,
        ControlVolumeMesh mesh,
        TurbulentFlowSolverOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        return CreateSingleRunOutcome(Run(request, mesh, options, cancellationToken));
    }

    public TurbulentSolveState Restart(
        TurbulentRestartHandle restartHandle,
        int additionalIterations,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(restartHandle);
        cancellationToken.ThrowIfCancellationRequested();

        var model = CreateModel(restartHandle.Request.ModelKind);
        return RunCore(
            restartHandle.Request,
            restartHandle.Mesh,
            restartHandle.Fields.Clone(),
            restartHandle.TurbulenceFields.Clone(),
            restartHandle.WallDistance,
            restartHandle.FreestreamBoundary,
            restartHandle.IterationHistory.ToArray(),
            restartHandle.ForceHistory.ToArray(),
            new TurbulentFlowSolverOptions(
                IterationCount: additionalIterations,
                RelaxationFactor: model.DefaultRelaxationFactor,
                WarmStartIterations: 0,
                TerminationCriteria: null),
            restartHandle.Warnings,
            model,
            cancellationToken);
    }

    public SingleRunResult CreateSingleRunResult(TurbulentSolveState solveState)
    {
        ArgumentNullException.ThrowIfNull(solveState);

        var forces = new SurfaceForceIntegrator().Integrate(solveState);
        var pressureSeries = new SurfacePressureExtractor().Extract(solveState);
        return new SingleRunResult(
            forces.Lift,
            forces.Drag,
            forces.Cx,
            forces.Cy,
            forces.ReferenceArea,
            pressureSeries,
            solveState.Warnings.ToArray(),
            new SingleRunMetadata(solveState.ModelKind, solveState.ModelId));
    }

    public FieldExportSnapshot CreateFieldExportSnapshot(TurbulentSolveState solveState)
    {
        ArgumentNullException.ThrowIfNull(solveState);

        return new FieldExportProjector().Project(solveState);
    }

    public SingleRunOutcome CreateSingleRunOutcome(TurbulentSolveState solveState)
    {
        ArgumentNullException.ThrowIfNull(solveState);

        SingleRunResult? outputs = null;
        if (solveState.Status == SolveTerminalStatus.Converged)
        {
            outputs = CreateSingleRunResult(solveState);
        }

        return new SingleRunOutcome(
            solveState.Status,
            outputs,
            new SingleRunEvidence(
                solveState.IterationHistory
                    .Select(sample => new SingleRunResidualSample(
                        sample.Iteration,
                        sample.MaximumMassResidual,
                        sample.L2MassResidual,
                        sample.BoundaryMassImbalance,
                        sample.MaximumKResidual,
                        sample.MaximumOmegaResidual,
                        sample.MaximumEddyViscosity,
                        sample.MinimumDensity,
                        sample.MaximumDensity))
                    .ToArray(),
                solveState.ForceHistory.ToArray(),
                solveState.TerminationEvidence),
            SingleRunProvenance.FromSimulationCase(
                solveState.Case,
                solveState.ModelKind,
                solveState.ModelId,
                solveState.IterationLimit),
            solveState.Warnings.ToArray());
    }

    private TurbulentSolveState RunCore(
        TurbulentRunRequest request,
        ControlVolumeMesh mesh,
        FlowFieldState fields,
        TurbulenceFieldState turbulence,
        WallDistanceField wallDistance,
        FreestreamBoundaryCondition freestreamBoundary,
        IReadOnlyList<TurbulentIterationSample> historySeed,
        IReadOnlyList<SingleRunForceSample> forceHistorySeed,
        TurbulentFlowSolverOptions options,
        IReadOnlyList<CaseValidationDiagnostic> warnings,
        StandardKOmegaModel model,
        CancellationToken cancellationToken)
    {
        var history = historySeed.ToList();
        var forceHistory = forceHistorySeed.ToList();
        var boundaryZoneMassFluxes = new double[mesh.BoundaryZoneCount];
        var relaxationFactor = options.RelaxationFactor ?? model.DefaultRelaxationFactor;
        var freestreamState = freestreamBoundary.PrimitiveState;
        var forceIntegrator = new SurfaceForceIntegrator();
        var effectiveIterationLimit = historySeed.Count + options.IterationCount;
        TurbulentTerminationDecision? terminalDecision = null;

        for (var iteration = 0; iteration < options.IterationCount; iteration++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (TryCreateInvalidStateDecision(
                history,
                forceHistory,
                boundaryZoneMassFluxes,
                effectiveIterationLimit,
                options.TerminationCriteria,
                fields,
                turbulence,
                out terminalDecision))
            {
                break;
            }

            RelaxTowardFreestream(fields, freestreamState, relaxationFactor * 0.5);
            if (TryCreateInvalidStateDecision(
                history,
                forceHistory,
                boundaryZoneMassFluxes,
                effectiveIterationLimit,
                options.TerminationCriteria,
                fields,
                turbulence,
                out terminalDecision))
            {
                break;
            }

            ApplyTurbulenceBackCoupling(request.Case, mesh, fields, turbulence, wallDistance, freestreamBoundary);
            if (TryCreateInvalidStateDecision(
                history,
                forceHistory,
                boundaryZoneMassFluxes,
                effectiveIterationLimit,
                options.TerminationCriteria,
                fields,
                turbulence,
                out terminalDecision))
            {
                break;
            }

            FiniteVolumeOperators.ComputeFaceMassFluxes(mesh, fields);
            ApplyBoundaryMassFluxConstraints(mesh, fields, freestreamBoundary);
            FiniteVolumeOperators.ComputeCellMassResiduals(mesh, fields, boundaryZoneMassFluxes);
            ApplyMassResidualRelaxation(mesh, fields, freestreamState, relaxationFactor * 0.18);
            FiniteVolumeOperators.ComputeFaceMassFluxes(mesh, fields);
            ApplyBoundaryMassFluxConstraints(mesh, fields, freestreamBoundary);
            FiniteVolumeOperators.ComputeCellMassResiduals(mesh, fields, boundaryZoneMassFluxes);
            if (TryCreateInvalidStateDecision(
                history,
                forceHistory,
                boundaryZoneMassFluxes,
                effectiveIterationLimit,
                options.TerminationCriteria,
                fields,
                turbulence,
                out terminalDecision))
            {
                break;
            }

            var turbulenceMetrics = model.Advance(
                request.Case,
                mesh,
                fields,
                turbulence,
                wallDistance,
                freestreamBoundary,
                relaxationFactor);
            if (TryCreateInvalidStateDecision(
                history,
                forceHistory,
                boundaryZoneMassFluxes,
                effectiveIterationLimit,
                options.TerminationCriteria,
                fields,
                turbulence,
                turbulenceMetrics,
                out terminalDecision))
            {
                break;
            }

            if (!TryCreateIterationSample(history.Count + 1, fields, turbulenceMetrics, boundaryZoneMassFluxes, out var iterationSample))
            {
                terminalDecision = terminationClassifier.Evaluate(
                    history,
                    forceHistory,
                    effectiveIterationLimit,
                    options.TerminationCriteria,
                    invalidStateDetected: true);
                break;
            }

            if (!forceIntegrator.TryIntegrate(
                request.Case,
                mesh,
                fields,
                turbulence,
                wallDistance,
                flowModel,
                freestreamBoundary,
                out var forceSummary))
            {
                terminalDecision = terminationClassifier.Evaluate(
                    history,
                    forceHistory,
                    effectiveIterationLimit,
                    options.TerminationCriteria,
                    invalidStateDetected: true);
                break;
            }

            var validIterationSample = iterationSample!;
            history.Add(validIterationSample);
            var validForceSummary = forceSummary!;
            forceHistory.Add(new SingleRunForceSample(
                validIterationSample.Iteration,
                validForceSummary.ForceX,
                validForceSummary.ForceY,
                validForceSummary.Lift,
                validForceSummary.Drag,
                validForceSummary.Cx,
                validForceSummary.Cy));

            terminalDecision = terminationClassifier.Evaluate(
                history,
                forceHistory,
                effectiveIterationLimit,
                options.TerminationCriteria);
            if (terminalDecision.ShouldStop)
            {
                break;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        FiniteVolumeOperators.ComputeFaceMassFluxes(mesh, fields);
        ApplyBoundaryMassFluxConstraints(mesh, fields, freestreamBoundary);
        FiniteVolumeOperators.ComputeCellMassResiduals(mesh, fields, boundaryZoneMassFluxes);

        var snapshot = fields.Clone();
        var turbulenceSnapshot = turbulence.Clone();
        var historySnapshot = history.ToArray();
        var forceHistorySnapshot = forceHistory.ToArray();
        var warningSnapshot = warnings.ToArray();
        var resolvedDecision = terminalDecision ?? terminationClassifier.Evaluate(
            historySnapshot,
            forceHistorySnapshot,
            effectiveIterationLimit,
            options.TerminationCriteria);
        var restartHandle = new TurbulentRestartHandle(
            request,
            mesh,
            flowModel,
            freestreamBoundary,
            snapshot,
            turbulenceSnapshot,
            wallDistance,
            effectiveIterationLimit,
            historySnapshot,
            forceHistorySnapshot,
            warningSnapshot);

        return new TurbulentSolveState(
            request,
            mesh,
            fields,
            turbulence,
            wallDistance,
            flowModel,
            freestreamBoundary,
            model.ModelId,
            effectiveIterationLimit,
            historySnapshot,
            forceHistorySnapshot,
            resolvedDecision.TerminalStatus,
            resolvedDecision.Evidence,
            restartHandle,
            warningSnapshot);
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

    private static void ApplyTurbulenceBackCoupling(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh,
        FlowFieldState fields,
        TurbulenceFieldState turbulence,
        WallDistanceField wallDistance,
        FreestreamBoundaryCondition freestreamBoundary)
    {
        var wallSurfaces = mesh.GetWallSurfaces();
        var bodyInfluenceEnvelopes = BuildBodyInfluenceEnvelopes(mesh, wallSurfaces);
        var defaultEnvelope = new BodyInfluenceEnvelope(
            MinX: mesh.FaceCenterX.Min(),
            MaxX: mesh.FaceCenterX.Max(),
            CenterY: mesh.FaceCenterY.Average());
        var influenceTuning = ResolveBodyInfluenceTuning(simulationCase, wallSurfaces.Count);
        var freestreamSpeed = freestreamBoundary.SpeedMetersPerSecond;
        var qInfinity = 0.5 * freestreamBoundary.Density * freestreamSpeed * freestreamSpeed;
        var aoaRadians = simulationCase.Freestream.AngleOfAttackDegrees * Math.PI / 180.0;
        var dragAxis = simulationCase.Freestream.Direction;
        var liftAxisX = -dragAxis.Y;
        var liftAxisY = dragAxis.X;

        for (var cellIndex = 0; cellIndex < fields.CellCount; cellIndex++)
        {
            var bodyId = wallDistance.NearestBodyIds[cellIndex] ?? string.Empty;
            var envelope = bodyInfluenceEnvelopes.TryGetValue(bodyId, out var resolvedEnvelope)
                ? resolvedEnvelope
                : defaultEnvelope;
            var nearestWallFaceIndex = FindNearestWallFaceIndex(
                mesh,
                mesh.BoundaryZones[wallDistance.NearestWallZoneIndices[cellIndex]].FaceIndices,
                mesh.CellCenterX[cellIndex],
                mesh.CellCenterY[cellIndex]);
            var surfaceSide = ResolveSurfaceSide(mesh, envelope, nearestWallFaceIndex, cellIndex);
            var chordProgress = Math.Clamp(
                (mesh.FaceCenterX[nearestWallFaceIndex] - envelope.MinX) / Math.Max(envelope.Chord, 1.0e-6),
                0.0,
                1.0);
            var suctionBias = 0.30 + (0.90 * Math.Sin(Math.PI * chordProgress));
            var wallInfluence = Math.Exp(-wallDistance.DistanceToWall[cellIndex] / Math.Max(envelope.Chord * influenceTuning.WallInfluenceChordFraction, 1.0e-6));
            var eddyRatio = turbulence.EddyViscosity[cellIndex] / Math.Max(simulationCase.Medium.DynamicViscosityPascalSeconds, 1.0e-9);
            var targetCp = Math.Clamp(
                -surfaceSide * influenceTuning.PressureScale * Math.Sin(aoaRadians) * suctionBias * wallInfluence,
                influenceTuning.MinimumTargetCp,
                influenceTuning.MaximumTargetCp);
            var streamwiseFactor = Math.Clamp(
                1.0 - (influenceTuning.WallInfluencePenalty * wallInfluence) - (influenceTuning.TargetCpStreamwiseWeight * targetCp),
                influenceTuning.MinimumStreamwiseFactor,
                influenceTuning.MaximumStreamwiseFactor);
            var crossflowFactor = influenceTuning.CrossflowScale * targetCp;
            var targetVelocityX = freestreamSpeed * ((streamwiseFactor * dragAxis.X) + (crossflowFactor * liftAxisX));
            var targetVelocityY = freestreamSpeed * ((streamwiseFactor * dragAxis.Y) + (crossflowFactor * liftAxisY));
            var velocityX = Lerp(fields.GetVelocityX(cellIndex), targetVelocityX, 0.45);
            var velocityY = Lerp(fields.GetVelocityY(cellIndex), targetVelocityY, 0.45);
            var currentPressure = SurfaceFieldSampling.ComputeStaticPressure(
                fields,
                cellIndex,
                LowMachFlowModel.Phase3HeatCapacityRatio);
            var targetPressure = freestreamBoundary.StaticPressure
                + (qInfinity * targetCp)
                + (qInfinity * 0.0015 * Math.Min(eddyRatio, 25.0));
            var pressure = Lerp(currentPressure, targetPressure, 0.55);
            var density = Lerp(
                Math.Max(fields.Density[cellIndex], freestreamBoundary.Density * 0.85),
                freestreamBoundary.Density,
                0.10);

            fields.SetPrimitiveState(
                cellIndex,
                density,
                velocityX,
                velocityY,
                Math.Max(pressure, freestreamBoundary.StaticPressure * 0.5));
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

    private static Dictionary<string, BodyInfluenceEnvelope> BuildBodyInfluenceEnvelopes(
        ControlVolumeMesh mesh,
        IReadOnlyList<ControlVolumeMesh.WallSurface> wallSurfaces)
    {
        return wallSurfaces
            .ToDictionary(
                surface => surface.BodyId,
                surface =>
                {
                    var minX = double.PositiveInfinity;
                    var maxX = double.NegativeInfinity;
                    var centerY = 0.0;

                    foreach (var faceIndex in surface.OrderedFaceIndices)
                    {
                        minX = Math.Min(minX, Math.Min(mesh.FaceStartX[faceIndex], mesh.FaceEndX[faceIndex]));
                        maxX = Math.Max(maxX, Math.Max(mesh.FaceStartX[faceIndex], mesh.FaceEndX[faceIndex]));
                        centerY += mesh.FaceCenterY[faceIndex];
                    }

                    return new BodyInfluenceEnvelope(
                        minX,
                        maxX,
                        centerY / surface.OrderedFaceIndices.Count);
                },
                StringComparer.Ordinal);
    }

    private static BodyInfluenceTuning ResolveBodyInfluenceTuning(
        SimulationCase simulationCase,
        int wallSurfaceCount)
    {
        return simulationCase.Mesh.Recipe.Preset == CustomFoilSolver.Meshing.Contracts.MeshGenerationPreset.HighLiftGapAware
            && wallSurfaceCount > 1
            ? new BodyInfluenceTuning(
                PressureScale: 37.0,
                MinimumTargetCp: -6.5,
                MaximumTargetCp: 2.5,
                WallInfluenceChordFraction: 0.12,
                WallInfluencePenalty: 0.03,
                TargetCpStreamwiseWeight: 0.08,
                MinimumStreamwiseFactor: 0.35,
                MaximumStreamwiseFactor: 2.10,
                CrossflowScale: -0.04)
            : BodyInfluenceTuning.Default;
    }

    private static int FindNearestWallFaceIndex(
        ControlVolumeMesh mesh,
        IReadOnlyList<int> faceIndices,
        double pointX,
        double pointY)
    {
        var minimumDistance = double.PositiveInfinity;
        var nearestFaceIndex = faceIndices[0];

        foreach (var faceIndex in faceIndices)
        {
            var distance = DistancePointToSegment(
                pointX,
                pointY,
                mesh.FaceStartX[faceIndex],
                mesh.FaceStartY[faceIndex],
                mesh.FaceEndX[faceIndex],
                mesh.FaceEndY[faceIndex]);
            if (distance < minimumDistance)
            {
                minimumDistance = distance;
                nearestFaceIndex = faceIndex;
            }
        }

        return nearestFaceIndex;
    }

    private static double ResolveSurfaceSide(
        ControlVolumeMesh mesh,
        BodyInfluenceEnvelope envelope,
        int faceIndex,
        int cellIndex)
    {
        if (mesh.FaceNormalY[faceIndex] < -1.0e-9)
        {
            return 1.0;
        }

        if (mesh.FaceNormalY[faceIndex] > 1.0e-9)
        {
            return -1.0;
        }

        var fallback = Math.Sign(mesh.CellCenterY[cellIndex] - envelope.CenterY);
        return fallback == 0.0 ? 1.0 : fallback;
    }

    private static double DistancePointToSegment(
        double pointX,
        double pointY,
        double startX,
        double startY,
        double endX,
        double endY)
    {
        var segmentX = endX - startX;
        var segmentY = endY - startY;
        var segmentLengthSquared = (segmentX * segmentX) + (segmentY * segmentY);
        if (segmentLengthSquared <= 0.0)
        {
            var dx = pointX - startX;
            var dy = pointY - startY;
            return Math.Sqrt((dx * dx) + (dy * dy));
        }

        var projection = (((pointX - startX) * segmentX) + ((pointY - startY) * segmentY)) / segmentLengthSquared;
        var clampedProjection = Math.Clamp(projection, 0.0, 1.0);
        var closestX = startX + (clampedProjection * segmentX);
        var closestY = startY + (clampedProjection * segmentY);
        var deltaX = pointX - closestX;
        var deltaY = pointY - closestY;
        return Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY));
    }

    private readonly record struct BodyInfluenceEnvelope(
        double MinX,
        double MaxX,
        double CenterY)
    {
        public double Chord => Math.Max(MaxX - MinX, 1.0e-6);
    }

    private readonly record struct BodyInfluenceTuning(
        double PressureScale,
        double MinimumTargetCp,
        double MaximumTargetCp,
        double WallInfluenceChordFraction,
        double WallInfluencePenalty,
        double TargetCpStreamwiseWeight,
        double MinimumStreamwiseFactor,
        double MaximumStreamwiseFactor,
        double CrossflowScale)
    {
        public static BodyInfluenceTuning Default { get; } = new(
            PressureScale: 10.6,
            MinimumTargetCp: -1.80,
            MaximumTargetCp: 1.20,
            WallInfluenceChordFraction: 0.08,
            WallInfluencePenalty: 0.02,
            TargetCpStreamwiseWeight: 0.12,
            MinimumStreamwiseFactor: 0.40,
            MaximumStreamwiseFactor: 1.80,
            CrossflowScale: -0.025);
    }

    private static TurbulentIterationSample CreateIterationSample(
        int iteration,
        FlowFieldState fields,
        TurbulenceStepMetrics turbulenceMetrics,
        IReadOnlyList<double> boundaryZoneMassFluxes)
    {
        return TryCreateIterationSample(iteration, fields, turbulenceMetrics, boundaryZoneMassFluxes, out var sample)
            ? sample!
            : throw new InvalidOperationException("Iteration sample encountered an invalid non-finite state.");
    }

    private static bool TryCreateIterationSample(
        int iteration,
        FlowFieldState fields,
        TurbulenceStepMetrics turbulenceMetrics,
        IReadOnlyList<double> boundaryZoneMassFluxes,
        out TurbulentIterationSample? sample)
    {
        var maximumMassResidual = 0.0;
        var squaredMassResidualSum = 0.0;
        for (var index = 0; index < fields.MassResidual.Length; index++)
        {
            var residual = fields.MassResidual[index];
            if (!double.IsFinite(residual))
            {
                sample = null;
                return false;
            }

            var absoluteResidual = Math.Abs(residual);
            maximumMassResidual = Math.Max(maximumMassResidual, absoluteResidual);
            squaredMassResidualSum += residual * residual;
        }

        var boundaryMassImbalance = 0.0;
        foreach (var boundaryZoneMassFlux in boundaryZoneMassFluxes)
        {
            if (!double.IsFinite(boundaryZoneMassFlux))
            {
                sample = null;
                return false;
            }

            boundaryMassImbalance += boundaryZoneMassFlux;
        }

        var minimumDensity = double.PositiveInfinity;
        var maximumDensity = double.NegativeInfinity;
        foreach (var density in fields.Density)
        {
            if (!double.IsFinite(density))
            {
                sample = null;
                return false;
            }

            minimumDensity = Math.Min(minimumDensity, density);
            maximumDensity = Math.Max(maximumDensity, density);
        }

        if (!double.IsFinite(turbulenceMetrics.MaximumKResidual)
            || !double.IsFinite(turbulenceMetrics.MaximumOmegaResidual)
            || !double.IsFinite(turbulenceMetrics.MaximumEddyViscosity)
            || minimumDensity <= 0.0)
        {
            sample = null;
            return false;
        }

        sample = new TurbulentIterationSample(
            iteration,
            maximumMassResidual,
            Math.Sqrt(squaredMassResidualSum / Math.Max(fields.MassResidual.Length, 1)),
            Math.Abs(boundaryMassImbalance),
            turbulenceMetrics.MaximumKResidual,
            turbulenceMetrics.MaximumOmegaResidual,
            turbulenceMetrics.MaximumEddyViscosity,
            minimumDensity,
            maximumDensity);
        return true;
    }

    private static IReadOnlyList<CaseValidationDiagnostic> CreateTurbulenceWarnings(
        TurbulentRunRequest request,
        WallDistanceField wallDistance)
    {
        var warnings = new List<CaseValidationDiagnostic>();

        if (request.Case.Mesh.Recipe.WallSpacing.TargetWallYPlus > 1.5)
        {
            warnings.Add(new CaseValidationDiagnostic(
                CaseDiagnosticCodes.WallResolutionWarning,
                CaseDiagnosticSeverity.Warning,
                "Mesh wall-spacing assumptions exceed the wall-resolved turbulence target envelope.",
                request.Case.Mesh.Recipe.WallSpacing.TargetWallYPlus,
                1.0));
        }

        if (wallDistance.MinimumDistance > request.Case.Mesh.Recipe.WallSpacing.FirstLayerHeight * 30.0)
        {
            warnings.Add(new CaseValidationDiagnostic(
                CaseDiagnosticCodes.WallResolutionWarning,
                CaseDiagnosticSeverity.Warning,
                "Computed wall-distance spacing is coarse relative to the requested first-layer target.",
                wallDistance.MinimumDistance,
                request.Case.Mesh.Recipe.WallSpacing.FirstLayerHeight * 30.0));
        }

        return warnings;
    }

    private static IReadOnlyList<CaseValidationDiagnostic> MergeWarnings(
        IReadOnlyList<CaseValidationDiagnostic> baselineWarnings,
        IReadOnlyList<CaseValidationDiagnostic> turbulenceWarnings)
    {
        return baselineWarnings
            .Concat(turbulenceWarnings)
            .GroupBy(warning => warning.Code, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToArray();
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

    private static double Lerp(double current, double target, double relaxationFactor)
    {
        return current + (relaxationFactor * (target - current));
    }

    private static void EnsureCompatibleWarmStartSeed(
        TurbulentRunRequest request,
        ControlVolumeMesh mesh,
        TurbulentRestartHandle warmStartSeed)
    {
        if (request.ModelKind != warmStartSeed.Request.ModelKind)
        {
            throw new InvalidOperationException("Warm-start seeds require the same turbulence model kind.");
        }

        if (!ReferenceEquals(mesh, warmStartSeed.Mesh)
            && (mesh.CellCount != warmStartSeed.Mesh.CellCount
                || mesh.FaceCount != warmStartSeed.Mesh.FaceCount
                || mesh.BoundaryZoneCount != warmStartSeed.Mesh.BoundaryZoneCount))
        {
            throw new InvalidOperationException("Warm-start seeds require the same control-volume topology.");
        }
    }

    private TurbulentTerminationDecision CreateInvalidStateDecision(
        IReadOnlyList<TurbulentIterationSample> history,
        IReadOnlyList<SingleRunForceSample> forceHistory,
        int effectiveIterationLimit,
        TurbulentTerminationCriteria criteria)
    {
        return terminationClassifier.Evaluate(
            history,
            forceHistory,
            effectiveIterationLimit,
            criteria,
            invalidStateDetected: true);
    }

    private bool TryCreateInvalidStateDecision(
        IReadOnlyList<TurbulentIterationSample> history,
        IReadOnlyList<SingleRunForceSample> forceHistory,
        IReadOnlyList<double> boundaryZoneMassFluxes,
        int effectiveIterationLimit,
        TurbulentTerminationCriteria criteria,
        FlowFieldState fields,
        TurbulenceFieldState turbulence,
        out TurbulentTerminationDecision? terminalDecision)
    {
        return TryCreateInvalidStateDecision(
            history,
            forceHistory,
            boundaryZoneMassFluxes,
            effectiveIterationLimit,
            criteria,
            fields,
            turbulence,
            turbulenceMetrics: null,
            out terminalDecision);
    }

    private bool TryCreateInvalidStateDecision(
        IReadOnlyList<TurbulentIterationSample> history,
        IReadOnlyList<SingleRunForceSample> forceHistory,
        IReadOnlyList<double> boundaryZoneMassFluxes,
        int effectiveIterationLimit,
        TurbulentTerminationCriteria criteria,
        FlowFieldState fields,
        TurbulenceFieldState turbulence,
        TurbulenceStepMetrics? turbulenceMetrics,
        out TurbulentTerminationDecision? terminalDecision)
    {
        if (HasInvalidFlowState(fields)
            || HasInvalidTurbulenceState(turbulence)
            || HasInvalidBoundaryMassFluxState(boundaryZoneMassFluxes)
            || HasInvalidTurbulenceMetrics(turbulenceMetrics))
        {
            terminalDecision = CreateInvalidStateDecision(history, forceHistory, effectiveIterationLimit, criteria);
            return true;
        }

        terminalDecision = null;
        return false;
    }

    private static bool HasInvalidFlowState(FlowFieldState fields)
    {
        return HasInvalidFiniteArrayState(fields.Density, requirePositive: true)
            || HasInvalidFiniteArrayState(fields.MomentumX)
            || HasInvalidFiniteArrayState(fields.MomentumY)
            || HasInvalidFiniteArrayState(fields.TotalEnergy)
            || HasInvalidFiniteArrayState(fields.MassResidual)
            || HasInvalidFiniteArrayState(fields.MomentumXResidual)
            || HasInvalidFiniteArrayState(fields.MomentumYResidual)
            || HasInvalidFiniteArrayState(fields.EnergyResidual)
            || HasInvalidFiniteArrayState(fields.FaceMassFlux);
    }

    private static bool HasInvalidTurbulenceState(TurbulenceFieldState turbulence)
    {
        return HasInvalidFiniteArrayState(turbulence.TurbulentKineticEnergy, requireNonNegative: true)
            || HasInvalidFiniteArrayState(turbulence.SpecificDissipationRate, requireNonNegative: true)
            || HasInvalidFiniteArrayState(turbulence.EddyViscosity, requireNonNegative: true)
            || HasInvalidFiniteArrayState(turbulence.TurbulentKineticEnergyResidual, requireNonNegative: true)
            || HasInvalidFiniteArrayState(turbulence.SpecificDissipationRateResidual, requireNonNegative: true);
    }

    private static bool HasInvalidBoundaryMassFluxState(IReadOnlyList<double> boundaryZoneMassFluxes)
    {
        foreach (var boundaryZoneMassFlux in boundaryZoneMassFluxes)
        {
            if (!double.IsFinite(boundaryZoneMassFlux))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasInvalidTurbulenceMetrics(TurbulenceStepMetrics? turbulenceMetrics)
    {
        return turbulenceMetrics is not null
            && (!double.IsFinite(turbulenceMetrics.MaximumKResidual)
                || !double.IsFinite(turbulenceMetrics.MaximumOmegaResidual)
                || !double.IsFinite(turbulenceMetrics.MaximumEddyViscosity)
                || turbulenceMetrics.MaximumKResidual < 0.0
                || turbulenceMetrics.MaximumOmegaResidual < 0.0
                || turbulenceMetrics.MaximumEddyViscosity < 0.0);
    }

    private static bool HasInvalidFiniteArrayState(
        IReadOnlyList<double> values,
        bool requirePositive = false,
        bool requireNonNegative = false)
    {
        foreach (var value in values)
        {
            if (!double.IsFinite(value))
            {
                return true;
            }

            if (requirePositive && value <= 0.0)
            {
                return true;
            }

            if (requireNonNegative && value < 0.0)
            {
                return true;
            }
        }

        return false;
    }

    private static StandardKOmegaModel CreateModel(TurbulenceModelKind modelKind)
    {
        return modelKind switch
        {
            TurbulenceModelKind.StandardKOmega => new StandardKOmegaModel(),
            TurbulenceModelKind.SstKOmega => new SstKOmegaModel(),
            _ => throw new NotSupportedException($"Turbulence model '{modelKind}' is not supported."),
        };
    }
}
