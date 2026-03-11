# Phase 05 Verification

- Status: `passed`
- Verified on: `2026-03-11`
- Goal checked: make solver outcomes trustworthy by classifying convergence, exposing provenance, and wiring in benchmark-backed checks
- Requirements checked: `SOLV-03`, `SOLV-04`, `RESU-05`

## Verdict

Phase 05 goal achievement is verified in the current workspace.

The former benchmark-lane gap is closed. Plan 05-05 did not make the drifting public-reference cases numerically pass, but it did remove the misleading automation contract that kept failed public-reference comparisons labeled as gates while tests only asserted that drift was observed. The benchmark lane now uses explicit `gateMode` semantics, both checked-in public-reference cases are honestly marked `ReportOnly`, the harness and artifacts propagate that mode end-to-end, and xUnit coverage now asserts that any case declared `Blocking` must have `ValidationBenchmarkCaseResult.Passed == true`.

That means Phase 05 now satisfies its actual goal: runtime outcomes are classified and evidence-backed, provenance is explicit, and benchmark-backed checks detect drift before misleading coefficients look trusted. The remaining public-reference drift is a future solver-accuracy promotion problem, not a Phase 05 trust-surface gap.

## Commands Run

- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --filter "FullyQualifiedName~ValidationBenchmarkBenchTests" -m:1`
  - Result: passed, `9/9` tests in `3m 40s`
- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj -m:1`
  - Result: passed, `40/40` tests in `3m 43s`

## Must-Have Evaluation

### 05-01 Runtime Trust Surface

- Truth: every Phase 5 turbulence run returns an explicit terminal status plus machine-readable termination evidence.
  - Result: `passed`
  - Evidence:
    - `TurbulentFlowSolver.CreateSingleRunOutcome(...)` always maps raw solve state into `Status`, `Evidence`, and `Provenance` in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:169`.
    - The live loop checks invalid flow, turbulence, residual, and force state before DTO construction in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:229`, `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:242`, `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:255`, `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:270`, `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:290`, `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:303`, and `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:313`.
    - Invalid live-state termination routes through classifier evidence with `invalidStateDetected: true` in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:309`, `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:327`, and `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:606`.
    - End-to-end coverage proves the real runtime path returns `Diverged` instead of throwing in `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs:55`.

- Truth: the host-facing single-run runtime surface can represent non-successful runs honestly while preserving the finite-output invariants already locked for aerodynamic coefficients and Cp.
  - Result: `passed`
  - Evidence:
    - `SingleRunOutcome` requires outputs for `Converged` and rejects outputs for every other status in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:378`.
    - `TurbulentFlowSolver.CreateSingleRunOutcome(...)` only constructs `SingleRunResult` when `solveState.Status == SolveTerminalStatus.Converged` in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:173`.
    - Runtime coverage locks truthful non-success behavior and diverged invalid-state behavior in `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs:33` and `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs:78`.

- Truth: runtime provenance echoes medium properties, operating conditions, derived Mach and chord Reynolds context, mesh assumptions, and the frozen axis plus reference-area conventions used for reported coefficients.
  - Result: `passed`
  - Evidence:
    - `SingleRunProvenance.FromSimulationCase(...)` copies medium, speed, angle of attack, Mach, chord Reynolds, mesh metadata, wall-spacing assumptions, and reference conventions in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:325`.
    - `TurbulentFlowSolver.CreateSingleRunOutcome(...)` always builds provenance from the immutable `SimulationCase` in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:197`.

### 05-02 Benchmark And Validation Lane

- Truth: Phase 5 has a source-backed validation bench that reuses the runtime status and provenance surface and detects drift before misleading coefficients are treated as trusted outputs.
  - Result: `passed`
  - Evidence:
    - The harness builds runtime cases, runs the real solver, and reuses `CreateSingleRunOutcome(...)` in `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:366`, `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:374`, and `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:378`.
    - Per-point status is machine-readable and case-level pass/fail stays centralized in `ValidationBenchmarkCaseResult.Passed` in `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:290`.
    - Out-of-tolerance comparisons remain detectable as `ValidationComparisonStatus.ToleranceExceeded` in `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:429`.
    - The former gap is closed because the suite no longer relies on observing drift in mislabeled gating cases. The docs require explicit gate-mode semantics in `docs/validation-benchmark-conventions.md:11`, and the benchmark tests enforce `result.Passed` for any declared blocking case while still requiring report-only cases to remain diagnostic in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs:205`.
    - The live manifest now marks both drifting public-reference lanes as `ReportOnly` instead of pretending they are merge-blocking gates in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json:33` and `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json:71`.

- Truth: benchmark cases explicitly map published Mach, Reynolds, and alpha conditions into runtime inputs, with source pedigree preserved for review.
  - Result: `passed`
  - Evidence:
    - `ValidationBenchmarkConditionMapping.Resolve(...)` converts published conditions into runtime speed, achieved Mach, achieved Reynolds, and reference chord in `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:93`.
    - The manifest records source kind, source URL, mapping policy, reference chord, and metric-specific tolerances in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json:11` and `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json:49`.
    - The NACA 0012 and high-lift fixtures record point-level `sourceReference` metadata and explicit extraction notes in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/naca0012-tmr-reference.json:14` and `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/high-lift-reference.json:14`.

- Truth: human-readable paired polar artifacts and machine-readable numerical summaries are generated outside runtime DTOs from the same validation data that drives the gate semantics.
  - Result: `passed`
  - Evidence:
    - JSON artifacts emit `gateMode`, `blocksAutomation`, `passed`, source pedigree, and shared point metrics in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkReportWriter.cs:59`.
    - Markdown and CSV outputs surface the same gate mode, gate result, expected status, and tolerance margins in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkReportWriter.cs:124` and `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkReportWriter.cs:164`.
    - Artifact synchronization is regression-checked in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs:156`.

### 05-03 Live Invalid-State Divergence

- Truth: invalid or non-finite live solver states are surfaced through the real `Diverged` runtime path instead of throwing before an explicit terminal outcome is produced.
  - Result: `passed`
  - Evidence:
    - The live solver terminates invalid states through classifier-driven divergence in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:303`, `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:313`, and `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:597`.
    - End-to-end regression coverage exists in `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs:55`.

- Truth: the Phase 5 runtime outcome surface preserves truthful evidence and provenance for diverged runs while still withholding fabricated aerodynamic outputs.
  - Result: `passed`
  - Evidence:
    - Diverged outcomes keep `Evidence` and `Provenance` while `Outputs` remains absent by contract in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:389`.
    - Runtime coverage locks that behavior in `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs:78`.

### 05-04 Public-Reference Traceability And Tolerances

- Truth: the checked-in benchmark reference values are traceable extracted public-reference data rather than representative placeholders.
  - Result: `passed`
  - Evidence:
    - The NACA 0012 fixture records direct-transcription lineage in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/naca0012-tmr-reference.json:13`.
    - The high-lift fixture records figure-derived extraction notes in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/high-lift-reference.json:13`.
    - Regression coverage rejects placeholder wording in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs:77`.

- Truth: benchmark tolerances are realistic, metric-specific, and tight enough to surface meaningful drift while remaining reviewable by source and case.
  - Result: `passed`
  - Evidence:
    - The manifest stores finite per-metric tolerances in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json:34` and `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json:72`.
    - Coverage constrains those bands to realistic ranges in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs:121`.

- Truth: validation reports and artifacts expose source pedigree, expected status, achieved status, and tolerance margins from the same comparison payload that drives automation semantics.
  - Result: `passed`
  - Evidence:
    - The conventions note requires source pedigree, expected versus actual status, tolerance margins, and gate mode in `docs/validation-benchmark-conventions.md:19` and `docs/validation-benchmark-conventions.md:20`.
    - The report writer emits that data directly from `ValidationBenchmarkCaseResult` and `ValidationBenchmarkPointResult` in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkReportWriter.cs:72`, `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkReportWriter.cs:133`, and `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkReportWriter.cs:167`.

## Requirement Evaluation

- `SOLV-03`
  - Result: `passed`
  - Evidence:
    - Explicit solve status is modeled in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:7`.
    - The live runtime path returns `Diverged` for invalid states instead of throwing, as exercised by `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs:55`.

- `SOLV-04`
  - Result: `passed`
  - Evidence:
    - Residual history and force history are first-class evidence in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:145`.
    - The solver captures per-iteration force totals before classification in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:331`.
    - Full-suite numerics coverage passed on `2026-03-11` with `40/40` tests.

- `RESU-05`
  - Result: `passed`
  - Evidence:
    - Provenance includes medium, operating conditions, Mach, chord Reynolds number, mesh assumptions, and reference conventions in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:303`.
    - Full-suite numerics coverage passed on `2026-03-11` with `40/40` tests.

## Residual Concern (Non-Blocking)

The public-reference benchmark corpus still drifts and therefore remains intentionally `ReportOnly`; there is not yet a promoted merge-blocking public-reference case. That does not reopen the former Phase 05 verification gap, because the repo now represents that limitation honestly in the manifest, harness, tests, and generated artifacts instead of hiding it behind a misleading gate contract.
