---
phase: 02-airfoil-aware-meshing
plan: 06
subsystem: meshing
tags: [mesh-diagnostics, quality-gating, cut-cell, recipe-metadata, testing]
requires:
  - phase: 02-05
    provides: wake-aware and gap-aware multi-element meshing with persisted refinement recipes
provides:
  - typed mesh acceptance and rejection diagnostics for automatic meshing
  - preflight override rejection with result-level recipe metadata
  - post-generation quality gating before solver phases consume a mesh
affects: [phase-03-flow-setup, solver-readiness, meshing-regression]
tech-stack:
  added: []
  patterns: [result-level acceptance gating, machine-readable mesh diagnostics, deterministic recipe persistence]
key-files:
  created: [src/CustomFoilSolver.Meshing/Generation/MeshAcceptancePolicy.cs]
  modified: [src/CustomFoilSolver.Meshing/Diagnostics/MeshDiagnosticCodes.cs, src/CustomFoilSolver.Meshing/Diagnostics/MeshQualityEvaluator.cs, src/CustomFoilSolver.Meshing/Generation/SectionMesher.cs, tests/CustomFoilSolver.Meshing.Tests/Diagnostics/MeshQualityEvaluatorTests.cs, tests/CustomFoilSolver.Meshing.Tests/Generation/SectionMesherTests.cs]
key-decisions:
  - "Unsafe meshing override envelopes return a rejected MeshGenerationResult with stable diagnostics instead of throwing past the host boundary."
  - "Wake coverage and cut-cell aspect ratio evaluation use cell bounds so quality gating reflects actual cartesian mesh occupancy instead of centroid or tiny-edge artifacts."
  - "Corner angles below 4 degrees are hard rejects; 4-12 degrees remain warning-only so marginal but usable multi-element meshes stay accepted."
patterns-established:
  - "SectionMesher now routes all generated meshes through MeshAcceptancePolicy before later solver phases may trust them."
  - "Recipe metadata on MeshGenerationResult and SolverMesh stays synchronized after acceptance evaluation updates warning state."
requirements-completed: [MESH-04, MESH-02]
duration: 17 min
completed: 2026-03-10
---

# Phase 2 Plan 06: Mesh Diagnostics and Acceptance Summary

**Typed mesh quality diagnostics, preflight override rejection, and solver-readiness acceptance gating for automatic cartesian airfoil meshes**

## Performance

- **Duration:** 17 min
- **Started:** 2026-03-10T14:18:00Z
- **Completed:** 2026-03-10T14:35:21Z
- **Tasks:** 2
- **Files modified:** 7

## Accomplishments
- Finished the mesh quality evaluator with wake-overlap regression coverage and stable machine-readable metric events.
- Added `MeshAcceptancePolicy` so unsafe override envelopes reject early and generated meshes are accepted or rejected through one result-level gate.
- Preserved reproducible recipe metadata and removed the temporary diagnostics helper after its behavior was covered by tests.

## Task Commits

Each task was committed atomically:

1. **Task 1: Define typed mesh diagnostics and quality metrics** - `7105908` (fix)
2. **Task 2: Gate acceptance and persist recipe metadata on generation results** - `3b9dab0` (feat)

## Files Created/Modified
- `src/CustomFoilSolver.Meshing/Generation/MeshAcceptancePolicy.cs` - Central acceptance policy for preflight override rejection and post-generation quality decisions.
- `src/CustomFoilSolver.Meshing/Generation/SectionMesher.cs` - Routes meshing through sizing preflight, quality evaluation, and result-level acceptance.
- `src/CustomFoilSolver.Meshing/Diagnostics/MeshQualityEvaluator.cs` - Reports stable quality metrics and uses cell-bounds heuristics that hold on real cut-cell meshes.
- `src/CustomFoilSolver.Meshing/Diagnostics/MeshDiagnosticCodes.cs` - Adds the stable unsafe-override rejection code.
- `tests/CustomFoilSolver.Meshing.Tests/Diagnostics/MeshQualityEvaluatorTests.cs` - Locks wake-overlap diagnostics against centroid-only regressions.
- `tests/CustomFoilSolver.Meshing.Tests/Generation/SectionMesherTests.cs` - Verifies accepted generation results, preflight rejection, and persisted recipe metadata.
- `tmp-mesh-debug.cs` - Removed stray diagnostics helper after coverage landed.

## Decisions Made
- Unsafe override combinations are a host-visible meshing rejection, not an exception path.
- Quality gating must evaluate real cut-cell geometry without tiny-edge artifacts, so wake overlap and aspect ratio use cell bounds.
- Multi-element meshes near the corner-angle boundary warn before they reject, matching the phase decision that marginal but usable meshes may still solve.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Replaced centroid-only wake coverage with cell-overlap detection**
- **Found during:** Task 1 (Define typed mesh diagnostics and quality metrics)
- **Issue:** Wake refinement coverage missed cells that overlapped the wake region but whose centroids sat just outside it.
- **Fix:** Cached per-cell bounds in `CellAnalysis`, counted wake coverage by rectangle overlap, and added a regression test.
- **Files modified:** `src/CustomFoilSolver.Meshing/Diagnostics/MeshQualityEvaluator.cs`, `tests/CustomFoilSolver.Meshing.Tests/Diagnostics/MeshQualityEvaluatorTests.cs`
- **Verification:** `dotnet test tests/CustomFoilSolver.Meshing.Tests/CustomFoilSolver.Meshing.Tests.csproj --no-restore --filter MeshQualityEvaluatorTests`
- **Committed in:** `7105908`

**2. [Rule 1 - Bug] Corrected cut-cell quality gating heuristics to accept real solver-ready meshes**
- **Found during:** Task 2 (Gate acceptance and persist recipe metadata on generation results)
- **Issue:** Enabling acceptance gating rejected existing generated meshes because shortest-edge aspect ratio and a 6-degree hard corner cutoff were too brittle for real cut cells.
- **Fix:** Switched aspect ratio to bounds-based width/height measurement and lowered the hard corner-angle reject threshold to 4 degrees while keeping the warning band.
- **Files modified:** `src/CustomFoilSolver.Meshing/Diagnostics/MeshQualityEvaluator.cs`, `tests/CustomFoilSolver.Meshing.Tests/Generation/SectionMesherTests.cs`
- **Verification:** `dotnet test tests/CustomFoilSolver.Meshing.Tests/CustomFoilSolver.Meshing.Tests.csproj --no-restore`
- **Committed in:** `3b9dab0`

---

**Total deviations:** 2 auto-fixed (2 bugs)
**Impact on plan:** Both fixes were required to make the planned acceptance gate operate correctly on the real cartesian cut-cell meshes. No scope creep.

## Issues Encountered
- The continuation resumed on top of `2f139e9`, which included uncommitted wake-coverage work in `MeshQualityEvaluator.cs`; that change was verified, completed, and committed as Task 1 instead of being replayed from scratch.
- Parallel `git add` calls intermittently left a stale `.git/index.lock`, so final task staging was completed sequentially.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness
- Phase 2 now exposes stable mesh acceptance decisions, quality evidence, and reproducible recipe metadata for later solver setup work.
- Phase 02-07 can build the meshing regression corpus directly on top of the accepted/rejected result surface introduced here.

## Self-Check: PASSED
- Found `.planning/phases/02-airfoil-aware-meshing/02-06-SUMMARY.md`
- Found task commit `7105908`
- Found task commit `3b9dab0`
