---
phase: 02-airfoil-aware-meshing
plan: 03
subsystem: meshing
tags: [meshing, cartesian, wake, gap-refinement, boundary-layer]
requires:
  - phase: 02-02
    provides: deterministic section surfaces and boundary-layer collar gap probes
provides:
  - deterministic section-wide sizing rules for farfield, wall transition, wake, and gap policy
  - external-flow farfield domain placement from explicit preset rules
  - reusable wake strip and gap refinement rule objects for later cartesian meshing plans
affects: [phase-02-plan-04, phase-02-plan-05, diagnostics, solver-mesh-generation]
tech-stack:
  added: []
  patterns: [immutable rule records, preset-driven sizing composition, deterministic signatures]
key-files:
  created:
    - src/CustomFoilSolver.Meshing/Sizing/MeshSizingField.cs
    - src/CustomFoilSolver.Meshing/Cartesian/FarfieldDomainBuilder.cs
    - src/CustomFoilSolver.Meshing/Refinement/WakeStripPlanner.cs
    - src/CustomFoilSolver.Meshing/Refinement/GapRefinementPlanner.cs
  modified:
    - tests/CustomFoilSolver.Meshing.Tests/Sizing/MeshSizingFieldTests.cs
key-decisions:
  - "The sizing field is the single source of truth for farfield, wall-transition, wake, and gap heuristics, and it preserves effective recipe metadata for later diagnostics."
  - "HighLiftGapAware tightens gap refinement through preset-derived section-wide rules instead of introducing per-element tuning knobs."
patterns-established:
  - "Derived meshing heuristics live in explicit rule objects before grid generation starts."
  - "Deterministic signatures are attached to reusable meshing plans so repeated inputs can be proven stable in tests."
requirements-completed: [MESH-01, MESH-02, MESH-03]
duration: 7 min
completed: 2026-03-10
---

# Phase 2 Plan 3: Deterministic Sizing and Refinement Summary

**Deterministic sizing field with explicit farfield domain, wake strips, and gap refinement rules for solver-oriented airfoil meshing**

## Performance

- **Duration:** 7 min
- **Started:** 2026-03-10T12:32:40Z
- **Completed:** 2026-03-10T12:39:36Z
- **Tasks:** 2
- **Files modified:** 5

## Accomplishments
- Added a composed `MeshSizingField` that turns preset intent and section-wide overrides into stable wall, farfield, wake, and gap rules with recipe metadata.
- Added `FarfieldDomainBuilder` so outer-boundary placement for external-flow sections is derived from explicit preset policy instead of ad hoc downstream padding.
- Added reusable `WakeStripPlanner` and `GapRefinementPlanner` outputs so later cartesian plans can consume explicit refinement rules.

## Task Commits

Each task was committed atomically:

1. **Task 1: Compose the deterministic size field and far-field domain rules** - `f2a530f` (test), `19db722` (feat)
2. **Task 2: Derive explicit wake and gap refinement rules from the sizing field** - `b01b6cc` (test), `e26c5cc` (feat)

## Files Created/Modified
- `src/CustomFoilSolver.Meshing/Sizing/MeshSizingField.cs` - Composed sizing rules, override validation, and recipe metadata preservation.
- `src/CustomFoilSolver.Meshing/Cartesian/FarfieldDomainBuilder.cs` - External-flow farfield bounds derived from preset sizing policy.
- `src/CustomFoilSolver.Meshing/Refinement/WakeStripPlanner.cs` - Wake strip rules from trailing-edge context and sizing-field wake policy.
- `src/CustomFoilSolver.Meshing/Refinement/GapRefinementPlanner.cs` - Gap refinement rules from measured collar clearances and preset tightening policy.
- `tests/CustomFoilSolver.Meshing.Tests/Sizing/MeshSizingFieldTests.cs` - Regression coverage for deterministic sizing, farfield placement, wake strips, and gap refinement outputs.

## Decisions Made
- Centralized derived meshing policy in `MeshSizingField` so later plans consume rule objects instead of rediscovering heuristics.
- Kept gap tightening preset-driven and section-wide; no new raw per-element meshing knobs were added.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

- xUnit record equality on plan wrappers compared array references instead of semantic rule content; the regression asserts were tightened to compare deterministic signatures and rule sequences directly.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Phase 2 now exposes deterministic sizing, farfield, wake, and gap rule objects for the cartesian background-grid and cut-cell plans.
- No blockers identified for 02-04 beyond consuming these rule objects during grid generation.

## Self-Check

PASSED

---
*Phase: 02-airfoil-aware-meshing*
*Completed: 2026-03-10*
