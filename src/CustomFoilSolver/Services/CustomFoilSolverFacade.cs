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
using CustomFoilSolver.Pipeline;
using CustomFoilSolver.Progress;

namespace CustomFoilSolver.Services;

public class CustomFoilSolverFacade : ICustomFoilSolver
{
    private const int SingleCaseMilestoneCount = 5;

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

    protected virtual SingleRunOutcome RunPreparedSingle(
        TurbulentRunRequest request,
        ControlVolumeMesh topology,
        TurbulentFlowSolverOptions? options,
        CancellationToken cancellationToken)
    {
        return turbulentFlowSolver.RunSingle(request, topology, options, cancellationToken);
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
            request.Initialization);
        var outcome = RunPreparedSingle(
            runRequest,
            prepared.Topology,
            request.SolverOptions,
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.AssemblingResult, 5, "Assembling result.");

        return CreateCompletedResult(preflight.Diagnostics.Warnings, outcome);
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
                ? new PolarSweepRunResult.Aborted(
                    FailedPoint: null,
                    Failure: new SingleCaseSolveResult.MeshRejected(geometryResult!, meshResult))
                : new PolarSweepRunResult.Aborted(
                    FailedPoint: null,
                    Failure: new SingleCaseSolveResult.GeometryRejected(geometryResult!));
        }

        var points = new List<PolarSweepPointResult>(request.AnglesOfAttackDegrees.Count);
        for (var pointIndex = 0; pointIndex < request.AnglesOfAttackDegrees.Count; pointIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var angle = request.AnglesOfAttackDegrees[pointIndex];
            var point = new PolarSweepPointReference(
                pointIndex,
                request.AnglesOfAttackDegrees.Count,
                angle);

            Report(
                progress,
                SolverProgressStage.ValidatingCase,
                3,
                $"Validating sweep point {pointIndex + 1} of {request.AnglesOfAttackDegrees.Count}.",
                point);

            var preflight = SimulationCase.TryCreate(
                prepared.Mesh.Mesh!,
                request.Medium,
                new FreestreamDefinition(request.SpeedMetersPerSecond, angle));
            if (!preflight.Accepted || preflight.Case is null)
            {
                return new PolarSweepRunResult.Aborted(
                    point,
                    new SingleCaseSolveResult.CaseRejected(prepared.Geometry, prepared.Mesh, preflight));
            }

            Report(
                progress,
                SolverProgressStage.Solving,
                4,
                $"Solving sweep point {pointIndex + 1} of {request.AnglesOfAttackDegrees.Count}.",
                point);

            var runRequest = TurbulentRunRequest.Create(
                preflight.Case,
                request.ModelKind,
                request.Initialization);
            var outcome = RunPreparedSingle(
                runRequest,
                prepared.Topology,
                request.SolverOptions,
                cancellationToken);
            if (outcome.Status != SolveTerminalStatus.Converged || outcome.Outputs is null)
            {
                return new PolarSweepRunResult.Aborted(
                    point,
                    CreateCompletedResult(preflight.Diagnostics.Warnings, outcome));
            }

            Report(
                progress,
                SolverProgressStage.AssemblingResult,
                5,
                $"Completed sweep point {pointIndex + 1} of {request.AnglesOfAttackDegrees.Count}.",
                point);

            points.Add(new PolarSweepPointResult(
                point,
                outcome.Outputs,
                MergeWarnings(preflight.Diagnostics.Warnings, outcome.Warnings),
                outcome));
        }

        return new PolarSweepRunResult.Completed(points);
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
        PolarSweepPointReference? point = null)
    {
        progress?.Report(new SolverProgress(
            stage,
            completedMilestones,
            SingleCaseMilestoneCount,
            message,
            point?.PointIndex,
            point?.PointCount,
            point?.AngleOfAttackDegrees));
    }
}
