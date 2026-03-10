---
phase: 01-geometry-foundations
plan: 03
subsystem: geometry
tags: [diagnostics, validation, tolerances, xunit]
requires:
  - phase: 01-geometry-foundations
    provides: canonical accepted-import flow and parser diagnostics from 01-02
provides:
  - stable GEOM_* diagnostic taxonomy separated from free-form message text
  - machine-readable geometry diagnostics carrying provenance, related elements, and measured thresholds
  - explicit mixed absolute and relative tolerance policy for cleanup and gap ambiguity checks
affects: [01-04, 01-05, phase-2-meshing]
tech-stack:
  added: []
  patterns: [stable diagnostic-code taxonomy, mixed tolerance policy, contract-first validation]
key-files:
  created:
    - src/CustomFoilSolver.Geometry/Diagnostics/GeometryDiagnosticCodes.cs
    - src/CustomFoilSolver.Geometry/Validation/GeometryValidationOptions.cs
  modified:
    - src/CustomFoilSolver.Geometry/Diagnostics/GeometryDiagnostics.cs
    - tests/CustomFoilSolver.Geometry.Tests/Validation/GeometryDiagnosticsTests.cs
key-decisions:
  - "Keep stable GEOM_* codes in a dedicated file so callers can assert behavior by code instead of message wording."
  - "Model tolerance-driven validation with explicit measured-value and threshold payload fields on diagnostics."
  - "Define duplicate-point cleanup and gap ambiguity using max(absolute floor, scale x reference chord) so small and large sections share one policy."
patterns-established:
  - "Diagnostics contract first: validator behavior will emit stable codes and structured payloads instead of inventing text ad hoc."
  - "Tolerance policy lives in options, not validator internals, so later topology checks consume a locked rule set."
requirements-completed: [GEOM-03]
duration: 4 min
completed: 2026-03-10
---

# Phase 1 Plan 3: Geometry Foundations Summary

**Structured geometry diagnostics with stable GEOM codes, provenance payloads, and mixed absolute-relative tolerance rules for cleanup and gap ambiguity**

## Performance

- **Duration:** 4 min
- **Started:** 2026-03-10T02:05:35+02:00
- **Completed:** 2026-03-10T02:09:33+02:00
- **Tasks:** 2
- **Files modified:** 4

## Accomplishments

- Separated the stable diagnostics taxonomy into `GeometryDiagnosticCodes` and kept the public diagnostics contract machine-readable.
- Expanded `GeometryDiagnostic` and `GeometryDiagnostics` so accepted imports can carry normalization events with provenance, related-element context, measured values, and tolerances.
- Added explicit `GeometryValidationOptions` defaults and scaling helpers for duplicate-point cleanup and multi-element gap ambiguity checks.

## Task Commits

Each task was committed atomically:

1. **Task 1: Expand the structured diagnostics model and code taxonomy** - `d6fde65` (test), `a403163` (feat)
2. **Task 2: Define the mixed tolerance policy for safe cleanup and ambiguity checks** - `dd97844` (feat)

## Files Created/Modified

- `src/CustomFoilSolver.Geometry/Diagnostics/GeometryDiagnostics.cs` - Expanded geometry diagnostics payloads, severity validation, and event helpers.
- `src/CustomFoilSolver.Geometry/Diagnostics/GeometryDiagnosticCodes.cs` - Stable `GEOM_PARSE_*`, `GEOM_NORMALIZE_*`, `GEOM_TOPOLOGY_*`, `GEOM_REFERENCE_*`, and `GEOM_MULTI_*` code taxonomy.
- `src/CustomFoilSolver.Geometry/Validation/GeometryValidationOptions.cs` - Explicit mixed tolerance policy for cleanup and ambiguity thresholds.
- `tests/CustomFoilSolver.Geometry.Tests/Validation/GeometryDiagnosticsTests.cs` - Regression coverage for code stability, provenance payloads, and tolerance scaling semantics.

## Decisions Made

- Stable diagnostic codes live separately from free-form text so tests and API consumers can assert contract behavior safely across refactors.
- Tolerance-driven failures must include both measured values and threshold values in the diagnostic payload.
- Phase 1 mixed tolerances use `max(absolute floor, reference chord scale)` instead of a single epsilon.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Reconciled task 2 against concurrent phase execution on the shared branch**
- **Found during:** Task 2 (Define the mixed tolerance policy for safe cleanup and ambiguity checks)
- **Issue:** `HEAD` advanced with `01-02` work while task 2 was in progress, and the shared validation test file moved under the current branch before a separate `01-03` red-test commit could be recorded.
- **Fix:** Rebased the task mentally onto the newer branch state, implemented `GeometryValidationOptions`, corrected the mixed-threshold expectation to the intended `max(absolute, relative)` rule, and completed verification from the updated tree.
- **Files modified:** `src/CustomFoilSolver.Geometry/Validation/GeometryValidationOptions.cs`, `tests/CustomFoilSolver.Geometry.Tests/Validation/GeometryDiagnosticsTests.cs`
- **Verification:** `dotnet test tests/CustomFoilSolver.Geometry.Tests/CustomFoilSolver.Geometry.Tests.csproj --no-build`
- **Committed in:** `dd97844`

---

**Total deviations:** 1 auto-fixed (1 blocking)
**Impact on plan:** Execution stayed within scope; the only impact was that task 2 ended with a single feature commit instead of a separate red-test commit on this branch.

## Issues Encountered

- Concurrent `01-02` execution updated `STATE.md`, `ROADMAP.md`, and the shared validation test file mid-run, so final metadata updates had to build on those newer on-disk changes.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- `01-04` can emit stable diagnostics and use the explicit tolerance policy without revisiting the public contract.
- The validation layer now has a fixed place to surface cleanup events separately from rejection diagnostics.

## Self-Check: PASSED

---
*Phase: 01-geometry-foundations*
*Completed: 2026-03-10*
