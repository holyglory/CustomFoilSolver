---
phase: 01-geometry-foundations
plan: 07
subsystem: geometry
tags: [geometry, import, diagnostics, validation, xunit]
requires:
  - phase: 01-geometry-foundations
    provides: mixed tolerance policy, structured diagnostics, and section-level canonicalization from 01-03 and 01-06
provides:
  - mixed-tolerance duplicate-point cleanup before canonicalization and topology validation
  - stable GEOM_NORMALIZE_* cleanup diagnostics with measured values, tolerances, and source provenance
  - accepted single- and multi-element regression fixtures that lock duplicate cleanup into the Phase 1 geometry contract
affects: [phase-2-meshing, geometry-import, diagnostics]
tech-stack:
  added: []
  patterns: [pre-validation geometry normalization, tolerance-driven cleanup diagnostics, manifest-driven accepted regression coverage]
key-files:
  created:
    - src/CustomFoilSolver.Geometry/Import/GeometryPointNormalizer.cs
    - tests/CustomFoilSolver.Geometry.Tests/Fixtures/Geometry/Valid/naca0012-near-duplicate.dat
    - tests/CustomFoilSolver.Geometry.Tests/Fixtures/Geometry/Valid/two-element-duplicate-point.json
  modified:
    - src/CustomFoilSolver.Geometry/Import/GeometryImporter.cs
    - tests/CustomFoilSolver.Geometry.Tests/Import/GeometryImporterTests.cs
    - tests/CustomFoilSolver.Geometry.Tests/Reference/GeometryRegressionTests.cs
    - tests/CustomFoilSolver.Geometry.Tests/Validation/GeometryDiagnosticsTests.cs
    - tests/CustomFoilSolver.Geometry.Tests/Fixtures/Geometry/fixture-manifest.json
key-decisions:
  - "Duplicate cleanup runs in the importer before canonicalization and topology validation so later checks operate on normalized loops."
  - "Only extra repeated closing points are removed; the importer keeps the standard single loop-closing point intact."
  - "Accepted cleanup behavior is frozen through fixture-driven regression cases that assert event codes and emitting element identities."
patterns-established:
  - "Parsed SELIG points keep source provenance through normalization so accepted cleanup events remain machine-readable."
  - "Geometry regression coverage expands by manifest entries and fixtures instead of ad hoc one-off assertions."
requirements-completed: [GEOM-01, GEOM-02, GEOM-03]
duration: 7 min
completed: 2026-03-10
---

# Phase 1 Plan 7: Geometry Foundations Summary

**Mixed-tolerance duplicate-point cleanup now normalizes accepted geometry before validation and freezes the behavior with accepted single- and multi-element regression fixtures**

## Performance

- **Duration:** 7 min
- **Started:** 2026-03-10T03:31:28+02:00
- **Completed:** 2026-03-10T03:38:11+02:00
- **Tasks:** 2
- **Files modified:** 8

## Accomplishments

- Added importer-path duplicate cleanup that consumes `GeometryValidationOptions.GetDuplicatePointTolerance` and emits structured normalization diagnostics.
- Ensured topology validation runs on normalized loops instead of raw parsed duplicates.
- Added accepted cleanup fixtures and regression assertions for single- and multi-element inputs, including measured thresholds and emitting element identities.

## Task Commits

Each task was committed atomically:

1. **Task 1: Add tolerance-driven duplicate-point normalization to the import path** - `bbb228c` (test), `8118dba` (feat)
2. **Task 2: Lock accepted cleanup behavior in importer and regression coverage** - `2d53f9d` (test)

## Files Created/Modified

- `src/CustomFoilSolver.Geometry/Import/GeometryPointNormalizer.cs` - Centralizes mixed-tolerance duplicate cleanup over parsed SELIG points.
- `src/CustomFoilSolver.Geometry/Import/GeometryImporter.cs` - Runs normalization before canonicalization and merges cleanup events with parser diagnostics.
- `tests/CustomFoilSolver.Geometry.Tests/Import/GeometryImporterTests.cs` - Verifies accepted duplicate cleanup behavior for inline and fixture-backed imports.
- `tests/CustomFoilSolver.Geometry.Tests/Reference/GeometryRegressionTests.cs` - Extends manifest regression assertions to cover normalization event emitters.
- `tests/CustomFoilSolver.Geometry.Tests/Validation/GeometryDiagnosticsTests.cs` - Verifies measured values, tolerances, and source provenance for cleanup diagnostics.
- `tests/CustomFoilSolver.Geometry.Tests/Fixtures/Geometry/fixture-manifest.json` - Adds accepted duplicate-cleanup cases to the regression corpus.
- `tests/CustomFoilSolver.Geometry.Tests/Fixtures/Geometry/Valid/naca0012-near-duplicate.dat` - Single-element accepted fixture with within-tolerance duplicate points.
- `tests/CustomFoilSolver.Geometry.Tests/Fixtures/Geometry/Valid/two-element-duplicate-point.json` - Multi-element accepted fixture with within-tolerance duplicate points on the flap element.

## Decisions Made

- Duplicate cleanup belongs in the importer, not the topology validator, because accepted normalization is part of the import contract and must happen before topology checks.
- The normalizer removes extra repeated closing points but keeps the single standard closing point so existing accepted geometry semantics remain stable.
- Regression coverage records both cleanup event codes and the emitting element IDs to prevent future importer refactors from silently moving or dropping the behavior.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

- `rg.exe` was not executable in this environment, so repo searches fell back to PowerShell `Select-String` during implementation. This did not affect code behavior.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Phase 1 geometry import now enforces the documented mixed-tolerance cleanup policy before later meshing or solver phases consume accepted loops.
- The accepted regression corpus now guards duplicate cleanup semantics for both single-element and multi-element imports.

## Self-Check: PASSED

---
*Phase: 01-geometry-foundations*
*Completed: 2026-03-10*
