# Phase 05 Verification

- Status: `gaps_found`
- Verified on: `2026-03-11`
- Goal checked: make solver outcomes trustworthy by classifying convergence, exposing provenance, and wiring in benchmark-backed checks
- Requirements checked: `SOLV-03`, `SOLV-04`, `RESU-05`

## Verdict

Phase 05 closes the earlier runtime-trust gaps. The live turbulence solver now classifies invalid states as `Diverged`, `SingleRunOutcome` preserves evidence and provenance while only exposing aerodynamic outputs for `Converged`, and the full numerics suite passes in the current workspace.

One Phase 05 gap remains in the benchmark lane. The repo now has traceable public-reference fixtures, explicit condition mapping, realistic tolerances, and synchronized report artifacts, but the checked-in xUnit coverage treats tolerance failures as expected observations instead of asserting that the declared gating cases must pass. In practice, benchmark drift is detectable and reportable, but it is not yet a failing automated gate for the Phase 05 benchmark corpus.

## Commands Run

- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --no-build -m:1`
  - Result: passed, `37/37` tests in `2m 24s`
- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --no-build --filter "FullyQualifiedName~TurbulentFlowSolverTests|FullyQualifiedName~TurbulentTerminationClassifierTests|FullyQualifiedName~SingleRunOutcomeTests" -m:1`
  - Result: passed, `14/14` tests in `44ms`
- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --no-build --filter "FullyQualifiedName=CustomFoilSolver.Numerics.Tests.Validation.ValidationBenchmarkBenchTests.Benchmark_harness_reuses_runtime_outcomes_with_explicit_condition_mapping" -m:1`
  - Result: passed, `1/1` test in `1m 04s`
- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --no-build --filter "FullyQualifiedName=CustomFoilSolver.Numerics.Tests.Validation.ValidationBenchmarkBenchTests.Gating_cases_emit_machine_and_human_artifacts_from_the_same_comparison_data" -m:1`
  - Result: passed, `1/1` test in `1m 25s`

## Must-Have Evaluation

### 05-01 Runtime Trust Surface

- Truth: every Phase 5 turbulence run returns an explicit terminal status plus machine-readable termination evidence.
  - Result: `passed`
  - Evidence:
    - `TurbulentFlowSolver.CreateSingleRunOutcome(...)` always maps raw solve state into `Status`, `Evidence`, and `Provenance` in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:169`.
    - The live loop now checks for invalid flow, turbulence, residual, and boundary-flux state before DTO construction via repeated `TryCreateInvalidStateDecision(...)` calls in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:229`, `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:242`, `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:255`, `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:270`, and `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:290`.
    - Invalid iteration-sample creation and invalid force integration both terminate through `invalidStateDetected: true` in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:303` and `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:313`.
    - `TurbulentTerminationClassifier.Evaluate(...)` classifies `Converged`, `Stalled`, `Diverged`, and `IterationLimitReached`, including the invalid-state branch, in `src/CustomFoilSolver.Numerics/Solvers/TurbulentTerminationClassifier.cs:20`.
    - End-to-end coverage proves the live restart path returns `Diverged` instead of throwing when fields become non-finite in `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs:55`.

- Truth: the host-facing single-run runtime surface can represent non-successful runs honestly while preserving the finite-output invariants already locked for aerodynamic coefficients and Cp.
  - Result: `passed`
  - Evidence:
    - `SingleRunOutcome` requires outputs for `Converged` and rejects outputs for every other terminal state in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:378`.
    - `TurbulentFlowSolver.CreateSingleRunOutcome(...)` only creates `SingleRunResult` when `solveState.Status == SolveTerminalStatus.Converged` in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:174`.
    - Contract tests cover non-success outcomes, converged-only outputs, and rejection of fabricated outputs in `tests/CustomFoilSolver.Numerics.Tests/Results/SingleRunOutcomeTests.cs:47`, `tests/CustomFoilSolver.Numerics.Tests/Results/SingleRunOutcomeTests.cs:89`, and `tests/CustomFoilSolver.Numerics.Tests/Results/SingleRunOutcomeTests.cs:109`.

- Truth: runtime provenance echoes medium properties, operating conditions, derived Mach and chord Reynolds context, mesh assumptions, and the frozen axis plus reference-area conventions used for reported coefficients.
  - Result: `passed`
  - Evidence:
    - `SingleRunProvenance.FromSimulationCase(...)` copies medium data, operating conditions, Mach, chord Reynolds number, mesh metadata, wall-spacing assumptions, and reference conventions in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:325`.
    - `MeshReferenceConventions` and `MeshRecipeMetadata.ReferenceConventions` are first-class meshing contracts in `src/CustomFoilSolver.Meshing/Contracts/MeshGenerationContracts.cs:222` and `src/CustomFoilSolver.Meshing/Contracts/MeshGenerationContracts.cs:262`.
    - Surface discretization and mesh sizing preserve those conventions into the accepted mesh path in `src/CustomFoilSolver.Meshing/Surface/SectionSurfaceDiscretizer.cs:80` and `src/CustomFoilSolver.Meshing/Sizing/MeshSizingField.cs:197`.
    - Provenance regression coverage exists in `tests/CustomFoilSolver.Numerics.Tests/Results/SingleRunOutcomeTests.cs:13`.

### 05-02 Benchmark And Validation Lane

- Truth: Phase 5 has a source-backed validation bench that reuses the runtime status and provenance surface and can fail fast when trusted coefficient behavior drifts outside documented tolerances.
  - Result: `gaps_found`
  - Evidence:
    - The harness reuses the runtime solver and outcome surface by building `SimulationCase`, calling `solver.Run(...)`, then `solver.CreateSingleRunOutcome(...)` in `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:325`.
    - The harness computes explicit per-point pass/fail state and exposes case-level failure via `ValidationBenchmarkCaseResult.Passed` in `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:279`.
    - Out-of-tolerance points are classified as `ValidationComparisonStatus.ToleranceExceeded` in `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:417`.
    - Gap: the checked-in benchmark test class does not assert that the declared gating cases have `result.Passed == true`. Instead it asserts that at least one point is `ToleranceExceeded` and that artifacts were written in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs:132`.
    - Gap: because the suite passes while the gating corpus still contains out-of-tolerance public-reference results, the benchmark lane is currently a detector/reporting lane rather than a blocking drift gate.

- Truth: benchmark cases explicitly map published Mach, Reynolds, and alpha conditions into runtime inputs, with source pedigree preserved for review.
  - Result: `passed`
  - Evidence:
    - `ValidationBenchmarkConditionMapping.Resolve(...)` converts published conditions into runtime speed, achieved Mach, and achieved Reynolds in `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:54`.
    - The manifest records source kind, source URL, mapping policy, reference chord, and per-case tolerances in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json:4` and `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json:42`.
    - The NACA 0012 and multi-element fixtures now record point-level `sourceReference` metadata, extraction method, and notes in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/naca0012-tmr-reference.json:12` and `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/high-lift-reference.json:12`.
    - Fixture coverage rejects placeholder or representative wording in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs:47`.

- Truth: human-readable paired polar artifacts and machine-readable numerical summaries are generated outside runtime DTOs from the same validation data that drives the gate.
  - Result: `passed`
  - Evidence:
    - `ValidationBenchmarkPointResult` carries metrics, tolerances, tolerance margins, status, and status detail in `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:267`.
    - JSON, Markdown, CSV, and SVG writers consume that shared comparison payload through `ValidationBenchmarkCaseResult` in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkReportWriter.cs:34` and `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkPlotWriter.cs:9`.
    - Artifact tests assert the synchronized presence of `sourceReference`, tolerances, tolerance margins, expected status, and remaining margins in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs:135`.

### 05-03 Live Invalid-State Divergence

- Truth: invalid or non-finite live solver states are surfaced through the real `Diverged` runtime path instead of throwing before an explicit terminal outcome is produced.
  - Result: `passed`
  - Evidence:
    - The solver now creates divergence decisions from invalid live state in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:597` and `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:629`.
    - `SurfaceForceIntegrator.TryIntegrate(...)` returns `false` instead of throwing on non-finite force outputs in `src/CustomFoilSolver.Numerics/Surface/SurfaceForceIntegrator.cs:79`.
    - Restart-path divergence is covered in `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs:55` and outcome mapping is covered in `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs:78`.

- Truth: the Phase 5 runtime outcome surface preserves truthful evidence and provenance for diverged runs while still withholding fabricated aerodynamic outputs.
  - Result: `passed`
  - Evidence:
    - Diverged outcomes retain evidence and provenance while `Outputs` stays `null` in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:378`.
    - Runtime tests exercise that behavior in `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs:78`.

### 05-04 Public-Reference Traceability And Tolerances

- Truth: the checked-in benchmark reference values are traceable extracted public-reference data rather than representative placeholders.
  - Result: `passed`
  - Evidence:
    - The NACA 0012 fixture uses direct-transcription notes and source rows in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/naca0012-tmr-reference.json:12`.
    - The high-lift fixture records figure-derived and interpolated points explicitly in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/high-lift-reference.json:12`.
    - Regression coverage rejects placeholder wording in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs:65`.

- Truth: benchmark tolerances are realistic, metric-specific, and tight enough to fail on meaningful drift while remaining reviewable by source and case.
  - Result: `passed`
  - Evidence:
    - Manifest tolerances are finite and metric-specific in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json:34` and `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json:72`.
    - Coverage constrains those bands to realistic ranges in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs:97`.

- Truth: validation reports and artifacts expose source pedigree, expected status, achieved status, and tolerance margins from the same comparison payload that drives the gate.
  - Result: `passed`
  - Evidence:
    - The benchmark conventions note requires source pedigree, expected versus actual status, and remaining margin in `docs/validation-benchmark-conventions.md:12`.
    - Harness payloads carry source reference and tolerance margin objects in `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:261`.
    - Artifact tests assert `"Expected Status"` and `"Remaining Margin"` appear in generated outputs in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs:153`.

## Requirement Evaluation

- `SOLV-03`
  - Result: `passed`
  - Evidence:
    - Explicit solve status is modeled in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:7`.
    - The classifier covers `Converged`, `Stalled`, `Diverged`, and `IterationLimitReached` in `src/CustomFoilSolver.Numerics/Solvers/TurbulentTerminationClassifier.cs:20`.
    - The live solver path now returns `Diverged` for invalid states instead of throwing, as exercised by `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs:55`.

- `SOLV-04`
  - Result: `passed`
  - Evidence:
    - Residual history and force history are first-class evidence in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:145`.
    - The solver captures per-iteration force totals inside the loop before classification in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:331`.
    - Force/evidence persistence is covered in `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs:12`.

- `RESU-05`
  - Result: `passed`
  - Evidence:
    - Provenance includes medium, operating conditions, Mach, chord Reynolds number, mesh assumptions, and reference conventions in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:303`.
    - The runtime conventions note documents those semantics in `docs/single-run-output-conventions.md:3`.
    - Provenance expectations are regression-checked in `tests/CustomFoilSolver.Numerics.Tests/Results/SingleRunOutcomeTests.cs:13`.

## Recommended Follow-Up Before Marking Phase 05 Complete

1. Turn the benchmark lane into an actual failing automated gate for the declared gating corpus by asserting `ValidationBenchmarkCaseResult.Passed` for trusted cases, rather than only asserting that `ToleranceExceeded` was reported.
2. After that gate is in place, rerun the public-reference corpus and either tighten solver behavior to pass or explicitly downgrade the gating designation for cases that are still intentionally report-only.
