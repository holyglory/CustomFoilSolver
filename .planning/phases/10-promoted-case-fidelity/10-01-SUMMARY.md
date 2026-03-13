---
phase: 10-promoted-case-fidelity
plan: 01
subsystem: validation
tags: [benchmarks, promotion, governance, fidelity]
requires:
  - phase: 09-convergence-evidence
    provides: convergence evidence contract and blocking-promotion prerequisite checks
provides:
  - source-owned promotion target manifest for single-element and multi-element lanes
  - paired-hold gate semantics for report-only lanes with ready evidence
  - corrected benchmark coefficient comparison against public reference data
affects: [phase-10, phase-11, benchmark-promotion, validation]
tech-stack:
  added: []
  patterns: [source-owned promotion governance, paired-hold gate semantics, coefficient-space benchmark comparison]
key-files:
  created:
    - src/CustomFoilSolver/Benchmarks/BenchmarkPromotionTarget.cs
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-promotion-manifest.json
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkPromotionTargetTests.cs
  modified:
    - src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkPromotionEligibility.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkRunner.cs
    - docs/validation-benchmark-conventions.md
key-decisions:
  - "Promotion target selection is now explicit and source-owned: one single-element lane and one multi-element lane are loaded from benchmark-promotion-manifest.json."
  - "AwaitingPaired is the machine-readable reason for a ready lane that must stay report-only until its paired lane is also credible."
  - "Benchmark review compares public coefficient references against runtime coefficient fields instead of reusing dimensional Lift and Drag outputs."
patterns-established:
  - "Promotion governance flows through embedded benchmark metadata instead of hidden release-time case selection."
  - "Benchmark metric review can project comparable coefficient-space values while preserving the raw SingleRunResult contract."
requirements-completed: [FIDL-01, FIDL-02]
duration: 95 min
completed: 2026-03-13
---

# Phase 10 Plan 01: Promotion-target governance and honest coefficient benchmarking summary

**Promotion targets are now explicit in source, paired-hold semantics are machine-readable, and benchmark review no longer compares public coefficients against dimensional lift and drag.**

## Performance

- **Duration:** 95 min
- **Started:** 2026-03-13T08:05:00+02:00
- **Completed:** 2026-03-13T09:39:43+02:00
- **Tasks:** 2
- **Files modified:** 15

## Accomplishments
- Added a source-owned promotion target manifest and catalog surface that explicitly selects one single-element lane and one multi-element lane.
- Added paired-hold promotion semantics so a report-only lane can be marked ready-but-held without pretending it still drifts.
- Corrected the benchmark review contract so coefficient-space public references are compared against runtime coefficient fields, not raw dimensional lift and drag.

## Task Commits

Each task was committed atomically:

1. **Task 1: Add source-owned promotion-target selection contracts and paired-hold reason semantics** - `8e2ab35` (feat)
2. **Task 2: Freeze selection and paired-hold rules in host tests and benchmark docs** - `de64ac2` (test)

## Files Created/Modified
- `src/CustomFoilSolver/Benchmarks/BenchmarkPromotionTarget.cs` - Promotion target role, replacement metadata, and validation rules.
- `src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs` - Embedded promotion-target manifest loading and role resolution.
- `src/CustomFoilSolver/Benchmarks/BenchmarkPromotionEligibility.cs` - Ready-but-held paired-promotion status handling.
- `src/CustomFoilSolver/Benchmarks/BenchmarkRunner.cs` - Coefficient-space benchmark comparisons derived from runtime coefficient fields.
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-promotion-manifest.json` - Checked-in selected target pair.
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/naca0012-tmr-reference.json` - Corrected coefficient-frame benchmark reference semantics.
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/high-lift-reference.json` - Corrected coefficient-frame benchmark reference semantics.
- `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkPromotionTargetTests.cs` - Governance coverage for role preservation and public pedigree.
- `docs/validation-benchmark-conventions.md` - Promotion target and coefficient comparison conventions.

## Decisions Made
- Promotion targets stay constrained to public wind-tunnel pedigree and one role-specific lane per single-element or multi-element class.
- Ready evidence on a report-only lane now maps to `AwaitingPaired` instead of hiding behind a stale drift rationale when only the paired lane is missing.
- Benchmark artifacts preserve raw runtime outputs but also expose the compared coefficient-space values through metric reviews and JSON projection.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Fixed benchmark coefficient comparisons that were using the wrong runtime fields**
- **Found during:** Task 1 (Add source-owned promotion-target selection contracts and paired-hold reason semantics)
- **Issue:** The benchmark review path was comparing public `Cl`/`Cd` references against dimensional `SingleRunResult.Lift` and `.Drag`, while the checked-in `Cx`/`Cy` references had also been rotated into a different frame than the runtime contract.
- **Fix:** Reworked `BenchmarkRunner` to compare against runtime coefficient fields, corrected the shipped reference fixtures to the freestream-axis coefficient basis the solver actually returns, and added comparable coefficient projection to benchmark JSON artifacts.
- **Files modified:** `src/CustomFoilSolver/Benchmarks/BenchmarkRunner.cs`, `src/CustomFoilSolver/Benchmarks/BenchmarkArtifactWriter.cs`, `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/naca0012-tmr-reference.json`, `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/high-lift-reference.json`
- **Verification:** `dotnet test tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj --filter "FullyQualifiedName~BenchmarkPromotionTargetTests|FullyQualifiedName~BenchmarkCatalogTests|FullyQualifiedName~BenchmarkRunTests|FullyQualifiedName~BenchmarkPromotionEligibilityTests|FullyQualifiedName~BenchmarkReviewContractTests" -m:1`; `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --filter "FullyQualifiedName~ValidationBenchmarkBenchTests|FullyQualifiedName~ValidationBenchmarkConvergenceBenchTests" --no-build -m:1`
- **Committed in:** `8e2ab35`

---

**Total deviations:** 1 auto-fixed (1 bug)
**Impact on plan:** The fix was required for honest promotion governance because the shipped benchmark lane was otherwise evaluating incompatible quantities.

## Issues Encountered
- The real public benchmark lanes still plateau as `Stalled` even after controlled reruns with higher iteration caps, a validation-focused preset, and both shipped turbulence models. That does not block the governance work in `10-01`, but it is a likely blocker for the later promotion-ready plans in Phase 10.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness
- `10-02` can now start from explicit selected targets and an honest benchmark comparison contract.
- The next wave should expect a real solver-fidelity blocker rather than a manifest-only issue; current evidence says neither selected lane is close to `Ready`.

---
*Phase: 10-promoted-case-fidelity*
*Completed: 2026-03-13*
