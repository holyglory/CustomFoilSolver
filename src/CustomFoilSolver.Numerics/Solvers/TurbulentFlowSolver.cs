using System.Diagnostics;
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
    TurbulentTerminationCriteria? TerminationCriteria = null,
    RansNumericalControls? NumericalControls = null)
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

    public RansNumericalControls NumericalControls { get; } = NumericalControls ?? RansNumericalControls.Default;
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

        if (TryCreateUnsupportedRequestState(request, mesh, options, out var unsupportedState))
        {
            return unsupportedState;
        }

        var model = CreateModel(request.ModelKind);
        var effectiveOptions = options ?? new TurbulentFlowSolverOptions(
            IterationCount: 6,
            RelaxationFactor: model.DefaultRelaxationFactor,
            WarmStartIterations: 3,
            TerminationCriteria: null,
            NumericalControls: null);
        var baseline = steadyWarmStartSolver.Run(
            request.Case,
            mesh,
            new SteadyFlowSolverOptions(
                IterationCount: Math.Max(effectiveOptions.WarmStartIterations, 1),
                RelaxationFactor: 1.0,
                NumericalControls: ScaleControlsForWarmStart(
                    effectiveOptions.NumericalControls,
                    effectiveOptions.RelaxationFactor ?? flowModel.DefaultRelaxationFactor)),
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

        if (TryCreateUnsupportedRequestState(request, mesh, options, out var unsupportedState))
        {
            return unsupportedState;
        }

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
                        sample.MaximumDensity,
                        sample.MaximumMomentumXResidual,
                        sample.MaximumMomentumYResidual,
                        sample.MaximumPressureCorrection,
                        sample.MomentumXLinearSolve,
                        sample.MomentumYLinearSolve,
                        sample.PressureCorrectionLinearSolve,
                        sample.KLinearSolve,
                        sample.OmegaLinearSolve,
                        sample.PressureCorrectionSweepCount,
                        sample.IterationSolveMilliseconds,
                        sample.TransportScheme,
                        sample.MinimumGaugePressure,
                        sample.MaximumGaugePressure,
                        sample.PressureFloorHitCount,
                        sample.PressureFloorActiveCellCount,
                        sample.MinimumAppliedPressureCorrection,
                        sample.MaximumAppliedPressureCorrection))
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
        var forceIntegrator = new SurfaceForceIntegrator();
        var effectiveIterationLimit = historySeed.Count + options.IterationCount;
        TurbulentTerminationDecision? terminalDecision = null;
        var flowCore = new SegregatedFlowSolverCore(mesh, flowModel);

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

            var iterationStopwatch = Stopwatch.StartNew();
            var transportScheme = options.NumericalControls.EnableSecondOrderAfterStartup
                && iteration >= options.NumericalControls.StartupFirstOrderIterations
                    ? TransportDiscretizationKind.BoundedSecondOrderUpwind
                    : TransportDiscretizationKind.FirstOrderUpwind;
            var iterationControls = ResolveIterationControls(
                options.NumericalControls,
                history,
                freestreamBoundary);
            var flowMetrics = flowCore.Advance(
                request.Case,
                fields,
                freestreamBoundary,
                turbulence.EddyViscosity,
                iterationControls,
                relaxationFactor,
                useSecondOrder: transportScheme == TransportDiscretizationKind.BoundedSecondOrderUpwind);
            if (TryCreateInvalidStateDecision(
                history,
                forceHistory,
                Array.Empty<double>(),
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
                relaxationFactor,
                iterationControls,
                transportScheme,
                request.Initialization);
            if (TryCreateInvalidStateDecision(
                history,
                forceHistory,
                Array.Empty<double>(),
                effectiveIterationLimit,
                options.TerminationCriteria,
                fields,
                turbulence,
                turbulenceMetrics,
                out terminalDecision))
            {
                break;
            }

            iterationStopwatch.Stop();

            var flowMetricsWithElapsed = new SegregatedFlowIterationMetrics(
                flowMetrics.MaximumMassResidual,
                flowMetrics.L2MassResidual,
                flowMetrics.BoundaryMassImbalance,
                flowMetrics.MaximumMomentumXResidual,
                flowMetrics.MaximumMomentumYResidual,
                flowMetrics.MaximumPressureCorrection,
                flowMetrics.MinimumDensity,
                flowMetrics.MaximumDensity,
                flowMetrics.MomentumXLinearSolve,
                flowMetrics.MomentumYLinearSolve,
                flowMetrics.PressureCorrectionLinearSolve,
                flowMetrics.PressureCorrectionSweepCount,
                iterationStopwatch.Elapsed.TotalMilliseconds,
                flowMetrics.TransportScheme,
                flowMetrics.MinimumGaugePressure,
                flowMetrics.MaximumGaugePressure,
                flowMetrics.PressureFloorHitCount,
                flowMetrics.PressureFloorActiveCellCount,
                flowMetrics.MinimumAppliedPressureCorrection,
                flowMetrics.MaximumAppliedPressureCorrection);

            if (!TryCreateIterationSample(
                history.Count + 1,
                flowMetricsWithElapsed,
                turbulenceMetrics,
                out var iterationSample))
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

    private static TurbulentIterationSample CreateIterationSample(
        int iteration,
        SegregatedFlowIterationMetrics flowMetrics,
        TurbulenceStepMetrics turbulenceMetrics)
    {
        return TryCreateIterationSample(iteration, flowMetrics, turbulenceMetrics, out var sample)
            ? sample!
            : throw new InvalidOperationException("Iteration sample encountered an invalid non-finite state.");
    }

    private static bool TryCreateIterationSample(
        int iteration,
        SegregatedFlowIterationMetrics flowMetrics,
        TurbulenceStepMetrics turbulenceMetrics,
        out TurbulentIterationSample? sample)
    {
        if (!double.IsFinite(turbulenceMetrics.MaximumKResidual)
            || !double.IsFinite(turbulenceMetrics.MaximumOmegaResidual)
            || !double.IsFinite(turbulenceMetrics.MaximumEddyViscosity))
        {
            sample = null;
            return false;
        }

        sample = new TurbulentIterationSample(
            iteration,
            flowMetrics.MaximumMassResidual,
            flowMetrics.L2MassResidual,
            Math.Abs(flowMetrics.BoundaryMassImbalance),
            turbulenceMetrics.MaximumKResidual,
            turbulenceMetrics.MaximumOmegaResidual,
            turbulenceMetrics.MaximumEddyViscosity,
            flowMetrics.MinimumDensity,
            flowMetrics.MaximumDensity,
            flowMetrics.MaximumMomentumXResidual,
            flowMetrics.MaximumMomentumYResidual,
            flowMetrics.MaximumPressureCorrection,
            flowMetrics.MomentumXLinearSolve,
            flowMetrics.MomentumYLinearSolve,
            flowMetrics.PressureCorrectionLinearSolve,
            turbulenceMetrics.KLinearSolve,
            turbulenceMetrics.OmegaLinearSolve,
            flowMetrics.PressureCorrectionSweepCount,
            flowMetrics.IterationSolveMilliseconds,
            flowMetrics.TransportScheme,
            flowMetrics.MinimumGaugePressure,
            flowMetrics.MaximumGaugePressure,
            flowMetrics.PressureFloorHitCount,
            flowMetrics.PressureFloorActiveCellCount,
            flowMetrics.MinimumAppliedPressureCorrection,
            flowMetrics.MaximumAppliedPressureCorrection);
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

    private bool TryCreateUnsupportedRequestState(
        TurbulentRunRequest request,
        ControlVolumeMesh mesh,
        TurbulentFlowSolverOptions? options,
        out TurbulentSolveState unsupportedState)
    {
        var diagnostics = new List<CaseValidationDiagnostic>();
        if (request.FlowRegime != FlowRegimeKind.SteadyRans)
        {
            diagnostics.Add(new CaseValidationDiagnostic(
                CaseDiagnosticCodes.UnsupportedFlowRegimeError,
                CaseDiagnosticSeverity.Error,
                $"Flow regime '{request.FlowRegime}' is declared in the contract surface but is not implemented by the steady RANS solver core."));
        }

        if (request.TransitionModel != TransitionModelKind.None)
        {
            diagnostics.Add(new CaseValidationDiagnostic(
                CaseDiagnosticCodes.UnsupportedTransitionModelError,
                CaseDiagnosticSeverity.Error,
                $"Transition model '{request.TransitionModel}' is declared in the contract surface but is not implemented by the steady RANS solver core."));
        }

        if (diagnostics.Count == 0)
        {
            unsupportedState = null!;
            return false;
        }

        var effectiveOptions = options ?? new TurbulentFlowSolverOptions();
        var model = CreateModel(request.ModelKind);
        var freestreamBoundary = FreestreamBoundaryCondition.Create(mesh, request.Case, flowModel);
        var fields = FlowFieldState.Allocate(mesh);
        fields.FillUniformPrimitiveState(
            freestreamBoundary.Density,
            freestreamBoundary.VelocityX,
            freestreamBoundary.VelocityY,
            freestreamBoundary.StaticPressure);
        var wallDistance = WallDistanceField.Build(mesh);
        var turbulence = model.Initialize(
            request.Case,
            mesh,
            fields,
            wallDistance,
            freestreamBoundary,
            request.Initialization);
        var warnings = MergeWarnings(
            flowModel.CreateSolveWarnings(request.Case),
            diagnostics);
        var evidence = new SingleRunTerminationEvidence(
            SolveTerminalStatus.Diverged,
            diagnostics[0].Code,
            ResidualWindow: 0,
            ForceWindow: 0,
            MinimumIterationsSatisfied: false,
            ResidualImprovementRatio: null,
            MaximumRecentForceDelta: null,
            RunawayGrowthRatio: null,
            TriggerIteration: 1);
        var restartHandle = new TurbulentRestartHandle(
            request,
            mesh,
            flowModel,
            freestreamBoundary,
            fields.Clone(),
            turbulence.Clone(),
            wallDistance,
            effectiveOptions.IterationCount,
            [],
            [],
            warnings);

        unsupportedState = new TurbulentSolveState(
            request,
            mesh,
            fields,
            turbulence,
            wallDistance,
            flowModel,
            freestreamBoundary,
            model.ModelId,
            effectiveOptions.IterationCount,
            [],
            [],
            SolveTerminalStatus.Diverged,
            evidence,
            restartHandle,
            warnings);
        return true;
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

    private static RansNumericalControls ScaleControlsForWarmStart(
        RansNumericalControls controls,
        double warmStartScale)
    {
        var scale = Math.Clamp(warmStartScale, 0.05, 1.0);
        return new RansNumericalControls(
            PressureRelaxation: Math.Clamp(controls.PressureRelaxation * scale, 0.05, 1.0),
            MomentumRelaxation: Math.Clamp(controls.MomentumRelaxation * scale, 0.05, 1.0),
            TurbulenceRelaxation: Math.Clamp(controls.TurbulenceRelaxation * scale, 0.05, 1.0),
            FlowPseudoTimeScale: controls.FlowPseudoTimeScale,
            TurbulencePseudoTimeScale: controls.TurbulencePseudoTimeScale,
            LinearSolverTolerance: controls.LinearSolverTolerance,
            LinearSolverMaximumIterations: controls.LinearSolverMaximumIterations,
            PressureCorrectionTolerance: controls.PressureCorrectionTolerance,
            MaximumPressureCorrectionIterations: controls.MaximumPressureCorrectionIterations,
            StartupFirstOrderIterations: controls.StartupFirstOrderIterations,
            EnableSecondOrderAfterStartup: controls.EnableSecondOrderAfterStartup);
    }

    private static RansNumericalControls ResolveIterationControls(
        RansNumericalControls controls,
        IReadOnlyList<TurbulentIterationSample> history,
        FreestreamBoundaryCondition freestreamBoundary)
    {
        if (history.Count == 0)
        {
            return controls;
        }

        var previous = history[^1];
        var dynamicPressure = 0.5
            * freestreamBoundary.Density
            * freestreamBoundary.SpeedMetersPerSecond
            * freestreamBoundary.SpeedMetersPerSecond;
        var pressureCorrectionThreshold = Math.Max(5_000.0, 12.0 * dynamicPressure);
        var overloadRatio = previous.MaximumPressureCorrection / pressureCorrectionThreshold;
        var pressureFloorTriggered = previous.PressureFloorHitCount > 0 || previous.PressureFloorActiveCellCount > 0;
        if (overloadRatio <= 1.0 && !pressureFloorTriggered)
        {
            return controls;
        }

        var pressureScale = pressureFloorTriggered
            ? 0.35
            : Math.Clamp(1.0 / overloadRatio, 0.35, 1.0);
        return new RansNumericalControls(
            PressureRelaxation: Math.Clamp(controls.PressureRelaxation * pressureScale, 0.05, 1.0),
            MomentumRelaxation: controls.MomentumRelaxation,
            TurbulenceRelaxation: controls.TurbulenceRelaxation,
            FlowPseudoTimeScale: controls.FlowPseudoTimeScale,
            TurbulencePseudoTimeScale: controls.TurbulencePseudoTimeScale,
            LinearSolverTolerance: controls.LinearSolverTolerance,
            LinearSolverMaximumIterations: controls.LinearSolverMaximumIterations,
            PressureCorrectionTolerance: controls.PressureCorrectionTolerance,
            MaximumPressureCorrectionIterations: controls.MaximumPressureCorrectionIterations,
            StartupFirstOrderIterations: controls.StartupFirstOrderIterations,
            EnableSecondOrderAfterStartup: controls.EnableSecondOrderAfterStartup);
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
