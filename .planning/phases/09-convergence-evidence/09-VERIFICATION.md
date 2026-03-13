# Phase 09 Verification

- Status: `passed`
- Verified on: `2026-03-13`
- Goal checked: require and expose convergence evidence before any candidate benchmark can become blocking
- Requirements checked: `CONV-01`, `CONV-02`, `CONV-03`

## Verdict

Phase 09 goal achievement is verified in the current workspace.

The shipped library now owns convergence evidence end to end for benchmark promotion work. A caller can run a strict four-level convergence study for a shipped benchmark case through the public facade, inspect the raw level-by-level results, and also inspect a typed convergence verdict with explicit reasons, per-angle runtime-status diagnostics, and per-metric summaries. JSON, Markdown, CSV, and SVG convergence artifacts are synchronized projections of that same typed study result.

Phase 09 also closed the policy gap that existed after Phase 08: the benchmark catalog can no longer honestly represent a future case as `Blocking` unless matching convergence evidence exists, the stored verdict is `Ready`, and the checked-in case plus family fingerprints still match the current catalog definition. Current public-reference lanes remain correctly `ReportOnly`; the phase added the prerequisite, not premature promotion.

## Commands Run

- `dotnet test tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj --filter "FullyQualifiedName~BenchmarkConvergence|FullyQualifiedName~BenchmarkPromotionEligibility|FullyQualifiedName~BenchmarkCatalogTests" --no-restore -m:1`
  - Result: passed, `17/17` tests in `3m 45s`
- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --filter "FullyQualifiedName~ValidationBenchmarkConvergenceBenchTests" -m:1`
  - Result: passed, `1/1` tests in `2m 25s`

## Must-Have Evaluation

### 09-01 Strict Four-Level Convergence Study Execution

- Truth: a caller can run one strict 4-level convergence study for one shipped benchmark case, and the study always covers that case's declared angle list rather than an ad hoc subset.
  - Result: `passed`
  - Evidence:
    - `BenchmarkCatalog.GetConvergenceStudy(...)` derives a strict four-level family from the shipped benchmark case definition in `src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs`.
    - `BenchmarkConvergenceRunner` executes every declared angle at every level through the real prepare and turbulence solve path in `src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceRunner.cs`.
    - Host execution coverage passed in `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkConvergenceRunTests.cs`.

- Truth: each mesh level is derived from one documented benchmark-family policy built on the existing meshing preset-plus-override seam, with deterministic family and mesh fingerprints captured in the result.
  - Result: `passed`
  - Evidence:
    - `BenchmarkConvergenceStudyDefinition`, `BenchmarkConvergenceLevelDefinition`, and the catalog-owned family policy keep four ordered levels with deterministic family identity in `src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceStudyDefinition.cs`.
    - `BenchmarkConvergenceLevelResult` retains family fingerprint, mesh fingerprint, and cell count in `src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceStudyResult.cs`.
    - Catalog contract coverage passed in `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkConvergenceCatalogTests.cs`.

### 09-02 Convergence Verdicts, Diagnostics, And Artifacts

- Truth: a convergence study returns an explicit case-level verdict of `Ready`, `Inconclusive`, or `Failed`, with reasons that stay honest about runtime-status drift and weak refinement behavior.
  - Result: `passed`
  - Evidence:
    - `BenchmarkConvergenceAssessment` computes typed verdicts, reason codes, angle diagnostics, and metric summaries in `src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceAssessment.cs`.
    - `BenchmarkConvergenceStudyResult` now exposes the typed review surface directly on the source-owned result object in `src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceStudyResult.cs`.
    - Host review coverage passed in `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkConvergenceReviewTests.cs`.

- Truth: JSON, Markdown, CSV, and plot outputs are projections of one typed convergence-study payload rather than separate ad hoc calculations.
  - Result: `passed`
  - Evidence:
    - `BenchmarkConvergenceArtifactWriter` writes JSON, Markdown, CSV, and four SVG plots directly from `BenchmarkConvergenceStudyResult` in `src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceArtifactWriter.cs`.
    - The convergence conventions doc and library API doc now describe that one-payload projection path in `docs/benchmark-convergence-conventions.md` and `docs/library-api-conventions.md`.
    - The real shipped-case artifact bench passed in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkConvergenceBenchTests.cs`.

### 09-03 Promotion Prerequisite Enforcement

- Truth: future `Blocking` benchmark cases cannot exist without matching convergence evidence that is present, `Ready`, and current for the case definition and study-family fingerprint.
  - Result: `passed`
  - Evidence:
    - `BenchmarkPromotionEligibility` evaluates missing, stale, inconclusive, and matching-ready evidence states in `src/CustomFoilSolver/Benchmarks/BenchmarkPromotionEligibility.cs`.
    - `BenchmarkCatalog` now loads the companion convergence manifest and rejects invalid `Blocking` configurations at the source-owned catalog boundary in `src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs`.
    - The checked-in readiness metadata lives in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-convergence-manifest.json`.
    - Host prerequisite coverage passed in `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkPromotionEligibilityTests.cs`.

- Truth: current public-reference cases remain honestly `ReportOnly`; this phase adds the prerequisite gate, not premature promotion.
  - Result: `passed`
  - Evidence:
    - `benchmark-manifest.json` still marks both public-reference cases as `ReportOnly` in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json`.
    - `BenchmarkCatalogTests` now prove the current cases remain configuration-valid yet not blocking-eligible in `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkCatalogTests.cs`.
    - `docs/validation-benchmark-conventions.md` explicitly documents the new companion readiness manifest and the fact that readiness does not by itself change gate mode.

## Requirement Evaluation

- `CONV-01`
  - Result: `passed`
  - Evidence:
    - The shipped library exposes a source-owned four-level convergence-study surface through `RunBenchmarkConvergenceAsync(...)`.
    - Whole-case studies reuse the real benchmark execution path and preserve deterministic level metadata.

- `CONV-02`
  - Result: `passed`
  - Evidence:
    - `BenchmarkConvergenceStudyResult` now carries typed verdicts, reasons, angle diagnostics, and metric summaries.
    - `BenchmarkConvergenceArtifactWriter` projects synchronized JSON/Markdown/CSV/SVG outputs from the same typed study payload.

- `CONV-03`
  - Result: `passed`
  - Evidence:
    - `BenchmarkPromotionEligibility` and `BenchmarkCatalog` now make missing, stale, or non-ready convergence evidence a hard blocker for any future `Blocking` case configuration.
    - The checked-in convergence manifest records readiness metadata keyed to case and family fingerprints.

## Residual Concern (Non-Blocking)

Current public-reference cases still remain intentionally `ReportOnly`. Phase 09 now explains and enforces why they cannot be promoted yet, but Phase 10 still has to earn actual blocking-fidelity credibility on at least one single-element and one multi-element case.
