---
phase: 10-promoted-case-fidelity
plan: 02
subsystem: validation
tags: [benchmarks, fidelity, termination, tuning]
requires:
  - phase: 10-promoted-case-fidelity
    provides: explicit promotion targets and paired-hold benchmark governance
provides:
  - source-owned benchmark candidate tuning shared by benchmark and convergence execution
  - benchmark-specific turbulent termination criteria that prevent the selected public lanes from hard-stalling at iteration 3
  - synchronized host and numerics regression coverage for the tuned benchmark path
affects: [phase-10, benchmark-fidelity, convergence, validation]
tech-stack:
  added: []
  patterns: [source-owned benchmark tuning, shared benchmark-convergence execution contract, honest termination criteria]
key-files:
  created: []
  modified:
    - src/CustomFoilSolver/Benchmarks/BenchmarkCaseDefinition.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs
    - src/CustomFoilSolver.Numerics/Solvers/TurbulentTerminationClassifier.cs
    - src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-convergence-manifest.json
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkRunTests.cs
    - tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs
key-decisions:
  - "Benchmark candidate tuning now lives in checked-in metadata: mesh overrides, operating-point hints, solver tuning, and termination criteria all flow from the benchmark manifest."
  - "Benchmark and convergence execution now share the same candidate tuning inputs and updated v2 fingerprints, so tuning changes invalidate stale readiness evidence."
  - "The benchmark path now uses a benchmark-specific stall floor of 12 iterations for the selected public lanes, while the untuned generic path still stalls at iteration 3."
patterns-established:
  - "Benchmark runtime tuning is source-owned and replayable instead of hidden in probes or hard-coded case branches."
  - "Host and numerics validation lanes both compare coefficient-space Cl/Cd against public references while preserving the raw SingleRunResult contract."
requirements-completed: []
duration: 255 min
completed: 2026-03-13
---

# Phase 10 Plan 02: Benchmark candidate tuning and honest termination foundation summary

**Benchmark candidates now carry source-owned tuning, benchmark and convergence execution stay on the same tuned path, and the selected public lanes no longer collapse into the same premature `Stalled` result at iteration 3.**

## Performance

- **Duration:** 255 min
- **Started:** 2026-03-13T10:34:00+02:00
- **Completed:** 2026-03-13T13:58:55+02:00
- **Tasks:** 2
- **Files modified:** 22

## Accomplishments

- Added `BenchmarkCandidateTuning` and `BenchmarkSolverTuning` so benchmark cases can own mesh overrides, operating-point hints, relaxation, warm-start behavior, and termination criteria through checked-in metadata.
- Threaded that tuning through `BenchmarkCatalog`, `BenchmarkRunner`, and `BenchmarkConvergenceRunner`, and bumped benchmark case and family fingerprints to `v2` so stale convergence evidence cannot silently survive a tuning change.
- Added `TurbulentTerminationCriteria` to the numerics runtime path and used it to delay benchmark stalls until the selected candidate floor is reached.
- Brought the numerics validation harness onto the same tuning contract and aligned it with coefficient-space `Cl`/`Cd` comparisons instead of dimensional `Lift`/`Drag`.
- Locked the new foundation with host catalog/run tests, classifier tests, and numerics validation-bench tests.

## Task Commits

Each task was committed atomically:

1. **Task 1: Add source-owned benchmark candidate tuning and synchronized fingerprint propagation** - `989c993` (`feat(phase-10): add benchmark candidate tuning contract`)
2. **Task 2: Fix the shared runtime termination path and freeze the new fidelity foundation in tests and docs** - `328cbe4` (`feat(phase-10): delay premature benchmark stalls`)

## Files Created/Modified

- `src/CustomFoilSolver/Benchmarks/BenchmarkCaseDefinition.cs` - Benchmark candidate tuning and solver-tuning contracts.
- `src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs` - Tuned benchmark request creation, convergence-level derivation, and `v2` fingerprinting.
- `src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceStudyDefinition.cs` - Shared convergence-level operating-point and solver-tuning surface.
- `src/CustomFoilSolver/Benchmarks/BenchmarkRunner.cs` - Host benchmark execution now reuses source-owned candidate solver options.
- `src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceRunner.cs` - Convergence execution now reuses source-owned candidate tuning instead of rebuilding generic options.
- `src/CustomFoilSolver.Numerics/Solvers/TurbulentTerminationClassifier.cs` - Configurable minimum stall iterations and shared termination criteria.
- `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs` - Runtime plumbing for tuned termination criteria.
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json` - Source-owned candidate tuning for the selected single-element and multi-element lanes.
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-convergence-manifest.json` - Current `v2` case and family fingerprints for the tuned report-only lanes.
- `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs` - Numerics benchmark harness now respects candidate tuning and compares coefficients correctly.
- `docs/validation-benchmark-conventions.md` - Updated benchmark tuning and termination conventions.

## Decisions Made

- The selected public lanes now use explicit source-owned termination criteria with `MinimumIterationsBeforeStall = 12`.
- Benchmark and convergence execution derive from the same candidate tuning contract instead of rebuilding default solver options ad hoc.
- Effective runtime behavior, not just manifest notes, now participates in benchmark fingerprints.

## Verification

- `dotnet test tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj --filter "FullyQualifiedName~BenchmarkCatalogTests|FullyQualifiedName~BenchmarkConvergenceCatalogTests|FullyQualifiedName~BenchmarkConvergenceRunTests|FullyQualifiedName~BenchmarkRunTests|FullyQualifiedName~BenchmarkPromotionEligibilityTests|FullyQualifiedName~BenchmarkPromotionTargetTests" -m:1 -v minimal`
- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --filter "FullyQualifiedName~ValidationBenchmarkBenchTests|FullyQualifiedName~ValidationBenchmarkConvergenceBenchTests|FullyQualifiedName~TurbulentTerminationClassifierTests" -m:1 -v minimal`

## Issues Encountered

- The new foundation fixed the premature-stall problem, but it did not make either selected lane close to promotion-ready. The tuned benchmark path now stalls at iteration 12 instead of iteration 3, yet the public-reference coefficient drift remains large.
- The single-element lane still misses positive-lift points badly (`Cy` remains near zero or slightly negative at positive AoA), and the multi-element lane remains far outside tolerance on both lift and drag.
- That means `10-03` and `10-04` are still blocked on deeper fidelity work than the original Phase 10 promotion-ready plans assumed. The current evidence points to a shared force or physics fidelity problem, not a remaining manifest-only gap.

## User Setup Required

None.

## Next Phase Readiness

- `10-03` can now start from a clean, source-owned benchmark tuning foundation instead of a hard-coded runtime path.
- The next slice should begin with real fidelity investigation on the selected single-element lane, not more benchmark-contract work.

---
*Phase: 10-promoted-case-fidelity*
*Completed: 2026-03-13*
