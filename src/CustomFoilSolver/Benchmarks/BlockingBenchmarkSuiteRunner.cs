using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Benchmarks;

public class BlockingBenchmarkSuiteRunner
{
    private readonly CustomFoilSolverFacade solverFacade;
    private readonly BenchmarkCatalog catalog;

    public BlockingBenchmarkSuiteRunner(
        CustomFoilSolverFacade solverFacade,
        BenchmarkCatalog? catalog = null)
    {
        this.solverFacade = solverFacade ?? throw new ArgumentNullException(nameof(solverFacade));
        this.catalog = catalog ?? new BenchmarkCatalog();
    }

    public async Task<BlockingBenchmarkSuiteResult> RunAsync(
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var cases = GetBlockingCases();
        var results = new List<BlockingBenchmarkCaseResult>(cases.Count);

        foreach (var benchmarkCase in cases)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var runResult = await ExecuteCaseAsync(benchmarkCase.CaseId, progress, cancellationToken).ConfigureAwait(false);
                var failureKind = ClassifyFailure(runResult);
                results.Add(new BlockingBenchmarkCaseResult(
                    benchmarkCase.CaseId,
                    benchmarkCase.GateMode,
                    runResult,
                    failureKind,
                    failureKind is null
                        ? "Promoted blocking benchmark case passed."
                        : $"Promoted blocking benchmark case '{benchmarkCase.CaseId}' drifted outside its declared blocking contract."));

                if (failureKind is not null)
                {
                    return new BlockingBenchmarkSuiteResult(results, Passed: false, failureKind);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                results.Add(new BlockingBenchmarkCaseResult(
                    benchmarkCase.CaseId,
                    benchmarkCase.GateMode,
                    RunResult: null,
                    BlockingBenchmarkFailureKind.InfrastructureFault,
                    $"Infrastructure fault while running promoted blocking benchmark case '{benchmarkCase.CaseId}': {ex.Message}"));

                return new BlockingBenchmarkSuiteResult(
                    results,
                    Passed: false,
                    BlockingBenchmarkFailureKind.InfrastructureFault);
            }
        }

        return new BlockingBenchmarkSuiteResult(results, Passed: true, FailureKind: null);
    }

    protected virtual Task<BenchmarkCaseRunResult> ExecuteCaseAsync(
        string caseId,
        IProgress<SolverProgress>? progress,
        CancellationToken cancellationToken)
    {
        return solverFacade.RunBenchmarkCaseAsync(caseId, progress, cancellationToken);
    }

    protected virtual IReadOnlyList<BenchmarkCaseDefinition> GetBlockingCases()
    {
        return catalog.LoadBlockingSuiteCases();
    }

    internal static BlockingBenchmarkFailureKind? ClassifyFailure(BenchmarkCaseRunResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Passed ? null : BlockingBenchmarkFailureKind.BenchmarkDrift;
    }
}
