using CustomFoilSolver.Contracts;
using CustomFoilSolver.Progress;

namespace CustomFoilSolver.Services;

public interface ICustomFoilSolver
{
    Task<SingleCaseSolveResult> RunSingleAsync(
        SingleCaseSolveRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<PolarSweepRunResult> RunPolarAsync(
        PolarSweepRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
