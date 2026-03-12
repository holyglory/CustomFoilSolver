---
phase: 08-benchmark-promotion-contract
plan: 01
subsystem: api
tags: [benchmarks, provenance, contract, fixtures]
requires:
  - phase: 05-validation-and-result-trust
    provides: checked-in benchmark corpus, public-reference provenance, validation-lane semantics
provides:
  - source-owned benchmark case contracts in the shipped library
  - embedded benchmark catalog loading for validation fixtures and geometry fixtures
  - host-level regression coverage for gate policy and exact condition mapping
affects: [phase-08-plan-02, phase-08-plan-03, phase-09]
tech-stack:
  added: []
  patterns: [embedded benchmark catalog, source-owned gate-policy contract]
key-files:
  created:
    - src/CustomFoilSolver/Benchmarks/BenchmarkCaseDefinition.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkConditionMapping.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkReferenceData.cs
    - src/CustomFoilSolver/Benchmarks/BenchmarkGatePolicy.cs
    - tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkCatalogTests.cs
  modified:
    - src/CustomFoilSolver/CustomFoilSolver.csproj
    - docs/validation-benchmark-conventions.md
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json
key-decisions:
  - "The shipped library embeds the existing benchmark and geometry fixtures instead of creating a second benchmark corpus."
  - "Gate mode stays explicit and now carries machine-readable rationale through `gateReasonCode` plus `gateReason`."
patterns-established:
  - "Benchmark catalog pattern: source-owned contracts load the checked-in validation corpus directly from embedded resources."
  - "Condition-mapping pattern: published Mach/Reynolds pedigree and runtime reference chord stay explicit in the library contract."
requirements-completed: [BENC-01, BENC-02]
duration: 7m
completed: 2026-03-12
---

# Phase 8 Plan 01: Benchmark Catalog Summary

**Source-owned benchmark contracts with embedded corpus loading, explicit gate rationale, and host-level catalog regression coverage**

## Performance

- **Duration:** 7m
- **Started:** 2026-03-12T23:04:56+02:00
- **Completed:** 2026-03-12T23:11:24+02:00
- **Tasks:** 2
- **Files modified:** 9

## Accomplishments

- Promoted benchmark case identity, source pedigree, condition mapping, tolerances, and gate policy out of numerics test internals into the shipped `CustomFoilSolver.Benchmarks` namespace.
- Wired the main library to embed and load the existing validation and geometry fixtures so the source-owned catalog reuses the checked-in corpus verbatim.
- Added host-level catalog tests and updated the benchmark conventions doc to freeze exact case IDs, gate rationale semantics, and published-versus-runtime condition mapping.

## Task Commits

1. **Create the source-owned benchmark catalog and policy contracts** - `c1519c4` (`feat`)
2. **Lock catalog semantics with host-level tests and benchmark-policy docs** - `9ff7fe0` (`test`)

## Files Created/Modified

- `src/CustomFoilSolver/Benchmarks/BenchmarkCaseDefinition.cs` - Added the source-owned benchmark case and source pedigree contracts.
- `src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs` - Added the embedded-resource loader for shipped benchmark and geometry fixtures.
- `src/CustomFoilSolver/Benchmarks/BenchmarkConditionMapping.cs` - Added published-versus-runtime operating-condition mapping and tolerance contracts.
- `src/CustomFoilSolver/Benchmarks/BenchmarkReferenceData.cs` - Added point-level reference data and provenance records.
- `src/CustomFoilSolver/Benchmarks/BenchmarkGatePolicy.cs` - Added explicit gate mode and rationale contracts.
- `src/CustomFoilSolver/CustomFoilSolver.csproj` - Embedded the benchmark and geometry fixture corpus into the shipped library assembly.
- `tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkCatalogTests.cs` - Locked catalog loading, gate rationale, and exact-condition request construction.
- `docs/validation-benchmark-conventions.md` - Updated the benchmark policy language to match the new source-owned contract.
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json` - Added explicit `gateReasonCode` and `gateReason` fields for the checked-in public-reference lanes.

## Decisions Made

- Reused the existing validation corpus as embedded resources rather than copying fixtures into a second catalog tree.
- Formalized `ReportOnly` rationale as structured data because Phase 8 is contract work, not early promotion.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

None.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- The benchmark catalog is ready for direct execution through the host facade.
- Wave 2 can now reuse one trusted catalog path for case loading, provenance, and condition mapping.

---
*Phase: 08-benchmark-promotion-contract*
*Completed: 2026-03-12*
