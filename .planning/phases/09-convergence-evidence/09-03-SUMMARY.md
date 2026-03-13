---
phase: 09-convergence-evidence
plan: 03
subsystem: benchmarks
tags: [benchmarks, convergence, gating, manifests, docs]
requires:
  - phase: 09-convergence-evidence
    provides: typed convergence verdicts and source-owned review artifacts
provides:
  - source-owned blocking-promotion prerequisite validation
  - checked-in convergence readiness metadata keyed to case and family fingerprints
  - regression coverage that prevents silent bypass of convergence prerequisites
affects: [phase-10, phase-11]
tech-stack:
  added: []
  patterns: [companion readiness manifest, catalog-enforced blocking prerequisite, report-only current cases with tracked evidence]
key-files:
  created:
    - src/CustomFoilSolver/Benchmarks/BenchmarkPromotionEligibility.cs
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-convergence-manifest.json
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkPromotionEligibilityTests.cs
  modified:
    - src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceStudyDefinition.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkGatePolicy.cs
    - src/CustomFoilSolver/CustomFoilSolver.csproj
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkCatalogTests.cs
    - docs/validation-benchmark-conventions.md
key-decisions:
  - "The catalog itself enforces the blocking prerequisite; a manifest cannot silently claim `Blocking` without matching `Ready` evidence."
  - "Case and family fingerprints are human-readable deterministic keys so reviewers can audit readiness metadata directly in Git."
  - "Current public-reference cases keep tracked evidence entries while remaining honestly `ReportOnly`."
patterns-established:
  - "Companion readiness manifest pattern: benchmark gate policy and convergence readiness are linked but not collapsed into one file."
  - "Promotion eligibility pattern: report-only configuration may remain valid without ready evidence, but blocking configuration may not."
requirements-completed: [CONV-03]
duration: 1m
completed: 2026-03-13
---

# Phase 9 Plan 03: Promotion Prerequisite Summary

**Catalog-enforced convergence promotion eligibility with checked-in readiness metadata and report-only public-reference lanes**

## Performance

- **Duration:** 1m
- **Started:** 2026-03-13T02:18:04+02:00
- **Completed:** 2026-03-13T02:18:53+02:00
- **Tasks:** 2
- **Files modified:** 10

## Accomplishments

- Added `BenchmarkPromotionEligibility` so the source-owned benchmark layer can explicitly distinguish valid report-only cases from valid blocking-eligible cases.
- Wired the eligibility check into `BenchmarkCatalog` so any future case configured as `Blocking` must have matching `Ready` convergence evidence with current case and family fingerprints.
- Added a checked-in `benchmark-convergence-manifest.json` companion manifest with machine-readable readiness entries for the current public-reference cases.
- Added host-level regression coverage for missing, stale, inconclusive, and matching-ready evidence states.
- Updated the shipped benchmark catalog tests and benchmark conventions doc so the current public-reference cases remain honestly `ReportOnly` even though their convergence metadata is now tracked.

## Task Commits

1. **Add source-owned convergence-readiness and promotion-prerequisite validation** - `571ef04` (`feat`)
2. **Check in readiness metadata and freeze the prerequisite semantics in tests and docs** - `8dd2d44` (`docs`)

## Files Created/Modified

- `src/CustomFoilSolver/Benchmarks/BenchmarkPromotionEligibility.cs` - Added the source-owned eligibility contract and readiness manifest entry shape.
- `src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs` - Added readiness-manifest loading, deterministic case and family fingerprints, and catalog-level blocking prerequisite enforcement.
- `src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceStudyDefinition.cs` - Switched deterministic numeric formatting to round-trippable readable strings for manifest-auditable fingerprints.
- `src/CustomFoilSolver/Benchmarks/BenchmarkGatePolicy.cs` - Added an explicit `RequiresConvergenceEvidence` helper.
- `src/CustomFoilSolver/CustomFoilSolver.csproj` - Embedded the new convergence manifest into the source-owned benchmark catalog assembly.
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-convergence-manifest.json` - Added tracked readiness metadata for the current public-reference cases.
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json` - Clarified that public-reference drift and convergence readiness are separate reasons the current lanes remain report-only.
- `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkPromotionEligibilityTests.cs` - Added regression coverage for missing, stale, inconclusive, and matching-ready evidence.
- `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkCatalogTests.cs` - Added regression coverage that the shipped report-only cases remain allowed while still carrying tracked evidence metadata.
- `docs/validation-benchmark-conventions.md` - Documented the companion convergence manifest and the hard prerequisite rule for any future `Blocking` promotion.

## Decisions Made

- Kept the readiness manifest separate from the benchmark case manifest so convergence evidence can evolve without hiding gate policy semantics inside unrelated case fields.
- Used readable deterministic fingerprints instead of opaque hashes for the promotion prerequisite because reviewers need to audit readiness entries in Git without running tooling.
- Left the current public-reference cases `ReportOnly` with `Inconclusive` readiness entries rather than manufacturing premature promotion.

## Deviations from Plan

- Included the readiness manifest in the first task commit because the catalog resource wiring needed the file present to keep the source-owned benchmark assembly buildable.

## Issues Encountered

None.

## User Setup Required

None.

## Verification

- `dotnet test tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj --filter "FullyQualifiedName~BenchmarkPromotionEligibilityTests" --no-restore -m:1` -> passed `5/5`
- `dotnet test tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj --filter "FullyQualifiedName~BenchmarkPromotionEligibilityTests|FullyQualifiedName~BenchmarkCatalogTests" --no-restore -m:1` -> passed `9/9`

## Next Phase Readiness

- Phase 9 now blocks any future manifest-only attempt to promote a benchmark case to `Blocking` without matching `Ready` convergence evidence.
- Phase 10 can focus on solver fidelity promotion because the convergence prerequisite is now machine-enforced and regression-tested.

---
*Phase: 09-convergence-evidence*
*Completed: 2026-03-13*
