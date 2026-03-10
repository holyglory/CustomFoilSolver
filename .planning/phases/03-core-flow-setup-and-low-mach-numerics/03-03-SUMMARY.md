---
phase: 03-core-flow-setup-and-low-mach-numerics
plan: 03
subsystem: solver
tags: [numerics, low-mach, boundary-conditions, restart, regression]
requires:
  - phase: 03-02
    provides: compact topology store, SoA field storage, and baseline finite-volume operators
provides:
  - deterministic steady baseline solve control with raw iteration history and typed in-memory restart state
  - explicit low-Mach freestream and boundary-condition plumbing over the Phase 3 numerics core
  - manifest-driven regression coverage and a written low-Mach conventions note
affects: [phase-04-turbulence, solver-foundation, restart-state, regression]
tech-stack:
  added: []
  patterns: [raw-history-first solve surface, in-memory restart handles, manifest-driven low-mach regression]
key-files:
  created: [src/CustomFoilSolver.Numerics/BoundaryConditions/FreestreamBoundaryCondition.cs, src/CustomFoilSolver.Numerics/Physics/LowMachFlowModel.cs, docs/low-mach-flow-conventions.md]
  modified: [src/CustomFoilSolver.Numerics/Fields/FlowFieldState.cs, src/CustomFoilSolver.Numerics/Solvers/SteadyFlowSolver.cs, src/CustomFoilSolver.Numerics/Solvers/SteadySolveState.cs, tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj, tests/CustomFoilSolver.Numerics.Tests/Fixtures/Flow/baseline-flow-manifest.json, tests/CustomFoilSolver.Numerics.Tests/Solvers/SteadyFlowSolverTests.cs]
key-decisions:
  - "Phase 3 steady solves expose raw iteration history, mutable field buffers, explicit warning codes, and a typed in-memory restart handle rather than coefficients or terminal-status DTOs."
  - "The baseline low-Mach primitive state now initializes static pressure from p = rho a^2 / gamma using the working-medium reference speed of sound as the compressibility anchor."
  - "Wall and symmetry faces force zero boundary mass flux in the baseline path, while farfield faces are driven explicitly from the freestream primitive state."
patterns-established:
  - "Steady baseline execution is deterministic: the solver seeds a small repeatable perturbation and relaxes toward freestream so restart/history behavior is regression-lockable."
  - "Low-Mach accepted-versus-warning behavior is frozen semantically through a manifest-driven regression lane instead of raw field snapshots."
requirements-completed: [FLOW-04]
duration: 22 min
completed: 2026-03-10
---

# Phase 3 Plan 03: Steady Solve Control and Low-Mach Numerics Summary

**Deterministic in-process steady baseline solve control with raw history, in-memory restart state, explicit boundary handling, and manifest-driven low-Mach regression coverage**

## Performance

- **Duration:** 22 min
- **Started:** 2026-03-11T00:30:46+02:00
- **Completed:** 2026-03-11T00:52:42+02:00
- **Tasks:** 2
- **Files modified:** 9

## Accomplishments
- Added the first end-to-end `SteadyFlowSolver` surface that consumes a validated Phase 3 case plus compact topology, records raw iteration history, and returns a typed in-memory restart handle.
- Introduced `LowMachFlowModel` and `FreestreamBoundaryCondition` so farfield mass flux, wall or symmetry zero-flux behavior, and warning-only Mach-envelope semantics are explicit in code.
- Locked the baseline solve semantics with a manifest-driven regression lane, restart coverage, and a written low-Mach conventions note for later turbulence and validation phases.

## Task Commits

Each task was committed atomically where possible:

1. **Task 1: Add steady solve control, raw iteration history, and in-memory restart state** - `141e004` (test), `d2a75e9` (feat), `24c297a` (feat)
2. **Task 2: Implement the Phase 3 low-Mach baseline model and freeze envelope semantics** - `d0f5d1b` (test), `24c297a` (feat)

## Files Created/Modified
- `src/CustomFoilSolver.Numerics/BoundaryConditions/FreestreamBoundaryCondition.cs` - Freestream primitive-state and farfield-zone handling for baseline steady solves.
- `src/CustomFoilSolver.Numerics/Physics/LowMachFlowModel.cs` - Phase 3 low-Mach primitive-state creation, pressure convention, perturbation defaults, and warning generation.
- `src/CustomFoilSolver.Numerics/Solvers/SteadyFlowSolver.cs` - Deterministic steady iteration loop, boundary flux constraints, restart support, and raw history capture.
- `src/CustomFoilSolver.Numerics/Solvers/SteadySolveState.cs` - Typed iteration sample, solve state, and in-memory restart-handle contracts.
- `src/CustomFoilSolver.Numerics/Fields/FlowFieldState.cs` - Cell-level primitive-state assignment and deep cloning for restart snapshots.
- `tests/CustomFoilSolver.Numerics.Tests/Solvers/SteadyFlowSolverTests.cs` - Manifest-driven baseline solve coverage plus restart continuation checks.
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Flow/baseline-flow-manifest.json` - Accepted and warning-only low-Mach regression cases.
- `tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj` - Copies the new flow manifest into the test output lane.
- `docs/low-mach-flow-conventions.md` - Written source of truth for baseline pressure, boundary, and warning semantics.

## Decisions Made
- Phase 3 uses `p = rho a^2 / gamma` with `gamma = 1.4` as the freestream static-pressure convention so the baseline compressibility anchor stays tied to the working medium reference speed of sound.
- The returned solve surface carries warnings through stable `FLOW_*` diagnostics instead of string-only messages or provisional solve-status enums.
- Baseline wall and symmetry treatment is zero mass flux; farfield mass flux is imposed explicitly from the freestream primitive state.

## Deviations from Plan

None - plan intent was preserved.

## Issues Encountered
- The first executor stalled and landed partial `03-03` commits before interruption. I continued on top of that history and finalized the implementation without rewriting or dropping the already-recorded task commits.

## User Setup Required

None - no external toolchain, files-on-disk case format, or runtime service dependency was added.

## Next Phase Readiness
- Phase 4 now has a deterministic steady baseline flow path, typed restart state, and explicit boundary semantics to build on for standard `k-omega` and `SST k-omega`.
- Low-Mach acceptance-versus-warning behavior is frozen by docs and regression fixtures before turbulence transport or output extraction begins.

## Self-Check: PASSED
- Found `.planning/phases/03-core-flow-setup-and-low-mach-numerics/03-03-SUMMARY.md`
- Found task commit `141e004`
- Found task commit `d2a75e9`
- Found task commit `d0f5d1b`
- Found task commit `24c297a`

---
*Phase: 03-core-flow-setup-and-low-mach-numerics*
*Completed: 2026-03-10*
