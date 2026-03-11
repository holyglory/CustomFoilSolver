# Phase 05 Verification

- Status: `gaps_found`
- Verified on: `2026-03-11`
- Requirements checked: `SOLV-03`, `SOLV-04`, `RESU-05`

## Verdict

Phase 05 substantially improves runtime trust surfaces: runs now expose explicit terminal status, residual and force evidence, and detailed provenance; the validation lane also produces JSON, Markdown, CSV, and SVG artifacts from shared comparison payloads. However, the phase goal is not fully met in the current workspace.

Two gaps block a `passed` verdict:

1. Invalid or non-finite turbulence states are not actually classified as `Diverged` by the live solver path. The classifier has an `invalidStateDetected` branch, but `TurbulentFlowSolver.RunCore(...)` never computes or passes that signal, so bad states would fail during sample construction instead of returning an explicit terminal status.
2. The benchmark lane is not yet a trustworthy benchmark-backed drift gate. The checked-in reference fixtures are explicitly described as representative anchors, and the declared tolerances are so large that realistic coefficient drift would still pass.

## Commands Run

- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --no-restore -m:1`
  Result: passed, `30/30` tests.
- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --no-build --filter "FullyQualifiedName~ValidationBenchmarkBenchTests" -m:1`
  Result: passed, `4/4` tests.

## Must-Have Evaluation

### 05-01 runtime trust surface

- Truth: Every Phase 5 turbulence run returns an explicit terminal status plus machine-readable termination evidence.
  Result: `gaps_found`
  Evidence:
  - `SingleRunOutcome` always carries `Status`, `Evidence`, `Provenance`, and `Warnings` in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:378`.
  - `TurbulentSolveState` also carries `Status`, `TerminationEvidence`, residual history, and force history in `src/CustomFoilSolver.Numerics/Solvers/TurbulentSolveState.cs:100`.
  - The classifier defines `Converged`, `Stalled`, `Diverged`, and `IterationLimitReached` behavior in `src/CustomFoilSolver.Numerics/Solvers/TurbulentTerminationClassifier.cs:20`.
  - Gap: the invalid-state path in `src/CustomFoilSolver.Numerics/Solvers/TurbulentTerminationClassifier.cs:45` is unreachable from the actual solver loop because `RunCore(...)` calls `Evaluate(history, forceHistory, effectiveIterationLimit)` without `invalidStateDetected` at `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:262` and `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:278`.
  - Gap: iteration samples still require finite values in `src/CustomFoilSolver.Numerics/Solvers/TurbulentSolveState.cs:27` and `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:30`, so a non-finite field would throw before the run can be surfaced honestly as `Diverged`.

- Truth: The host-facing single-run runtime surface can represent non-successful runs honestly while preserving finite-output invariants for aerodynamic coefficients and Cp.
  Result: `passed`
  Evidence:
  - `SingleRunResult` still enforces finite coefficients and non-empty `CpByBody` in `src/CustomFoilSolver.Numerics/Results/SingleRunResult.cs:18`.
  - `CreateSingleRunOutcome(...)` only exposes `Outputs` for `SolveTerminalStatus.Converged` in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:169`.
  - Non-success outcomes with `Outputs = null` are covered in `tests/CustomFoilSolver.Numerics.Tests/Results/SingleRunOutcomeTests.cs:46`.

- Truth: Runtime provenance echoes medium properties, operating conditions, derived Mach and chord Reynolds context, mesh assumptions, and frozen conventions.
  Result: `passed`
  Evidence:
  - `SingleRunProvenance.FromSimulationCase(...)` copies medium, freestream, Mach, Reynolds, mesh recipe, wall spacing, and reference conventions from the immutable case and mesh metadata in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:325`.
  - Mesh reference conventions are propagated through `MeshReferenceConventions` and `MeshRecipeMetadata` in `src/CustomFoilSolver.Meshing/Contracts/MeshGenerationContracts.cs:222`.
  - Surface discretization and mesh sizing preserve those conventions in `src/CustomFoilSolver.Meshing/Surface/SectionSurfaceDiscretizer.cs:132` and `src/CustomFoilSolver.Meshing/Sizing/MeshSizingField.cs:197`.
  - Provenance coverage is exercised in `tests/CustomFoilSolver.Numerics.Tests/Results/SingleRunOutcomeTests.cs:12`.

### 05-02 benchmark and validation lane

- Truth: Phase 5 has a source-backed validation bench that reuses the runtime status/provenance surface and can fail fast when trusted coefficient behavior drifts outside documented tolerances.
  Result: `gaps_found`
  Evidence:
  - The harness does reuse the runtime solver and outcome surface in `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:297`.
  - The harness distinguishes runtime-status failures from tolerance failures in `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:322`.
  - Gap: the reference fixtures are explicitly labeled representative rather than extracted benchmark values in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/naca0012-tmr-reference.json:12`, `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/naca0012-tmr-reference.json:21`, `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/high-lift-reference.json:12`, and `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/high-lift-reference.json:21`.
  - Gap: tolerances are effectively non-gating in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json:34` and `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json:72` with `liftAbs = 1000000.0`, `dragAbs = 1000000.0`, `cxAbs = 10.0`, and `cyAbs = 10.0`, while the same fixtures use coefficient magnitudes near `0.02` to `2.1`. This means the checked-in gate would not catch realistic drift.

- Truth: Benchmark cases explicitly map published Mach, Reynolds, and alpha conditions into runtime inputs, with source pedigree preserved for review.
  Result: `gaps_found`
  Evidence:
  - The manifest records source kind, source URL, published Mach/Reynolds values, runtime reference chord, speed policy, and notes in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json:4`.
  - `ValidationBenchmarkConditionMapping.Resolve(...)` turns those declarations into runtime speed, achieved Mach, and achieved Reynolds in `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs:87`.
  - Gap: the condition mapping and pedigree are explicit, but the benchmark coefficient values themselves are still representative placeholders rather than traceable extracted public-reference data.

- Truth: Human-readable paired polar artifacts and machine-readable numerical summaries are generated outside runtime DTOs from the same validation data that drives the gate.
  Result: `passed`
  Evidence:
  - JSON, Markdown, and CSV artifacts are generated from one shared `ValidationBenchmarkCaseResult` payload in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkReportWriter.cs:34`.
  - The paired-polar SVG is generated from the same point results in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkPlotWriter.cs:9`.
  - Artifact existence and synchronized point counts are asserted in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs:55`.

## Requirement Evaluation

- `SOLV-03`
  Result: `gaps_found`
  Evidence:
  - Explicit statuses are modeled and tested for converged, stalled, diverged, and iteration-limit behavior in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:7` and `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentTerminationClassifierTests.cs:8`.
  - The live solver does early-stop and surfaces terminal evidence in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:227`.
  - Gap: invalid/non-finite states are not classified in the live solver path, so not every run is guaranteed to return an explicit terminal status.

- `SOLV-04`
  Result: `passed`
  Evidence:
  - Per-iteration force totals are captured inside the turbulence loop using `SurfaceForceIntegrator` in `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs:245`.
  - Residual and force histories are preserved in both `TurbulentSolveState` and `SingleRunOutcome` at `src/CustomFoilSolver.Numerics/Solvers/TurbulentSolveState.cs:109` and `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:145`.
  - Test coverage confirms evidence capture and iteration-cap reporting in `tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs:11`.

- `RESU-05`
  Result: `passed`
  Evidence:
  - Result provenance includes medium, operating conditions, derived Mach/Reynolds, mesh assumptions, and frozen coefficient conventions in `src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs:157`.
  - The single-run conventions note documents those semantics in `docs/single-run-output-conventions.md:5`.
  - Provenance expectations are regression-checked in `tests/CustomFoilSolver.Numerics.Tests/Results/SingleRunOutcomeTests.cs:12`.

## Recommended Follow-Up Before Marking Phase 05 Complete

1. Wire invalid/non-finite state detection into `TurbulentFlowSolver.RunCore(...)` before sample DTO construction so those runs return `SolveTerminalStatus.Diverged` instead of throwing.
2. Replace representative benchmark coefficients with traceable extracted public-reference values.
3. Tighten benchmark tolerances to realistic per-metric thresholds so the validation lane can actually detect trust drift.
