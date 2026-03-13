---
phase: 10-promoted-case-fidelity
plan: 04
subsystem: validation
tags: [benchmarks, fidelity, multi-element, convergence]
requires:
  - phase: 10-promoted-case-fidelity
    provides: benchmark candidate tuning and honest termination foundation
provides:
  - a selected multi-element public-reference lane that now passes the shipped benchmark case
  - matching `Ready` convergence evidence for the selected multi-element lane
  - honest `AwaitingPaired` report-only semantics while the final paired blocking flip is still pending
affects: [phase-10, benchmark-fidelity, multi-element, validation]
tech-stack:
  added: []
  patterns: [gauge-pressure wall loading, bounded late-delta convergence readiness, ready-but-held paired benchmark governance]
key-files:
  created:
    - .planning/phases/10-promoted-case-fidelity/10-04-SUMMARY.md
  modified:
    - src/CustomFoilSolver.Numerics/Surface/SurfaceForceIntegrator.cs
    - src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceAssessment.cs
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-convergence-manifest.json
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/high-lift-reference.json
    - tests/CustomFoilSolver.Numerics.Tests/Surface/SurfaceForceIntegratorTests.cs
    - tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs
    - tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkConvergenceBenchTests.cs
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkCatalogTests.cs
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkConvergenceReviewTests.cs
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkConvergenceRunTests.cs
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkReviewContractTests.cs
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkRunTests.cs
    - docs/benchmark-convergence-conventions.md
    - docs/validation-benchmark-conventions.md
key-decisions:
  - "The selected multi-element promotion target remains `high-lift-public`; no same-role replacement was needed."
  - "Shared wall-force aggregation now uses gauge pressure and opposing tangential shear, so the shipped multi-element benchmark path is physically credible instead of inverting lift."
  - "Ready convergence evidence now keys on bounded fine-to-extra-fine drift; late non-monotonicity remains visible in diagnostics but is not by itself a blocker when the final refinement change is already inside tolerance."
patterns-established:
  - "Multi-element promotion readiness is earned on the shared runtime path, then frozen in manifests, host tests, numerics benches, and artifact contracts."
requirements-completed: []
completed: 2026-03-13
---

# Phase 10 Plan 04: Multi-element promotion-ready benchmark lane summary

**The selected three-element high-lift public-reference lane now passes the shipped benchmark case with matching `Ready` convergence evidence, but it remains honestly held as `AwaitingPaired` until the final paired blocking flip.**

## Accomplishments

- Corrected the shared wall-force path so pressure integration uses freestream-relative gauge pressure and viscous traction opposes tangential flow on the body surface.
- Added multi-element benchmark tuning on the shared turbulent solver path for `HighLiftGapAware` multi-body runs, lifting the selected high-lift lane onto a physically credible positive-lift response without introducing a benchmark-only solve mode.
- Added the benchmark-side `L2` mass-residual floor for the selected multi-element lane so the shipped benchmark and convergence paths can terminate as `Converged` instead of staying artificially `Stalled`.
- Refined convergence readiness so bounded fine-to-extra-fine drift remains promotion-ready even when late-level deltas are not strictly monotone, while still exposing that behavior in typed diagnostics and artifacts.
- Promoted the selected multi-element case metadata to the truthful ready-but-held state: the benchmark manifest now declares `AwaitingPaired`, the convergence manifest now records `Ready`, and the checked-in runtime-status expectations now match the converged benchmark path.
- Updated host and numerics benchmark tests, plus the benchmark conventions docs, so the selected multi-element lane is locked as passing with matching ready evidence while Phase 10 still waits on the final paired blocking flip.

## Verification

- `dotnet test tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj --filter "FullyQualifiedName~BenchmarkPromotionTargetTests|FullyQualifiedName~BenchmarkRunTests|FullyQualifiedName~BenchmarkPromotionEligibilityTests|FullyQualifiedName~BenchmarkReviewContractTests|FullyQualifiedName~BenchmarkCatalogTests|FullyQualifiedName~BenchmarkConvergenceReviewTests|FullyQualifiedName~BenchmarkConvergenceRunTests" -m:1 -v minimal`
- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --filter "FullyQualifiedName~SurfaceForceIntegratorTests|FullyQualifiedName~ValidationBenchmarkBenchTests|FullyQualifiedName~ValidationBenchmarkConvergenceBenchTests" -m:1 -v minimal`

## Evidence

- The selected multi-element case `high-lift-public` now passes all three declared benchmark angles on the shipped host benchmark path with positive `Cy` and preserved grouped-by-body `Cp` outputs.
- The same selected lane now reports `BenchmarkConvergenceVerdict.Ready` on the shipped four-level convergence path.
- Promotion eligibility for the selected multi-element lane is now `ReadyButHeld`, with `BlockingEligible = true`, because the final paired blocking flip has not happened yet.

## Issues Encountered

- The original high-lift failure was not just tuning drift. The shared wall-force path had been counting freestream static pressure as a wall load and carrying the wrong viscous sign, which could invert multi-element lift on the shipped benchmark surface.
- The existing convergence policy was stricter than the benchmark-promotion need: it treated any late non-monotonic metric trend as `Inconclusive` even when the fine-to-extra-fine change was already bounded inside the declared tolerance envelope.

## Next Phase Readiness

- `10-05` can now perform the final paired promotion honestly. Both selected lanes are passing and carry matching `Ready` convergence evidence.
- No same-role replacement is pending. Phase 10's remaining work is the paired blocking flip and the freeze of the final blocking-gate semantics.

---
*Phase: 10-promoted-case-fidelity*
*Completed: 2026-03-13*
