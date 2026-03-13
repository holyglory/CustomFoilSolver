---
phase: 11-blocking-gate-stability
plan: 02
subsystem: benchmarks
tags: [benchmarks, failure-artifacts, fingerprints, retention]
requires:
  - phase: 11-blocking-gate-stability
    provides: promoted-pair stability runner
provides:
  - full blocking-failure artifact bundle
  - benchmark plus convergence fingerprint evidence
  - latest-failure-only local retention
affects: [phase-11, benchmark-stability, validation-artifacts]
tech-stack:
  added: []
  patterns: [failure-focused artifact envelope, reviewer-first expected-vs-actual summary, latest-failure retention]
key-files:
  created:
    - src/CustomFoilSolver/Benchmarks/BlockingBenchmarkFailureEvidence.cs
    - src/CustomFoilSolver/Benchmarks/BlockingBenchmarkArtifactWriter.cs
    - tests/CustomFoilSolver.Tests/Benchmarks/BlockingBenchmarkArtifactWriterTests.cs
  modified:
    - src/CustomFoilSolver/Benchmarks/BenchmarkArtifactWriter.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkArtifacts.cs
key-decisions:
  - "Failure bundles are rooted under `latest-failure` and replace older local evidence by default."
  - "Failure summaries lead with expected-vs-actual differences and always carry benchmark plus convergence fingerprints."
  - "Setup-failure benchmark artifacts are still valid stability evidence and must not be discarded as zero-point edge cases."
requirements-completed: []
completed: 2026-03-13
---

# Phase 11 Plan 02: Failure bundle summary

## Accomplishments

- Added `BlockingBenchmarkArtifactWriter` and `BlockingBenchmarkFailureEvidence` for promoted-lane failures.
- Added JSON, Markdown, and CSV failure summaries with expected-versus-actual data first.
- Carried both benchmark and convergence fingerprints into every failure bundle.
- Made local failure retention deterministic by replacing the previous `latest-failure` bundle.
- Hardened `BenchmarkArtifactWriter` so setup failures still produce valid benchmark-side artifacts.

## Verification

- `dotnet test tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj --filter "FullyQualifiedName~BlockingBenchmarkArtifactWriterTests|FullyQualifiedName~BlockingBenchmarkSuiteRunnerTests" -m:1 -v minimal`

## Evidence

- Drift failures emit both the dedicated failure summary files and the underlying benchmark JSON/Markdown/CSV artifacts.
- Repeated writes replace the previous local failure bundle instead of accumulating history by default.

---
*Phase: 11-blocking-gate-stability*
*Completed: 2026-03-13*
