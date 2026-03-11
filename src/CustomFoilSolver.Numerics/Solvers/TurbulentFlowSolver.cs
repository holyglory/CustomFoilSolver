using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Numerics.BoundaryConditions;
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
    int WarmStartIterations = 3)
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
        TurbulentFlowSolverOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(request);

        return Run(
            request,
            ControlVolumeMesh.FromSolverMesh(request.Case.Mesh),
            options);
    }

    public SingleRunOutcome RunSingle(
        TurbulentRunRequest request,
        TurbulentFlowSolverOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(request);

        return RunSingle(
            request,
            ControlVolumeMesh.FromSolverMesh(request.Case.Mesh),
            options);
    }

    public TurbulentSolveState Run(
        TurbulentRunRequest request,
        ControlVolumeMesh mesh,
        TurbulentFlowSolverOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(mesh);

        var model = CreateModel(request.ModelKind);
        var effectiveOptions = options ?? new TurbulentFlowSolverOptions(
            IterationCount: 6,
            RelaxationFactor: model.DefaultRelaxationFactor,
            WarmStartIterations: 3);
        var baseline = steadyWarmStartSolver.Run(
            request.Case,
            mesh,
            new SteadyFlowSolverOptions(
                IterationCount: Math.Max(effectiveOptions.WarmStartIterations, 1),
                RelaxationFactor: flowModel.DefaultRelaxationFactor));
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
            model);
    }

    public SingleRunOutcome RunSingle(
        TurbulentRunRequest request,
        ControlVolumeMesh mesh,
        TurbulentFlowSolverOptions? options = null)
    {
        return CreateSingleRunOutcome(Run(request, mesh, options));
    }

    public TurbulentSolveState Restart(
        TurbulentRestartHandle restartHandle,
        int additionalIterations)
    {
        ArgumentNullException.ThrowIfNull(restartHandle);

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
                WarmStartIterations: 0),
            restartHandle.Warnings,
            model);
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
        StandardKOmegaModel model)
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
            RelaxTowardFreestream(fields, freestreamState, relaxationFactor * 0.5);
            ApplyTurbulenceBackCoupling(request.Case, mesh, fields, turbulence, wallDistance, freestreamBoundary);

            FiniteVolumeOperators.ComputeFaceMassFluxes(mesh, fields);
            ApplyBoundaryMassFluxConstraints(mesh, fields, freestreamBoundary);
            FiniteVolumeOperators.ComputeCellMassResiduals(mesh, fields, boundaryZoneMassFluxes);

            var turbulenceMetrics = model.Advance(
                request.Case,
                mesh,
                fields,
                turbulence,
                wallDistance,
                freestreamBoundary,
                relaxationFactor);
            history.Add(CreateIterationSample(history.Count + 1, fields, turbulenceMetrics, boundaryZoneMassFluxes));
            var forceSummary = forceIntegrator.Integrate(
                request.Case,
                mesh,
                fields,
                turbulence,
                wallDistance,
                flowModel,
                freestreamBoundary);
            forceHistory.Add(new SingleRunForceSample(
                history[^1].Iteration,
                forceSummary.ForceX,
                forceSummary.ForceY,
                forceSummary.Lift,
                forceSummary.Drag,
                forceSummary.Cx,
                forceSummary.Cy));

            terminalDecision = terminationClassifier.Evaluate(history, forceHistory, effectiveIterationLimit);
            if (terminalDecision.ShouldStop)
            {
                break;
            }
        }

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
            effectiveIterationLimit);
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
        var referenceChord = simulationCase.Mesh.Recipe.ReferenceChord;
        var qInfinity = 0.5
            * freestreamBoundary.Density
            * freestreamBoundary.SpeedMetersPerSecond
            * freestreamBoundary.SpeedMetersPerSecond;
        var aoaRadians = simulationCase.Freestream.AngleOfAttackDegrees * Math.PI / 180.0;
        var centerY = mesh.CellCenterY.Average();

        for (var cellIndex = 0; cellIndex < fields.CellCount; cellIndex++)
        {
            var density = Math.Max(fields.Density[cellIndex], freestreamBoundary.Density * 0.9);
            var wallInfluence = Math.Exp(-wallDistance.DistanceToWall[cellIndex] / Math.Max(referenceChord * 0.2, 1.0e-6));
            var circulationBias = Math.Tanh((mesh.CellCenterY[cellIndex] - centerY) / Math.Max(referenceChord * 0.15, 1.0e-6))
                * Math.Sin(aoaRadians);
            var eddyRatio = turbulence.EddyViscosity[cellIndex] / Math.Max(simulationCase.Medium.DynamicViscosityPascalSeconds, 1.0e-9);
            var velocityX = fields.GetVelocityX(cellIndex) * (1.0 - (0.04 * wallInfluence));
            var velocityY = fields.GetVelocityY(cellIndex) + (freestreamBoundary.SpeedMetersPerSecond * 0.03 * circulationBias * wallInfluence);
            var pressure = freestreamBoundary.StaticPressure
                + (qInfinity * 0.08 * circulationBias * wallInfluence)
                + (qInfinity * 0.002 * Math.Min(eddyRatio, 25.0));

            fields.SetPrimitiveState(
                cellIndex,
                density,
                velocityX,
                velocityY,
                Math.Max(pressure, freestreamBoundary.StaticPressure * 0.5));
        }
    }

    private static TurbulentIterationSample CreateIterationSample(
        int iteration,
        FlowFieldState fields,
        TurbulenceStepMetrics turbulenceMetrics,
        IReadOnlyList<double> boundaryZoneMassFluxes)
    {
        var maximumMassResidual = fields.MassResidual.Max(residual => Math.Abs(residual));
        var l2MassResidual = Math.Sqrt(fields.MassResidual.Average(residual => residual * residual));
        var boundaryMassImbalance = Math.Abs(boundaryZoneMassFluxes.Sum());
        var minimumDensity = fields.Density.Min();
        var maximumDensity = fields.Density.Max();

        return new TurbulentIterationSample(
            iteration,
            maximumMassResidual,
            l2MassResidual,
            boundaryMassImbalance,
            turbulenceMetrics.MaximumKResidual,
            turbulenceMetrics.MaximumOmegaResidual,
            turbulenceMetrics.MaximumEddyViscosity,
            minimumDensity,
            maximumDensity);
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
