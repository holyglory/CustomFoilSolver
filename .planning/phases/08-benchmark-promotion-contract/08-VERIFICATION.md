# Phase 08 Verification

- Status: `passed`
- Verified on: `2026-03-12`
- Goal checked: make shipped benchmark conditions, review semantics, and pass or fail policy explicit and reviewable
- Requirements checked: `BENC-01`, `BENC-02`, `BENC-03`

## Verdict

Phase 08 goal achievement is verified in the current workspace.

The benchmark contract is no longer trapped in the numerics test harness. The shipped library now owns benchmark case definitions, source pedigree, published-versus-runtime condition mapping, explicit gate rationale, typed point-review results, and a public benchmark execution entrypoint on the main facade. A caller can run a shipped benchmark case by catalog `caseId`, inspect whether it is `ReportOnly` or `Blocking` and why, and review per-metric tolerance evidence from one typed result payload. JSON, Markdown, and CSV benchmark artifacts are now projections of that same payload, and the legacy numerics validation lane has been rewired to prove it stays synchronized with the source-owned contract.

The public-reference lanes remain honestly `ReportOnly`, which is correct for Phase 08. This phase defined and verified the benchmark-promotion contract; it did not claim convergence evidence or solver-fidelity promotion ahead of Phases 9 and 10.

## Commands Run

- `dotnet test tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj -m:1`
  - Result: passed, `28/28` tests in `1m 43s`
- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --filter "FullyQualifiedName~ValidationBenchmarkBenchTests" -m:1`
  - Result: passed, `9/9` tests in `7m 03s`

## Must-Have Evaluation

### 08-01 Source-Owned Benchmark Catalog

- Truth: benchmark case definitions stop living only inside numerics test support and become a source-owned contract surface in the shipped library.
  - Result: `passed`
  - Evidence:
    - `CustomFoilSolver.Benchmarks` now owns benchmark case, source, condition-mapping, reference-data, and gate-policy contracts under `src/CustomFoilSolver/Benchmarks/`.
    - `BenchmarkCatalog` loads the checked-in validation corpus and geometry fixtures from embedded resources in `src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs`.
    - Host-level catalog coverage passed in `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkCatalogTests.cs`.

- Truth: every shipped benchmark case exposes explicit source pedigree, published-versus-runtime condition mapping, gate mode, and gate rationale without requiring xUnit internals.
  - Result: `passed`
  - Evidence:
    - `BenchmarkCaseDefinition`, `BenchmarkConditionMapping`, and `BenchmarkGatePolicy` keep source pedigree, exact operating-condition mapping, `gateMode`, `gateReasonCode`, and `gateReason` in the shipped library contract.
    - The checked-in manifest carries explicit gate rationale for both public-reference lanes in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json`.
    - `docs/validation-benchmark-conventions.md` now describes gate rationale as first-class contract data.

### 08-02 Benchmark Execution And Typed Review Results

- Truth: a caller can run a shipped benchmark case through the main library surface using the exact benchmark conditions and provenance defined by the shipped corpus.
  - Result: `passed`
  - Evidence:
    - `ICustomFoilSolver.RunBenchmarkCaseAsync(...)` is exposed in `src/CustomFoilSolver/Services/ICustomFoilSolver.cs`.
    - `CustomFoilSolverFacade.RunBenchmarkCaseAsync(...)` routes execution through `BenchmarkRunner` in `src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs`.
    - `BenchmarkRunner` loads catalog definitions, prepares one geometry and mesh setup, and executes each declared alpha through the real preflight and turbulence solve pipeline in `src/CustomFoilSolver/Benchmarks/BenchmarkRunner.cs`.
    - Host integration coverage passed in `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkRunTests.cs`.

- Truth: benchmark results expose point-level runtime status, comparison outputs, per-metric errors, and declared tolerances in one typed review surface.
  - Result: `passed`
  - Evidence:
    - `BenchmarkCaseRunResult` and `BenchmarkPointReview` keep gate policy, exact conditions, expected versus actual status, comparison outputs, and per-metric review data in `src/CustomFoilSolver/Benchmarks/BenchmarkCaseRunResult.cs` and `src/CustomFoilSolver/Benchmarks/BenchmarkPointReview.cs`.
    - The facade captures comparison outputs for stalled runs through `RunPreparedBenchmarkPoint(...)` so public-reference comparisons stay honest instead of silently dropping coefficients.
    - Host review coverage passed in `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkReviewContractTests.cs`.

### 08-03 Artifact And Regression Hardening

- Truth: human-readable and machine-readable benchmark review outputs are projections of the same typed comparison payload.
  - Result: `passed`
  - Evidence:
    - `BenchmarkArtifactWriter` writes JSON, Markdown, and CSV from `BenchmarkCaseRunResult` in `src/CustomFoilSolver/Benchmarks/BenchmarkArtifactWriter.cs`.
    - `ValidationBenchmarkReportWriter` now adapts the numerics validation harness into the source-owned artifact writer in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkReportWriter.cs`.
    - The numerics benchmark bench locks synchronized artifact semantics in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs`.

- Truth: benchmark review data explains why a case is `ReportOnly` or `Blocking` and shows the metric-level evidence behind the current run result.
  - Result: `passed`
  - Evidence:
    - Gate rationale is visible on the typed review surface through `BenchmarkGatePolicy.ReasonCode` and `BenchmarkGatePolicy.Reason`.
    - Host review tests assert remaining-margin and gate-rationale visibility in `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkReviewContractTests.cs`.
    - Both docs pages now describe the source-owned benchmark review payload and artifact projection path.

## Requirement Evaluation

- `BENC-01`
  - Result: `passed`
  - Evidence:
    - The shipped library can execute benchmark cases by catalog `caseId` through `RunBenchmarkCaseAsync(...)`.
    - Exact conditions and provenance come from `BenchmarkCatalog`, `BenchmarkConditionMapping`, and `BenchmarkReferenceData`.

- `BENC-02`
  - Result: `passed`
  - Evidence:
    - `BenchmarkGatePolicy` keeps explicit gate mode plus rationale.
    - Gate rationale is preserved on the host review surface, docs, and generated artifacts.

- `BENC-03`
  - Result: `passed`
  - Evidence:
    - `BenchmarkPointReview` exposes per-metric tolerance review in memory.
    - `BenchmarkArtifactWriter` and the synchronized numerics validation lane preserve the same metric-level pass/fail evidence in JSON, Markdown, and CSV outputs.

## Residual Concern (Non-Blocking)

The shipped public-reference cases still drift and therefore remain intentionally `ReportOnly`. That is not a Phase 08 gap; it is the correct contract boundary until Phase 09 adds convergence evidence and Phase 10 earns credible promotion to `Blocking`.
