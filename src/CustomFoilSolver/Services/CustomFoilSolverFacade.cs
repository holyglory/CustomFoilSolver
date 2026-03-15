using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Polar;
using CustomFoilSolver.Pipeline;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Visualization;

namespace CustomFoilSolver.Services;

public class CustomFoilSolverFacade : ICustomFoilSolver
{
    private const int SingleCaseMilestoneCount = 5;
    private const double PathDependenceCoefficientTolerance = 0.005;

    private readonly GeometryImporter geometryImporter;
    private readonly SectionMesher sectionMesher;
    private readonly TurbulentFlowSolver turbulentFlowSolver;

    public CustomFoilSolverFacade(
        GeometryImporter? geometryImporter = null,
        SectionMesher? sectionMesher = null,
        TurbulentFlowSolver? turbulentFlowSolver = null)
    {
        this.geometryImporter = geometryImporter ?? new GeometryImporter(new SeligParser());
        this.sectionMesher = sectionMesher ?? new SectionMesher();
        this.turbulentFlowSolver = turbulentFlowSolver ?? new TurbulentFlowSolver();
    }

    public Task<SingleCaseSolveResult> RunSingleAsync(
        SingleCaseSolveRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run(
            () => RunSingleCore(request, progress, cancellationToken),
            cancellationToken);
    }

    public Task<PolarSweepRunResult> RunPolarAsync(
        PolarSweepRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run(
            () => RunPolarCore(request, progress, cancellationToken),
            cancellationToken);
    }

    public Task<FieldExportResult> ExportSingleCaseAsync(
        SingleCaseFieldExportRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run(
            () => ExportSingleCaseCore(request, progress, cancellationToken),
            cancellationToken);
    }

    public Task<SingleCaseVisualizationResult> RunSingleVisualizationAsync(
        SingleCaseVisualizationRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run(
            () => RunSingleVisualizationCore(request, progress, cancellationToken),
            cancellationToken);
    }

    public Task<SingleCaseMeshVisualizationResult> ExportSingleMeshVisualizationAsync(
        SingleCaseMeshVisualizationRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run(
            () => ExportSingleMeshVisualizationCore(request, progress, cancellationToken),
            cancellationToken);
    }

    public Task<BenchmarkCaseRunResult> RunBenchmarkCaseAsync(
        string caseId,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run(
            () => new BenchmarkRunner(this).RunCase(caseId, progress, cancellationToken),
            cancellationToken);
    }

    public Task<BenchmarkConvergenceStudyResult> RunBenchmarkConvergenceAsync(
        string caseId,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run(
            () => new BenchmarkConvergenceRunner(this).RunStudy(caseId, progress, cancellationToken),
            cancellationToken);
    }

    public Task<BenchmarkVisualizationArtifacts> ExportBenchmarkVisualizationAsync(
        string caseId,
        string outputRoot,
        VisualizationRequestOptions? options = null,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRoot);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run(
            () => new BenchmarkVisualizationArtifactWriter(this).WriteCaseArtifacts(caseId, outputRoot, options, progress, cancellationToken),
            cancellationToken);
    }

    public Task<BlockingBenchmarkSuiteResult> RunBlockingBenchmarkSuiteAsync(
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run(
            () => new BlockingBenchmarkSuiteRunner(this).RunAsync(progress, cancellationToken),
            cancellationToken);
    }

    internal PreparedRunArtifacts Prepare(
        GeometryImportRequest geometryRequest,
        MeshGenerationPreset meshPreset,
        MeshGenerationOverrides? meshOverrides,
        MeshOperatingPointHint? meshOperatingPointHint,
        IProgress<SolverProgress>? progress,
        CancellationToken cancellationToken,
        out GeometryImportResult? geometryResult,
        out MeshGenerationResult? meshResult)
    {
        ArgumentNullException.ThrowIfNull(geometryRequest);

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.ImportingGeometry, 1, "Importing geometry.");
        geometryResult = geometryImporter.Import(geometryRequest);
        if (!geometryResult.Accepted || geometryResult.Geometry is null)
        {
            meshResult = null;
            return null!;
        }

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.GeneratingMesh, 2, "Generating mesh.");
        var meshRequest = new MeshGenerationRequest(
            geometryResult.Geometry,
            meshPreset,
            meshOverrides,
            meshOperatingPointHint);
        meshResult = sectionMesher.Generate(meshRequest, cancellationToken);
        if (!meshResult.Accepted || meshResult.Mesh is null)
        {
            return null!;
        }

        cancellationToken.ThrowIfCancellationRequested();
        var topology = ControlVolumeMesh.FromSolverMesh(meshResult.Mesh, cancellationToken);
        return new PreparedRunArtifacts(geometryResult, meshResult, topology);
    }

    protected virtual TurbulentSolveState RunPreparedSolve(
        TurbulentRunRequest request,
        ControlVolumeMesh topology,
        TurbulentFlowSolverOptions? options,
        TurbulentRestartHandle? warmStartSeed,
        CancellationToken cancellationToken)
    {
        return warmStartSeed is null
            ? turbulentFlowSolver.Run(request, topology, options, cancellationToken)
            : turbulentFlowSolver.RunWarmStarted(request, topology, warmStartSeed, options, cancellationToken);
    }

    protected virtual SingleRunOutcome RunPreparedSingle(
        TurbulentRunRequest request,
        ControlVolumeMesh topology,
        TurbulentFlowSolverOptions? options,
        CancellationToken cancellationToken)
    {
        return turbulentFlowSolver.CreateSingleRunOutcome(
            RunPreparedSolve(
                request,
                topology,
                options,
            warmStartSeed: null,
            cancellationToken));
    }

    internal PreparedBenchmarkPointExecution RunPreparedBenchmarkPoint(
        PreparedRunArtifacts prepared,
        WorkingMediumDefinition medium,
        double speedMetersPerSecond,
        double angleOfAttackDegrees,
        TurbulenceModelKind modelKind,
        TurbulenceInitializationPolicy? initialization,
        TurbulentFlowSolverOptions? options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentNullException.ThrowIfNull(medium);
        cancellationToken.ThrowIfCancellationRequested();

        var preflight = SimulationCase.TryCreate(
            prepared.Mesh.Mesh!,
            medium,
            new FreestreamDefinition(speedMetersPerSecond, angleOfAttackDegrees));
        if (!preflight.Accepted || preflight.Case is null)
        {
            return new PreparedBenchmarkPointExecution(
                new SingleCaseSolveResult.CaseRejected(prepared.Geometry, prepared.Mesh, preflight),
                SolveState: null,
                Outcome: null,
                ComparisonOutputs: null);
        }

        var runRequest = TurbulentRunRequest.Create(
            preflight.Case,
            modelKind,
            initialization);
        var solveState = RunPreparedSolve(
            runRequest,
            prepared.Topology,
            options,
            warmStartSeed: null,
            cancellationToken);
        var outcome = turbulentFlowSolver.CreateSingleRunOutcome(solveState);
        var comparisonOutputs = outcome.Outputs ?? turbulentFlowSolver.CreateSingleRunResult(solveState);

        return new PreparedBenchmarkPointExecution(
            CreateCompletedResult(preflight.Diagnostics.Warnings, outcome),
            solveState,
            outcome,
            comparisonOutputs);
    }

    private SingleCaseSolveResult RunSingleCore(
        SingleCaseSolveRequest request,
        IProgress<SolverProgress>? progress,
        CancellationToken cancellationToken)
    {
        var prepared = Prepare(
            request.Geometry,
            request.MeshPreset,
            request.MeshOverrides,
            request.MeshOperatingPointHint,
            progress,
            cancellationToken,
            out var geometryResult,
            out var meshResult);
        if (prepared is null)
        {
            return meshResult is not null
                ? new SingleCaseSolveResult.MeshRejected(geometryResult!, meshResult)
                : new SingleCaseSolveResult.GeometryRejected(geometryResult!);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.ValidatingCase, 3, "Validating flow case.");
        var preflight = SimulationCase.TryCreate(
            prepared.Mesh.Mesh!,
            request.Medium,
            request.Freestream);
        if (!preflight.Accepted || preflight.Case is null)
        {
            return new SingleCaseSolveResult.CaseRejected(prepared.Geometry, prepared.Mesh, preflight);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.Solving, 4, "Running turbulence solve.");
        var runRequest = TurbulentRunRequest.Create(
            preflight.Case,
            request.ModelKind,
            request.Initialization,
            request.FlowRegime,
            request.TransitionModel);
        var outcome = RunPreparedSingle(
            runRequest,
            prepared.Topology,
            request.SolverOptions,
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.AssemblingResult, 5, "Assembling result.");

        return CreateCompletedResult(preflight.Diagnostics.Warnings, outcome);
    }

    private FieldExportResult ExportSingleCaseCore(
        SingleCaseFieldExportRequest request,
        IProgress<SolverProgress>? progress,
        CancellationToken cancellationToken)
    {
        var prepared = Prepare(
            request.Geometry,
            request.MeshPreset,
            request.MeshOverrides,
            request.MeshOperatingPointHint,
            progress,
            cancellationToken,
            out var geometryResult,
            out var meshResult);
        if (prepared is null)
        {
            return meshResult is not null
                ? new FieldExportResult.MeshRejected(geometryResult!, meshResult)
                : new FieldExportResult.GeometryRejected(geometryResult!);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.ValidatingCase, 3, "Validating flow case.");
        var preflight = SimulationCase.TryCreate(
            prepared.Mesh.Mesh!,
            request.Medium,
            request.Freestream);
        if (!preflight.Accepted || preflight.Case is null)
        {
            return new FieldExportResult.CaseRejected(prepared.Geometry, prepared.Mesh, preflight);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.Solving, 4, "Running turbulence solve.");
        var runRequest = TurbulentRunRequest.Create(
            preflight.Case,
            request.ModelKind,
            request.Initialization,
            request.FlowRegime,
            request.TransitionModel);
        var solveState = RunPreparedSolve(
            runRequest,
            prepared.Topology,
            request.SolverOptions,
            warmStartSeed: null,
            cancellationToken);
        var outcome = turbulentFlowSolver.CreateSingleRunOutcome(solveState);
        var warnings = MergeWarnings(preflight.Diagnostics.Warnings, outcome.Warnings);

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.AssemblingResult, 5, "Writing field export artifacts.");

        if (outcome.Status != SolveTerminalStatus.Converged || outcome.Outputs is null)
        {
            return new FieldExportResult.NotConverged(outcome.Status, warnings, outcome);
        }

        var snapshot = turbulentFlowSolver.CreateFieldExportSnapshot(solveState);
        var artifacts = new FieldExportWriter().Write(
            snapshot,
            request.OutputRoot,
            request.ExportId ?? request.Geometry.SectionName ?? "single-case");

        return new FieldExportResult.Completed(
            artifacts,
            outcome.Outputs,
            warnings,
            outcome);
    }

    private SingleCaseVisualizationResult RunSingleVisualizationCore(
        SingleCaseVisualizationRequest request,
        IProgress<SolverProgress>? progress,
        CancellationToken cancellationToken)
    {
        var prepared = Prepare(
            request.Solve.Geometry,
            request.Solve.MeshPreset,
            request.Solve.MeshOverrides,
            request.Solve.MeshOperatingPointHint,
            progress,
            cancellationToken,
            out var geometryResult,
            out var meshResult);
        if (prepared is null)
        {
            return meshResult is not null
                ? new SingleCaseVisualizationResult.MeshRejected(geometryResult!, meshResult)
                : new SingleCaseVisualizationResult.GeometryRejected(geometryResult!);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.ValidatingCase, 3, "Validating flow case.");
        var preflight = SimulationCase.TryCreate(
            prepared.Mesh.Mesh!,
            request.Solve.Medium,
            request.Solve.Freestream);
        if (!preflight.Accepted || preflight.Case is null)
        {
            return new SingleCaseVisualizationResult.CaseRejected(prepared.Geometry, prepared.Mesh, preflight);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.Solving, 4, "Running turbulence solve.");
        var runRequest = TurbulentRunRequest.Create(
            preflight.Case,
            request.Solve.ModelKind,
            request.Solve.Initialization,
            request.Solve.FlowRegime,
            request.Solve.TransitionModel);
        var solveState = RunPreparedSolve(
            runRequest,
            prepared.Topology,
            request.Solve.SolverOptions,
            warmStartSeed: null,
            cancellationToken);
        var outcome = turbulentFlowSolver.CreateSingleRunOutcome(solveState);
        var warnings = MergeWarnings(preflight.Diagnostics.Warnings, outcome.Warnings);
        var requestedQuality = request.Visualization.ResolveRealizedQuality();

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.AssemblingResult, 5, "Assembling visualization result.");
        if (outcome.Status != SolveTerminalStatus.Converged || outcome.Outputs is null)
        {
            return new SingleCaseVisualizationResult.NotConverged(
                outcome.Status,
                requestedQuality,
                warnings,
                outcome);
        }

        var snapshot = turbulentFlowSolver.CreateFieldExportSnapshot(solveState);
        var visualization = new FieldGridSampler().Sample(snapshot, request.Visualization, out var realizedQuality);
        var artifacts = new VisualizationArtifactWriter().Write(
            visualization,
            request.OutputRoot,
            request.ArtifactId ?? request.Solve.Geometry.SectionName ?? "single-case",
            realizedQuality);

        return new SingleCaseVisualizationResult.Completed(
            visualization,
            artifacts,
            realizedQuality,
            outcome.Outputs,
            warnings,
            outcome);
    }

    private SingleCaseMeshVisualizationResult ExportSingleMeshVisualizationCore(
        SingleCaseMeshVisualizationRequest request,
        IProgress<SolverProgress>? progress,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.ImportingGeometry, 1, "Importing geometry.");
        var geometryResult = geometryImporter.Import(request.Geometry);
        if (!geometryResult.Accepted || geometryResult.Geometry is null)
        {
            return new SingleCaseMeshVisualizationResult.GeometryRejected(geometryResult);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.GeneratingMesh, 2, "Generating mesh.");
        var meshRequest = new MeshGenerationRequest(
            geometryResult.Geometry,
            request.MeshPreset,
            request.MeshOverrides,
            request.MeshOperatingPointHint);
        var meshResult = sectionMesher.Generate(meshRequest, cancellationToken);
        if (meshResult.Mesh is null)
        {
            return new SingleCaseMeshVisualizationResult.MeshRejected(geometryResult, meshResult);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.AssemblingResult, 5, "Writing mesh visualization artifacts.");
        var artifactId = request.ArtifactId ?? request.Geometry.SectionName ?? "mesh-review";
        var bundle = new MeshVisualizationArtifactWriter().Write(
            meshResult.Mesh,
            meshResult,
            request.Visualization,
            request.OutputRoot,
            artifactId);

        return meshResult.Accepted
            ? new SingleCaseMeshVisualizationResult.Completed(geometryResult, meshResult, bundle.Artifacts, bundle.Summary)
            : new SingleCaseMeshVisualizationResult.MeshRejected(geometryResult, meshResult, bundle.Artifacts, bundle.Summary);
    }

    private PolarSweepRunResult RunPolarCore(
        PolarSweepRequest request,
        IProgress<SolverProgress>? progress,
        CancellationToken cancellationToken)
    {
        var prepared = Prepare(
            request.Geometry,
            request.MeshPreset,
            request.MeshOverrides,
            request.MeshOperatingPointHint,
            progress,
            cancellationToken,
            out var geometryResult,
            out var meshResult);
        if (prepared is null)
        {
            return meshResult is not null
                ? new PolarSweepRunResult(
                    Points: [],
                    SetupFailure: new SingleCaseSolveResult.MeshRejected(geometryResult!, meshResult))
                : new PolarSweepRunResult(
                    Points: [],
                    SetupFailure: new SingleCaseSolveResult.GeometryRejected(geometryResult!));
        }

        var orderedPoints = CreateExecutionOrder(request.AnglesOfAttackDegrees, request.ExecutionOrder);
        var points = new PolarSweepPointResult[request.AnglesOfAttackDegrees.Count];
        ConvergedWarmStartSeed? lastConvergedSeed = null;
        var nextExecutionIndex = 0;

        foreach (var point in orderedPoints)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var executedPoint = ExecuteSweepPoint(
                request,
                prepared,
                point,
                lastConvergedSeed,
                ref nextExecutionIndex,
                progress,
                cancellationToken);
            points[point.PointIndex] = executedPoint.Result;
            if (executedPoint.ConvergedSeed is not null)
            {
                lastConvergedSeed = executedPoint.ConvergedSeed;
            }
        }

        var replayCheckedPoints = ApplyPathDependenceChecks(
            request,
            prepared,
            points,
            cancellationToken);
        var polar = new PolarAssembler().Build(replayCheckedPoints);

        return new PolarSweepRunResult(
            replayCheckedPoints,
            Polar: polar);
    }

    private static SingleCaseSolveResult.Completed CreateCompletedResult(
        IReadOnlyList<CaseValidationDiagnostic> preflightWarnings,
        SingleRunOutcome outcome)
    {
        return new SingleCaseSolveResult.Completed(
            outcome.Status,
            outcome.Outputs,
            MergeWarnings(preflightWarnings, outcome.Warnings),
            outcome);
    }

    private static IReadOnlyList<CaseValidationDiagnostic> MergeWarnings(
        IReadOnlyList<CaseValidationDiagnostic> preflightWarnings,
        IReadOnlyList<CaseValidationDiagnostic> runtimeWarnings)
    {
        return preflightWarnings
            .Concat(runtimeWarnings)
            .ToArray();
    }

    private static void Report(
        IProgress<SolverProgress>? progress,
        SolverProgressStage stage,
        int completedMilestones,
        string message,
        PolarSweepPointReference? point = null,
        int? executionIndex = null,
        int? attemptNumber = null)
    {
        progress?.Report(new SolverProgress(
            stage,
            completedMilestones,
            SingleCaseMilestoneCount,
            message,
            point?.PointIndex,
            point?.PointCount,
            point?.AngleOfAttackDegrees,
            executionIndex,
            attemptNumber));
    }

    private ExecutedSweepPoint ExecuteSweepPoint(
        PolarSweepRequest request,
        PreparedRunArtifacts prepared,
        PolarSweepPointReference point,
        ConvergedWarmStartSeed? lastConvergedSeed,
        ref int nextExecutionIndex,
        IProgress<SolverProgress>? progress,
        CancellationToken cancellationToken)
    {
        var attemptCount = 0;
        var firstExecutionIndex = -1;
        var finalExecutionIndex = -1;
        var warmStartAttempted = false;
        var initialWarmStartSourcePointIndex = default(int?);
        var initialWarmStartSourceExecutionIndex = default(int?);
        var retriedCold = false;
        SingleCaseSolveResult finalResult;
        TurbulentSolveState? convergedState = null;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            attemptCount++;
            finalExecutionIndex = nextExecutionIndex++;
            if (firstExecutionIndex < 0)
            {
                firstExecutionIndex = finalExecutionIndex;
            }

            var useWarmStart = attemptCount == 1
                && request.WarmStartMode == PolarSweepWarmStartMode.LastConvergedPoint
                && lastConvergedSeed is not null;
            if (useWarmStart)
            {
                warmStartAttempted = true;
                initialWarmStartSourcePointIndex = lastConvergedSeed!.Point.PointIndex;
                initialWarmStartSourceExecutionIndex = lastConvergedSeed.Execution.FinalExecutionIndex;
            }

            Report(
                progress,
                SolverProgressStage.ValidatingCase,
                3,
                $"Validating sweep point {point.PointIndex + 1} of {point.PointCount} (execution {finalExecutionIndex + 1}, attempt {attemptCount}).",
                point,
                finalExecutionIndex,
                attemptNumber: attemptCount);

            var preflight = SimulationCase.TryCreate(
                prepared.Mesh.Mesh!,
                request.Medium,
                new FreestreamDefinition(request.SpeedMetersPerSecond, point.AngleOfAttackDegrees));
            if (!preflight.Accepted || preflight.Case is null)
            {
                finalResult = new SingleCaseSolveResult.CaseRejected(prepared.Geometry, prepared.Mesh, preflight);
                break;
            }

            Report(
                progress,
                SolverProgressStage.Solving,
                4,
                $"Solving sweep point {point.PointIndex + 1} of {point.PointCount} (execution {finalExecutionIndex + 1}, attempt {attemptCount}).",
                point,
                finalExecutionIndex,
                attemptNumber: attemptCount);

            var runRequest = TurbulentRunRequest.Create(
                preflight.Case,
                request.ModelKind,
                request.Initialization);
            var solveState = RunPreparedSolve(
                runRequest,
                prepared.Topology,
                request.SolverOptions,
                useWarmStart ? lastConvergedSeed?.RestartHandle : null,
                cancellationToken);
            var outcome = turbulentFlowSolver.CreateSingleRunOutcome(solveState);

            Report(
                progress,
                SolverProgressStage.AssemblingResult,
                5,
                $"Completed sweep point {point.PointIndex + 1} of {point.PointCount} (execution {finalExecutionIndex + 1}, attempt {attemptCount}).",
                point,
                finalExecutionIndex,
                attemptNumber: attemptCount);

            finalResult = CreateCompletedResult(preflight.Diagnostics.Warnings, outcome);
            if (outcome.Status == SolveTerminalStatus.Converged)
            {
                convergedState = solveState;
                break;
            }

            if (!ShouldRetry(request.RetryPolicy, finalResult, attemptCount, useWarmStart))
            {
                break;
            }

            retriedCold = true;
        }

        var execution = new PolarSweepPointExecution(
            firstExecutionIndex,
            finalExecutionIndex,
            attemptCount,
            warmStartAttempted,
            initialWarmStartSourcePointIndex,
            initialWarmStartSourceExecutionIndex,
            retriedCold);
        var pointResult = new PolarSweepPointResult(point, finalResult, execution);
        var convergedSeed = convergedState is null
            ? null
            : new ConvergedWarmStartSeed(point, execution, convergedState.RestartHandle);

        return new ExecutedSweepPoint(pointResult, convergedSeed);
    }

    private static bool ShouldRetry(
        PolarSweepRetryPolicy retryPolicy,
        SingleCaseSolveResult result,
        int attemptCount,
        bool usedWarmStart)
    {
        ArgumentNullException.ThrowIfNull(retryPolicy);
        ArgumentNullException.ThrowIfNull(result);

        return attemptCount < retryPolicy.MaxAttemptsPerPoint
            && usedWarmStart
            && retryPolicy.Mode == PolarSweepRetryMode.ColdRetryWarmStartedFailures
            && result is SingleCaseSolveResult.Completed completed
            && completed.Status != SolveTerminalStatus.Converged;
    }

    private static IReadOnlyList<PolarSweepPointReference> CreateExecutionOrder(
        IReadOnlyList<double> anglesOfAttackDegrees,
        PolarSweepExecutionOrder executionOrder)
    {
        var points = anglesOfAttackDegrees
            .Select((angle, index) => new PolarSweepPointReference(index, anglesOfAttackDegrees.Count, angle));

        return executionOrder switch
        {
            PolarSweepExecutionOrder.AsRequested => points.ToArray(),
            PolarSweepExecutionOrder.AscendingAngleOfAttack => points
                .OrderBy(point => point.AngleOfAttackDegrees)
                .ThenBy(point => point.PointIndex)
                .ToArray(),
            PolarSweepExecutionOrder.DescendingAngleOfAttack => points
                .OrderByDescending(point => point.AngleOfAttackDegrees)
                .ThenBy(point => point.PointIndex)
                .ToArray(),
            _ => throw new NotSupportedException($"Unsupported sweep execution order '{executionOrder}'."),
        };
    }

    private IReadOnlyList<PolarSweepPointResult> ApplyPathDependenceChecks(
        PolarSweepRequest request,
        PreparedRunArtifacts prepared,
        IReadOnlyList<PolarSweepPointResult> points,
        CancellationToken cancellationToken)
    {
        var replayCandidates = SelectPathDependenceReplayCandidates(points);
        if (replayCandidates.Count == 0)
        {
            return points.ToArray();
        }

        var replayCheckedPoints = points.ToArray();
        var replayExecutionIndex = 0;
        foreach (var candidate in replayCandidates)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var replayResult = ReplayPointCold(
                request,
                prepared,
                candidate.Point,
                cancellationToken);
            replayCheckedPoints[candidate.Point.PointIndex] = new PolarSweepPointResult(
                candidate.Point,
                candidate.Result,
                candidate.Execution,
                CreatePathDependenceCheck(
                    candidate,
                    replayResult,
                    replayExecutionIndex++));
        }

        return replayCheckedPoints;
    }

    private SingleCaseSolveResult ReplayPointCold(
        PolarSweepRequest request,
        PreparedRunArtifacts prepared,
        PolarSweepPointReference point,
        CancellationToken cancellationToken)
    {
        var preflight = SimulationCase.TryCreate(
            prepared.Mesh.Mesh!,
            request.Medium,
            new FreestreamDefinition(request.SpeedMetersPerSecond, point.AngleOfAttackDegrees));
        if (!preflight.Accepted || preflight.Case is null)
        {
            return new SingleCaseSolveResult.CaseRejected(prepared.Geometry, prepared.Mesh, preflight);
        }

        var runRequest = TurbulentRunRequest.Create(
            preflight.Case,
            request.ModelKind,
            request.Initialization);
        var solveState = RunPreparedSolve(
            runRequest,
            prepared.Topology,
            request.SolverOptions,
            warmStartSeed: null,
            cancellationToken);

        return CreateCompletedResult(
            preflight.Diagnostics.Warnings,
            turbulentFlowSolver.CreateSingleRunOutcome(solveState));
    }

    private static IReadOnlyList<PolarSweepPointResult> SelectPathDependenceReplayCandidates(
        IReadOnlyList<PolarSweepPointResult> points)
    {
        var orderedPoints = points
            .OrderBy(point => point.Execution.FirstExecutionIndex)
            .ToArray();
        var selectedPointIndices = new HashSet<int>();

        var firstWarmStartedConverged = orderedPoints
            .FirstOrDefault(point => point.Converged && point.Execution.WarmStartAttempted);
        if (firstWarmStartedConverged is not null)
        {
            selectedPointIndices.Add(firstWarmStartedConverged.Point.PointIndex);
        }

        var lastConverged = orderedPoints
            .LastOrDefault(point => point.Converged);
        if (lastConverged is not null)
        {
            selectedPointIndices.Add(lastConverged.Point.PointIndex);
        }

        for (var index = 1; index < orderedPoints.Length; index++)
        {
            if (orderedPoints[index - 1].Converged || !orderedPoints[index].Converged)
            {
                continue;
            }

            selectedPointIndices.Add(orderedPoints[index].Point.PointIndex);
        }

        return orderedPoints
            .Where(point => selectedPointIndices.Contains(point.Point.PointIndex))
            .ToArray();
    }

    private static PolarSweepPathDependenceCheck CreatePathDependenceCheck(
        PolarSweepPointResult point,
        SingleCaseSolveResult replayResult,
        int replayExecutionIndex)
    {
        var replayStatus = GetSweepPointStatus(replayResult);
        if (replayStatus != point.Status)
        {
            return new PolarSweepPathDependenceCheck(
                replayExecutionIndex,
                replayStatus,
                DeltaCx: null,
                DeltaCy: null,
                PathDependenceCoefficientTolerance,
                WarningIssued: true,
                Message: $"Cold replay returned '{replayStatus}' instead of '{point.Status}'.");
        }

        var replayOutputs = replayResult switch
        {
            SingleCaseSolveResult.Completed completed => completed.Outputs,
            _ => null,
        };
        if (point.Outputs is null || replayOutputs is null)
        {
            return new PolarSweepPathDependenceCheck(
                replayExecutionIndex,
                replayStatus,
                DeltaCx: null,
                DeltaCy: null,
                PathDependenceCoefficientTolerance,
                WarningIssued: false,
                Message: "Cold replay matched the retained terminal status.");
        }

        var deltaCx = replayOutputs.Cx - point.Outputs.Cx;
        var deltaCy = replayOutputs.Cy - point.Outputs.Cy;
        var warningIssued = Math.Max(Math.Abs(deltaCx), Math.Abs(deltaCy)) > PathDependenceCoefficientTolerance;
        return new PolarSweepPathDependenceCheck(
            replayExecutionIndex,
            replayStatus,
            deltaCx,
            deltaCy,
            PathDependenceCoefficientTolerance,
            warningIssued,
            warningIssued
                ? "Cold replay exceeded the documented coefficient tolerance."
                : "Cold replay matched the retained point within coefficient tolerance.");
    }

    private static PolarSweepPointStatus GetSweepPointStatus(SingleCaseSolveResult result)
    {
        return result switch
        {
            SingleCaseSolveResult.CaseRejected => PolarSweepPointStatus.CaseRejected,
            SingleCaseSolveResult.Completed completed => completed.Status switch
            {
                SolveTerminalStatus.Converged => PolarSweepPointStatus.Converged,
                SolveTerminalStatus.Stalled => PolarSweepPointStatus.Stalled,
                SolveTerminalStatus.Diverged => PolarSweepPointStatus.Diverged,
                SolveTerminalStatus.IterationLimitReached => PolarSweepPointStatus.IterationLimitReached,
                _ => throw new NotSupportedException($"Unsupported terminal status '{completed.Status}'."),
            },
            _ => throw new NotSupportedException($"Unsupported sweep point result type '{result.GetType().Name}'."),
        };
    }

    private sealed record ConvergedWarmStartSeed(
        PolarSweepPointReference Point,
        PolarSweepPointExecution Execution,
        TurbulentRestartHandle RestartHandle);

    private sealed record ExecutedSweepPoint(
        PolarSweepPointResult Result,
        ConvergedWarmStartSeed? ConvergedSeed);
}

internal sealed record PreparedBenchmarkPointExecution(
    SingleCaseSolveResult Result,
    TurbulentSolveState? SolveState,
    SingleRunOutcome? Outcome,
    SingleRunResult? ComparisonOutputs)
{
    public SingleCaseSolveResult Result { get; } = Result ?? throw new ArgumentNullException(nameof(Result));

    public TurbulentSolveState? SolveState { get; } = Result is SingleCaseSolveResult.Completed
        ? SolveState ?? throw new ArgumentNullException(nameof(SolveState), "Completed benchmark executions must retain solve state for downstream artifact projection.")
        : SolveState;

    public SingleRunOutcome? Outcome { get; } = Outcome;

    public SingleRunResult? ComparisonOutputs { get; } = ComparisonOutputs;
}
