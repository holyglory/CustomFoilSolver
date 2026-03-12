---
phase: 06-net-library-api-and-async-integration
plan: 01
subsystem: api
tags: [dotnet, facade, async, host-api, single-case]
requires:
  - phase: 05-validation-and-result-trust
    provides: trusted single-run outcomes, typed preflight diagnostics, and a verified synchronous solve pipeline
provides:
  - top-level host-facing `CustomFoilSolver` project and facade contract
  - typed single-case result branches for geometry, mesh, case, and runtime stages
  - async single-case orchestration from raw SELIG input through numerics execution
affects: [phase-06-execution, phase-06-cancellation, host-integration]
tech-stack:
  added: []
  patterns: [host facade over existing synchronous pipeline, stage-aware typed single-case result branches]
key-files:
  created:
    - src/CustomFoilSolver/CustomFoilSolver.csproj
    - src/CustomFoilSolver/Contracts/SingleCaseSolveRequest.cs
    - src/CustomFoilSolver/Contracts/SingleCaseSolveResult.cs
    - src/CustomFoilSolver/Progress/SolverProgress.cs
    - src/CustomFoilSolver/Pipeline/PreparedRunArtifacts.cs
    - src/CustomFoilSolver/Services/ICustomFoilSolver.cs
    - src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs
    - tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj
    - .planning/phases/06-net-library-api-and-async-integration/06-01-SUMMARY.md
  modified:
    - CustomFoilSolver.sln
    - tests/CustomFoilSolver.Tests/SingleCaseSolveAsyncTests.cs
    - tests/CustomFoilSolver.Meshing.Tests/Diagnostics/MeshQualityEvaluatorTests.cs
key-decisions:
  - "The public host surface lives in a dedicated top-level `src/CustomFoilSolver` project instead of leaking orchestration through `Cases` or `Numerics`."
  - "Single-case host results stay stage-aware: geometry rejection, mesh rejection, case rejection, and runtime completion are distinct typed branches."
  - "The async facade wraps the verified synchronous geometry-to-numerics pipeline behind one entrypoint and defers deep mid-flight cancellation to 06-02."
patterns-established:
  - "Pattern: host APIs compose existing leaf contracts rather than cloning geometry, mesh, case, and numerics DTOs into a second model layer."
  - "Pattern: accepted setup is captured by an internal `PreparedRunArtifacts` seam so later slices can harden cancellation and reuse setup safely."
requirements-completed: [API-01, API-04]
duration: 88min
completed: 2026-03-12
---

# Phase 06 Plan 01: Host Facade and Single-Case Backbone Summary

**Built the first host-ready async solver surface by adding a top-level facade project, typed single-case result branches, and end-to-end raw-SELIG orchestration through the existing pipeline**

## Performance

- **Duration:** 88 min
- **Started:** 2026-03-12T00:47:00+02:00
- **Completed:** 2026-03-12T01:35:05+02:00
- **Tasks:** 2
- **Files modified:** 10

## Accomplishments

- Added a dedicated `src/CustomFoilSolver` host project plus `tests/CustomFoilSolver.Tests` so .NET callers have one top-level async facade instead of composing geometry, meshing, case, and numerics services manually.
- Froze the public single-case contract family with `SingleCaseSolveRequest`, `SingleCaseSolveResult`, `SolverProgress`, `PreparedRunArtifacts`, and `ICustomFoilSolver`.
- Implemented `CustomFoilSolverFacade.RunSingleAsync(...)` as the first host-ready orchestration path from raw SELIG text through geometry import, meshing, case preflight, topology conversion, and turbulence execution.
- Extended the host tests from contract-shape assertions into real accepted and rejected pipeline coverage for completed runtime execution, geometry rejection, mesh rejection, and case-preflight rejection.

## Task Commits

Each task was committed atomically:

1. **Task 1: Create the host-facing facade project and freeze the public single-case contract family** - `1d1acdd` (`test`), `672e9ce` (`feat`)
2. **Task 2: Implement the single-case orchestration backbone and foundational host tests** - `31889d5` (`feat`)

## Files Created/Modified

- `CustomFoilSolver.sln` - adds the new host library and host test project
- `src/CustomFoilSolver/CustomFoilSolver.csproj` - top-level host-facing library surface
- `src/CustomFoilSolver/Contracts/SingleCaseSolveRequest.cs` - host request composed from existing geometry, mesh, case, and solver contracts
- `src/CustomFoilSolver/Contracts/SingleCaseSolveResult.cs` - stage-aware geometry, mesh, case, and runtime result branches
- `src/CustomFoilSolver/Progress/SolverProgress.cs` - milestone-based progress payload for host callers
- `src/CustomFoilSolver/Pipeline/PreparedRunArtifacts.cs` - accepted setup seam for imported geometry, mesh, preflight, run request, and topology
- `src/CustomFoilSolver/Services/ICustomFoilSolver.cs` - public async single-case facade contract
- `src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs` - end-to-end host orchestration over the existing synchronous pipeline
- `tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj` - host API test project
- `tests/CustomFoilSolver.Tests/SingleCaseSolveAsyncTests.cs` - accepted completion and typed rejection coverage through the new facade
- `tests/CustomFoilSolver.Meshing.Tests/Diagnostics/MeshQualityEvaluatorTests.cs` - fixed an exposed compile issue blocking the required solution build during Task 1

## Decisions Made

- Kept the host API thin by composing the existing leaf contracts instead of duplicating geometry, meshing, flow, or numerics shapes into a separate DTO catalog.
- Returned typed rejected branches for normal domain failures so host callers do not need to infer stage failures from exceptions.
- Preserved the verified synchronous numerics kernel and wrapped it behind an async facade instead of rewriting solver execution in the host layer.

## Deviations from Plan

### Auto-fixed Issues

**1. Existing meshing test compile break surfaced during the Wave 1 RED step**
- **Found during:** Task 1
- **Issue:** A pre-existing compile issue in `MeshQualityEvaluatorTests.cs` blocked the required `dotnet build CustomFoilSolver.sln` verification for the new host project.
- **Fix:** Repaired the test inline so the solution build could pass before Task 1 was committed.
- **Files modified:** `tests/CustomFoilSolver.Meshing.Tests/Diagnostics/MeshQualityEvaluatorTests.cs`
- **Verification:** `dotnet build CustomFoilSolver.sln`
- **Committed in:** `672e9ce`

---

**Total deviations:** 1 auto-fixed
**Impact on plan:** No scope creep. The fix was necessary to preserve the required build gate for the new host workspace.

## Issues Encountered

- The first executor run stopped after Task 1, so Task 2 and the docs/state closeout were resumed locally from the committed checkpoint rather than being rerun from scratch.

## User Setup Required

None - no external setup or tooling changes required.

## Next Phase Readiness

- 06-02 can now harden real cancellation through meshing, topology conversion, and the solver loops without changing the host-facing single-case signature.
- 06-03 can layer a thin sweep API on top of the new `PreparedRunArtifacts` seam instead of rebuilding geometry and mesh preparation from scratch.

## Self-Check: PASSED

---
*Phase: 06-net-library-api-and-async-integration*
*Completed: 2026-03-12*
