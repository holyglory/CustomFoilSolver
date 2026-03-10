---
phase: 03-core-flow-setup-and-low-mach-numerics
plan: 01
subsystem: solver
tags: [flow-setup, contracts, diagnostics, docs, xunit]
requires:
  - phase: 02-07
    provides: accepted SolverMesh contracts, recipe metadata, and written meshing conventions for downstream flow setup
provides:
  - immutable case definitions for working medium, scalar freestream inputs, and operating-envelope preflight
  - structured FLOW diagnostics that distinguish invalid inputs from warning-only low-Mach envelope drift
  - a dedicated Phase 3 case-definition project and matching xUnit contract lane
affects: [phase-03-numerics, phase-03-steady-solver, api-contracts, solver-preflight]
tech-stack:
  added: []
  patterns: [immutable case contracts, typed preflight diagnostics, TDD for host-facing flow semantics]
key-files:
  created: [src/CustomFoilSolver.Cases/CustomFoilSolver.Cases.csproj, tests/CustomFoilSolver.Cases.Tests/CustomFoilSolver.Cases.Tests.csproj, src/CustomFoilSolver.Cases/Contracts/SimulationCaseContracts.cs, src/CustomFoilSolver.Cases/Diagnostics/CaseValidationDiagnostics.cs, tests/CustomFoilSolver.Cases.Tests/Contracts/SimulationCaseContractTests.cs, docs/flow-input-conventions.md]
  modified: [CustomFoilSolver.sln]
key-decisions:
  - "Phase 3 case creation now returns a typed preflight result so invalid medium and freestream inputs surface stable FLOW_* diagnostics instead of leaking constructor or solver-time failures."
  - "The initial built-in medium catalog is intentionally small with Air and Water presets, while custom media stay explicit through caller-supplied density, viscosity, and reference speed of sound."
  - "Low-Mach envelope screening uses a conservative Mach 0.30 guidance limit and accepts over-limit cases with warnings so later numerics plans can proceed without re-locking input semantics."
patterns-established:
  - "Host-facing flow setup uses immutable request records plus a typed result wrapper whenever acceptance can include warnings."
  - "Flow-input semantics are frozen in both tests and a short conventions note before numerical state storage is introduced."
requirements-completed: [FLOW-01, FLOW-02, FLOW-03, FLOW-04]
duration: 7 min
completed: 2026-03-10
---

# Phase 3 Plan 01: Case Definitions and Freestream Handling Summary

**Immutable simulation-case contracts with preset or custom media, scalar freestream semantics, warning-only Mach envelope screening, and a written flow-input conventions note**

## Performance

- **Duration:** 7 min
- **Started:** 2026-03-10T21:58:19Z
- **Completed:** 2026-03-10T22:05:16Z
- **Tasks:** 2
- **Files modified:** 7

## Accomplishments
- Added a dedicated `CustomFoilSolver.Cases` library and `CustomFoilSolver.Cases.Tests` project wired into the solution and linked directly to `SolverMesh`.
- Locked immutable Phase 3 contracts for preset or custom media, scalar speed and angle of attack, typed preflight results, and operating-envelope assessment.
- Documented flow-input semantics and froze them with TDD coverage for presets, structured validation failures, derived freestream direction, and warning-only out-of-envelope acceptance.

## Task Commits

Each task was committed atomically:

1. **Task 1: Create the Phase 3 case-definition solution slice and test lane** - `8896d48` (feat)
2. **Task 2: Define immutable case, medium, freestream, and envelope contracts** - `1705d5f` (test), `db4c42b` (feat)

## Files Created/Modified
- `CustomFoilSolver.sln` - Adds the Phase 3 case-definition library and test project to the solution.
- `src/CustomFoilSolver.Cases/CustomFoilSolver.Cases.csproj` - New contract-first library that references the meshing slice.
- `tests/CustomFoilSolver.Cases.Tests/CustomFoilSolver.Cases.Tests.csproj` - Dedicated xUnit lane for Phase 3 contract coverage.
- `src/CustomFoilSolver.Cases/Contracts/SimulationCaseContracts.cs` - Immutable case, medium, freestream, envelope, and preflight result contracts.
- `src/CustomFoilSolver.Cases/Diagnostics/CaseValidationDiagnostics.cs` - Stable `FLOW_*` diagnostics and typed warning or error collections.
- `tests/CustomFoilSolver.Cases.Tests/Contracts/SimulationCaseContractTests.cs` - TDD coverage for preset media, custom validation, derived freestream direction, and warning-only Mach screening.
- `docs/flow-input-conventions.md` - Written source of truth for media presets, scalar units, AoA sign semantics, and mesh reuse.

## Decisions Made
- Case creation uses a typed preflight result so callers can inspect warning-only acceptance without parsing exception text.
- The first preset catalog stays minimal with `Air` and `Water`; Phase 3 does not add speculative medium families.
- Mach screening is conservative and explicit at 0.30, but envelope drift remains warning-only rather than a hard rejection.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered
- The combined verification run hit a transient MSBuild file-lock retry on `CustomFoilSolver.Meshing.dll` during `dotnet test`, but the first automatic retry succeeded and the test run completed cleanly without code changes.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness
- Phase 3 now has a stable host-facing case contract that later numerics work can consume directly from `SolverMesh`.
- The next plans can focus on topology storage and steady low-Mach numerics without reopening medium, speed, angle-of-attack, or warning-policy semantics.

## Self-Check: PASSED
- Found `.planning/phases/03-core-flow-setup-and-low-mach-numerics/03-01-SUMMARY.md`
- Found task commit `8896d48`
- Found task commit `1705d5f`
- Found task commit `db4c42b`

---
*Phase: 03-core-flow-setup-and-low-mach-numerics*
*Completed: 2026-03-10*
