using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Progress;

namespace CustomFoilSolver.Services;

public interface ICustomFoilSolver
{
    Task<SingleCaseSolveResult> RunSingleAsync(
        SingleCaseSolveRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<FieldExportResult> ExportSingleCaseAsync(
        SingleCaseFieldExportRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<SingleCaseVisualizationResult> RunSingleVisualizationAsync(
        SingleCaseVisualizationRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<SingleCaseMeshVisualizationResult> ExportSingleMeshVisualizationAsync(
        SingleCaseMeshVisualizationRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<PolarSweepRunResult> RunPolarAsync(
        PolarSweepRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<BenchmarkCaseRunResult> RunBenchmarkCaseAsync(
        string caseId,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<BenchmarkConvergenceStudyResult> RunBenchmarkConvergenceAsync(
        string caseId,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<BenchmarkVisualizationArtifacts> ExportBenchmarkVisualizationAsync(
        string caseId,
        string outputRoot,
        VisualizationRequestOptions? options = null,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<BlockingBenchmarkSuiteResult> RunBlockingBenchmarkSuiteAsync(
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
