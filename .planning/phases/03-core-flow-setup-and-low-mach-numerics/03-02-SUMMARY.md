---
phase: 03-core-flow-setup-and-low-mach-numerics
plan: 02
subsystem: solver
tags: [numerics, finite-volume, topology, soa, xunit]
requires:
  - phase: 03-01
    provides: immutable simulation-case and freestream conventions that the hot numerics slice can consume without revalidating inputs
  - phase: 02-07
    provides: accepted SolverMesh contracts with deterministic body and boundary ownership
provides:
  - immutable compact control-volume topology derived from SolverMesh adjacency and geometry
  - mutable structure-of-arrays field buffers keyed directly by compact cell and face indices
  - baseline finite-volume operators for repeatable face mass fluxes, cell residuals, and explicit boundary-zone accumulation
affects: [phase-03-steady-solver, solver-core, restart-state, low-mach-operators]
tech-stack:
  added: []
  patterns: [compact adjacency arrays, immutable topology store, SoA field storage, TDD for operator invariants]
key-files:
  created: [src/CustomFoilSolver.Numerics/CustomFoilSolver.Numerics.csproj, tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj, src/CustomFoilSolver.Numerics/Mesh/ControlVolumeMesh.cs, src/CustomFoilSolver.Numerics/Fields/FlowFieldState.cs, src/CustomFoilSolver.Numerics/Operators/FiniteVolumeOperators.cs, tests/CustomFoilSolver.Numerics.Tests/Mesh/ControlVolumeMeshTests.cs, tests/CustomFoilSolver.Numerics.Tests/Operators/FiniteVolumeOperatorTests.cs]
  modified: [CustomFoilSolver.sln]
key-decisions:
  - "The hot numerics path now consumes an immutable ControlVolumeMesh with compact cell-face offsets, face metrics, and boundary-zone indices instead of carrying SolverMesh records into operator loops."
  - "Phase 3 field storage uses mutable double-precision structure-of-arrays buffers for conservative variables, residuals, and face work arrays sized directly from the compact topology."
  - "Baseline operator coverage locks uniform-state mass-flux and residual invariants first, leaving turbulence equations and richer physics work for later plans."
patterns-established:
  - "Convert object-rich meshing output once at the numerics boundary, then keep all hot loops on compact arrays and explicit indices."
  - "Boundary ownership survives into numerics through explicit boundary-zone indices and per-zone accumulation rather than string lookups inside operators."
requirements-completed: [FLOW-04]
duration: 14 min
completed: 2026-03-10
---

# Phase 3 Plan 02: Mesh Topology, Field Storage, and Baseline Operators Summary

**Immutable compact topology arrays, double-precision SoA flow buffers, and baseline finite-volume mass-flux operators over accepted Phase 2 meshes**

## Performance

- **Duration:** 14 min
- **Started:** 2026-03-10T22:09:31Z
- **Completed:** 2026-03-10T22:23:20Z
- **Tasks:** 2
- **Files modified:** 8

## Accomplishments
- Added the dedicated `CustomFoilSolver.Numerics` library and `CustomFoilSolver.Numerics.Tests` project to the solution and linked them to the existing geometry and meshing slices.
- Converted accepted `SolverMesh` instances into immutable compact control-volume topology with deterministic cell and face indexing, geometric metrics, and explicit boundary-zone catalogs.
- Added double-precision SoA field storage plus baseline finite-volume operators that preserve uniform-state mass residual invariants and accumulate boundary fluxes by zone index.

## Task Commits

Each task was committed atomically:

1. **Task 1: Create the numerics solution slice and compact mesh-topology store** - `9d521d1` (feat)
2. **Task 2: Add structure-of-arrays field storage and baseline finite-volume operators** - `f5337bc` (test), `480631c` (feat)

## Files Created/Modified
- `CustomFoilSolver.sln` - Adds the numerics library and xUnit lane to the solution.
- `src/CustomFoilSolver.Numerics/CustomFoilSolver.Numerics.csproj` - New numerics project that consumes the meshing slice.
- `tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj` - Dedicated numerics regression lane with direct references to the solver core and mesh fixtures.
- `src/CustomFoilSolver.Numerics/Mesh/ControlVolumeMesh.cs` - Immutable compact topology adapter with adjacency arrays, face metrics, and boundary-zone indexing.
- `src/CustomFoilSolver.Numerics/Fields/FlowFieldState.cs` - Mutable double-precision SoA storage for conservative fields, residuals, and face work buffers.
- `src/CustomFoilSolver.Numerics/Operators/FiniteVolumeOperators.cs` - Baseline face-mass-flux and cell-residual operators over the compact topology store.
- `tests/CustomFoilSolver.Numerics.Tests/Mesh/ControlVolumeMeshTests.cs` - Deterministic topology coverage for single- and multi-element accepted meshes.
- `tests/CustomFoilSolver.Numerics.Tests/Operators/FiniteVolumeOperatorTests.cs` - TDD coverage for field sizing, uniform-state invariants, and boundary-zone flux accumulation.

## Decisions Made
- `ControlVolumeMesh` stays immutable after creation and exposes only compact arrays plus explicit boundary-zone metadata for the hot numerics path.
- The first field state uses conservative SoA buffers with separate residual and face-flux work arrays instead of richer per-cell objects.
- Baseline operators stop at deterministic mass-flux and residual invariants; turbulence equations and low-Mach extensions remain deferred to later plans.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered
- The initial cell-area check treated clockwise cell loops as invalid. The topology build was corrected to accept either loop orientation while still rejecting degenerate zero-area cells, and the numerics tests then passed cleanly.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness
- Phase 3 now has a solver-ready topology and field-storage foundation that later steady-solve control can consume without revisiting storage layout.
- The next plan can build low-Mach solve control and iteration plumbing on compact adjacency arrays and explicit boundary-zone identifiers rather than on the meshing object graph.

## Self-Check: PASSED
- Found `.planning/phases/03-core-flow-setup-and-low-mach-numerics/03-02-SUMMARY.md`
- Found task commit `9d521d1`
- Found task commit `f5337bc`
- Found task commit `480631c`

---
*Phase: 03-core-flow-setup-and-low-mach-numerics*
*Completed: 2026-03-10*
