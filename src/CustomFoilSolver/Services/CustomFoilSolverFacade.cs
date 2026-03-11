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

public sealed class CustomFoilSolverFacade : ICustomFoilSolver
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

    internal PreparedRunArtifacts Prepare(
        SingleCaseSolveRequest request,
        IProgress<SolverProgress>? progress,
        CancellationToken cancellationToken,
        out SingleCaseSolveResult? rejectedResult)
    {
        ArgumentNullException.ThrowIfNull(request);

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.ImportingGeometry, 1, "Importing geometry.");
        var geometry = geometryImporter.Import(request.Geometry);
        if (!geometry.Accepted || geometry.Geometry is null)
        {
            rejectedResult = new SingleCaseSolveResult.GeometryRejected(geometry);
            return null!;
        }

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.GeneratingMesh, 2, "Generating mesh.");
        var meshRequest = new MeshGenerationRequest(
            geometry.Geometry,
            request.MeshPreset,
            request.MeshOverrides,
            request.MeshOperatingPointHint);
        var mesh = sectionMesher.Generate(meshRequest, cancellationToken);
        if (!mesh.Accepted || mesh.Mesh is null)
        {
            rejectedResult = new SingleCaseSolveResult.MeshRejected(geometry, mesh);
            return null!;
        }

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.ValidatingCase, 3, "Validating flow case.");
        var preflight = SimulationCase.TryCreate(
            mesh.Mesh,
            request.Medium,
            request.Freestream);
        if (!preflight.Accepted || preflight.Case is null)
        {
            rejectedResult = new SingleCaseSolveResult.CaseRejected(geometry, mesh, preflight);
            return null!;
        }

        cancellationToken.ThrowIfCancellationRequested();
        var topology = ControlVolumeMesh.FromSolverMesh(preflight.Case.Mesh, cancellationToken);
        var runRequest = TurbulentRunRequest.Create(
            preflight.Case,
            request.ModelKind,
            request.Initialization);

        rejectedResult = null;
        return new PreparedRunArtifacts(geometry, mesh, preflight, runRequest, topology);
    }

    private SingleCaseSolveResult RunSingleCore(
        SingleCaseSolveRequest request,
        IProgress<SolverProgress>? progress,
        CancellationToken cancellationToken)
    {
        var prepared = Prepare(request, progress, cancellationToken, out var rejectedResult);
        if (rejectedResult is not null)
        {
            return rejectedResult;
        }

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.Solving, 4, "Running turbulence solve.");
        var outcome = turbulentFlowSolver.RunSingle(
            prepared.RunRequest,
            prepared.Topology,
            request.SolverOptions,
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        Report(progress, SolverProgressStage.AssemblingResult, 5, "Assembling result.");

        return new SingleCaseSolveResult.Completed(
            outcome.Status,
            outcome.Outputs,
            MergeWarnings(prepared.Preflight.Diagnostics.Warnings, outcome.Warnings),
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
        string message)
    {
        progress?.Report(new SolverProgress(stage, completedMilestones, SingleCaseMilestoneCount, message));
    }
}
