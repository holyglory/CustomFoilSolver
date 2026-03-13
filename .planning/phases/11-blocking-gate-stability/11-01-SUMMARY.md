---
phase: 11-blocking-gate-stability
plan: 01
subsystem: benchmarks
tags: [benchmarks, blocking-gates, regression, classification]
requires:
  - phase: 10-promoted-case-fidelity
    provides: paired blocking benchmark program
provides:
  - promoted-pair blocking stability runner
  - immediate-fail blocking-suite semantics
  - typed benchmark-drift versus infrastructure-fault classification
affects: [phase-11, benchmark-stability]
tech-stack:
  added: []
  patterns: [promoted-pair-only blocking suite, immediate fail on first miss, typed failure classification]
key-files:
  created:
    - src/CustomFoilSolver/Benchmarks/BlockingBenchmarkSuiteRunner.cs
    - src/CustomFoilSolver/Benchmarks/BlockingBenchmarkSuiteResult.cs
    - src/CustomFoilSolver/Benchmarks/BlockingBenchmarkFailureKind.cs
    - tests/CustomFoilSolver.Tests/Benchmarks/BlockingBenchmarkSuiteRunnerTests.cs
  modified:
    - src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs
    - src/CustomFoilSolver/Services/ICustomFoilSolver.cs
    - src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs
key-decisions:
  - "The blocking stability suite is exactly the promoted pair selected in Phase 10, not the broader benchmark catalog."
  - "A single declared miss fails the suite immediately with no confirmation rerun."
  - "Infrastructure faults stay blocking, but remain explicitly distinguishable from benchmark drift."
requirements-completed: []
completed: 2026-03-13
---

# Phase 11 Plan 01: Blocking stability runner summary

## Accomplishments

- Added `BlockingBenchmarkSuiteRunner` as the source-owned promoted-pair stability runner.
- Added typed suite and case result records plus explicit `BenchmarkDrift` and `InfrastructureFault` failure kinds.
- Exposed the same blocking-suite path through `ICustomFoilSolver` and `CustomFoilSolverFacade`.
- Froze green-path, drift-path, and infrastructure-fault semantics in host tests.

## Verification

- `dotnet test tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj --filter "FullyQualifiedName~BlockingBenchmarkSuiteRunnerTests" -m:1 -v minimal`

## Evidence

- The suite executes only `naca0012-tmr-wt` and `high-lift-public`.
- The suite stops after the first failed promoted case.
- Infrastructure faults are reported separately from benchmark drift without weakening the blocking contract.

---
*Phase: 11-blocking-gate-stability*
*Completed: 2026-03-13*
