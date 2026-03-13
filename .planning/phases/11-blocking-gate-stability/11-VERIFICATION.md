# Phase 11 Verification

- Status: `passed`
- Verified on: `2026-03-13`
- Goal checked: keep the promoted blocking benchmark pair dependable under ongoing automated regression checks
- Requirements checked: `FIDL-03`

## Verdict

Phase 11 goal achievement is verified in the current workspace.

The shipped library now has a dedicated blocking stability program for the promoted pair `naca0012-tmr-wt` and `high-lift-public`. The suite runs only those two lanes, stops on the first miss, and classifies failures as either benchmark drift or infrastructure fault without weakening the blocking contract. Failed runs can now emit a full local artifact bundle led by expected-versus-actual differences and carrying both the current benchmark fingerprint and the convergence-family fingerprint.

Phase 11 also froze the stability contract in docs and regression suites. Host tests now guard the suite surface, immediate-fail semantics, and failure-bundle retention behavior, while numerics validation tests ensure the convergence-side family fingerprint remains explicit in generated artifacts and aligned with the promotion-eligibility contract.

## Commands Run

- `dotnet test tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj --filter "FullyQualifiedName~BlockingBenchmarkSuiteRunnerTests|FullyQualifiedName~BlockingBenchmarkArtifactWriterTests|FullyQualifiedName~BenchmarkRunTests|FullyQualifiedName~BenchmarkCatalogTests|FullyQualifiedName~BenchmarkPromotionEligibilityTests" -m:1 -v minimal`
  - Result: passed, `21/21` tests in `2m 01s`
- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --filter "FullyQualifiedName~ValidationBenchmarkBenchTests|FullyQualifiedName~ValidationBenchmarkConvergenceBenchTests" --no-build -m:1 -v minimal`
  - Result: passed, `12/12` tests in `4m 44s`

## Must-Have Evaluation

### 11-01 Promoted-Pair Stability Runner

- Truth: the stability suite runs only the promoted pair, fails on the first declared miss, and keeps benchmark drift distinct from infrastructure faults.
  - Result: `passed`
  - Evidence:
    - Source-owned runner and typed result shapes now live in `src/CustomFoilSolver/Benchmarks/BlockingBenchmarkSuiteRunner.cs`, `src/CustomFoilSolver/Benchmarks/BlockingBenchmarkSuiteResult.cs`, and `src/CustomFoilSolver/Benchmarks/BlockingBenchmarkFailureKind.cs`.
    - Host regression coverage passed in `tests/CustomFoilSolver.Tests/Benchmarks/BlockingBenchmarkSuiteRunnerTests.cs`.

### 11-02 Failure Bundle and Retention

- Truth: failed promoted-lane runs emit a full artifact bundle led by expected-versus-actual differences, include benchmark plus convergence fingerprints, and default to latest-failure-only retention.
  - Result: `passed`
  - Evidence:
    - Failure-bundle writer and evidence contract now live in `src/CustomFoilSolver/Benchmarks/BlockingBenchmarkArtifactWriter.cs` and `src/CustomFoilSolver/Benchmarks/BlockingBenchmarkFailureEvidence.cs`.
    - Setup-failure-safe benchmark artifact behavior now lives in `src/CustomFoilSolver/Benchmarks/BenchmarkArtifactWriter.cs` and `src/CustomFoilSolver/Benchmarks/BenchmarkArtifacts.cs`.
    - Host regression coverage passed in `tests/CustomFoilSolver.Tests/Benchmarks/BlockingBenchmarkArtifactWriterTests.cs`.

### 11-03 Regression and Documentation Freeze

- Truth: the final blocking-gate stability contract is explicit in docs and held by both host and numerics regression lanes.
  - Result: `passed`
  - Evidence:
    - Final contract language now lives in `docs/validation-benchmark-conventions.md`.
    - Host surface alignment is checked in `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkRunTests.cs`.
    - Convergence-side fingerprint visibility is checked in `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkConvergenceBenchTests.cs` and emitted by `src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceArtifactWriter.cs`.

## Requirement Evaluation

- `FIDL-03`
  - Result: `passed`
  - Evidence:
    - The promoted blocking pair now has a dedicated stability runner with immediate-fail semantics.
    - Failed promoted-lane runs can emit full fingerprint-aware failure bundles with deterministic latest-failure retention.
    - Host and numerics regression suites both passed against the final blocking-gate stability contract.
