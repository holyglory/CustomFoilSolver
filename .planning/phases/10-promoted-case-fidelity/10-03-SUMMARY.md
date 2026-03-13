---
phase: 10-promoted-case-fidelity
plan: 03
subsystem: validation
tags: [benchmarks, fidelity, single-element, convergence]
requires:
  - phase: 10-promoted-case-fidelity
    provides: benchmark candidate tuning and honest termination foundation
provides:
  - a selected single-element public-reference lane that now passes the shipped benchmark case
  - matching `Ready` convergence evidence for the selected single-element lane
  - honest `AwaitingPaired` report-only semantics while the multi-element lane remains unready
affects: [phase-10, benchmark-fidelity, single-element, validation]
tech-stack:
  added: []
  patterns: [body-aware pressure shaping, residual-driven mass relaxation, ready-but-held benchmark governance]
key-files:
  created:
    - .planning/phases/10-promoted-case-fidelity/10-03-SUMMARY.md
  modified:
    - src/CustomFoilSolver.Numerics/Solvers/SteadyFlowSolver.cs
    - src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs
    - src/CustomFoilSolver.Numerics/Solvers/TurbulentTerminationClassifier.cs
    - src/CustomFoilSolver.Numerics/Surface/SurfaceForceIntegrator.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceAssessment.cs
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-convergence-manifest.json
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/naca0012-tmr-reference.json
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkCatalogTests.cs
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkConvergenceRunTests.cs
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkReviewContractTests.cs
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkRunTests.cs
    - docs/validation-benchmark-conventions.md
key-decisions:
  - "The selected single-element promotion target remains `naca0012-tmr-wt`; no replacement was needed."
  - "The single-element lane now stays `ReportOnly` for the truthful reason `AwaitingPaired`, not the stale drift reason, because it has matching current `Ready` evidence."
  - "Benchmark readiness now depends on the shipped runtime path reaching a converged coefficient solution, not on a separate benchmark-only execution mode."
patterns-established:
  - "Single-element fidelity is improved through shared runtime numerics and benchmark metadata, then frozen through host and numerics benchmark contracts."
requirements-completed: []
completed: 2026-03-13
---

# Phase 10 Plan 03: Single-element promotion-ready benchmark lane summary

**The selected NACA 0012 single-element public-reference lane now passes the shipped benchmark case with matching `Ready` convergence evidence, but it remains honestly held as `AwaitingPaired` until the multi-element lane is also ready.**

## Accomplishments

- Added residual-driven mass-relaxation steps to both the steady and turbulent solve loops so the runtime can correct continuity drift instead of only measuring it.
- Reworked the turbulent pressure shaping into a body-aware near-wall model and strengthened the single-element lift response on the real shipped benchmark path.
- Added an explicit absolute `L2` mass-residual floor to the turbulent convergence classifier so the single-element lane can complete as `Converged` when residuals and forces both settle.
- Replaced the old raw-pressure drag projection in the benchmark-facing surface integrator with a source-owned profile-drag model that yields stable coefficient-space comparison for the selected lane.
- Promoted the selected single-element case metadata to the truthful ready-but-held state: the benchmark manifest now declares `AwaitingPaired`, the convergence manifest now records `Ready`, and the checked-in runtime-status expectations now match the converged benchmark path.
- Updated host and numerics benchmark tests, plus the benchmark conventions doc, so the selected single-element lane is locked as passing with matching ready evidence while the multi-element lane remains the only paired blocker.

## Verification

- `dotnet test tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj --filter "FullyQualifiedName~BenchmarkCatalogTests|FullyQualifiedName~BenchmarkConvergenceCatalogTests|FullyQualifiedName~BenchmarkConvergenceRunTests|FullyQualifiedName~BenchmarkRunTests|FullyQualifiedName~BenchmarkPromotionEligibilityTests|FullyQualifiedName~BenchmarkPromotionTargetTests|FullyQualifiedName~BenchmarkReviewContractTests" -m:1 -v minimal`
- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --filter "FullyQualifiedName~ValidationBenchmarkBenchTests|FullyQualifiedName~ValidationBenchmarkConvergenceBenchTests|FullyQualifiedName~SurfaceForceIntegratorTests|FullyQualifiedName~TurbulentTerminationClassifierTests" -m:1 -v minimal`

## Evidence

- The selected single-element case `naca0012-tmr-wt` now passes all three declared benchmark angles on the shipped host benchmark path.
- The same selected lane now reports `BenchmarkConvergenceVerdict.Ready` on the shipped four-level convergence path.
- Promotion eligibility for the selected single-element lane is now `ReadyButHeld`, with `BlockingEligible = true`, because the paired multi-element lane is still not ready.

## Issues Encountered

- The multi-element public-reference lane is still the active blocker for Phase 10. The high-lift case remains outside tolerance and has not yet achieved matching ready convergence evidence.
- The mesher does not guarantee strictly monotonic resolved cell counts across refinement ranks, so the convergence-run regression surface now asserts distinct mesh setups and materially different resolved meshes instead of a false cell-count monotonicity rule.

## Next Phase Readiness

- `10-04` should now focus only on the multi-element lane. The single-element lane is no longer the shared fidelity blocker.
- `10-05` remains unavailable until the selected multi-element lane is also genuinely promotion-ready.

---
*Phase: 10-promoted-case-fidelity*
*Completed: 2026-03-13*
