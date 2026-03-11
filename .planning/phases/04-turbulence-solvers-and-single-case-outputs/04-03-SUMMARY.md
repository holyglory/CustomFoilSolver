---
phase: 04-turbulence-solvers-and-single-case-outputs
plan: 03
subsystem: numerics
tags: [results, forces, cp, outputs, turbulence]
requires:
  - phase: 04-turbulence-solvers-and-single-case-outputs
    provides: explicit turbulence run contracts, shared model selection, and a verified raw turbulent solve surface
provides:
  - wall-face force and coefficient extraction in freestream axes
  - body-grouped canonical-order Cp extraction
  - shared host-facing single-run result objects for both turbulence models
affects: [phase-05-validation-and-result-trust, phase-06-dotnet-library-api-and-async-integration]
tech-stack:
  added: []
  patterns: [host-facing result wrapper over raw solve state, explicit wall-surface provenance from compact topology]
key-files:
  created:
    - src/CustomFoilSolver.Numerics/Results/SingleRunResult.cs
    - src/CustomFoilSolver.Numerics/Surface/SurfaceForceIntegrator.cs
    - src/CustomFoilSolver.Numerics/Surface/SurfacePressureExtractor.cs
    - docs/single-run-output-conventions.md
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Results/single-run-output-manifest.json
    - tests/CustomFoilSolver.Numerics.Tests/Results/SingleRunResultTests.cs
    - tests/CustomFoilSolver.Numerics.Tests/Surface/SurfaceForceIntegratorTests.cs
  modified:
    - src/CustomFoilSolver.Numerics/Mesh/ControlVolumeMesh.cs
    - src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs
    - tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj
key-decisions:
  - "Host-facing aerodynamic outputs land through TurbulentFlowSolver.RunSingle(...) while the raw Run(...) surface remains available for lower-level numerics work."
  - "Canonical Cp ordering comes from explicit wall-surface traversal in ControlVolumeMesh, not accidental boundary face id order."
patterns-established:
  - "Pattern: completed turbulent solve state is the single source of truth for host-facing aerodynamic outputs."
  - "Pattern: output regressions freeze result shape and deterministic bands through manifest fixtures without claiming Phase 5 trust semantics."
requirements-completed:
  - RESU-01
  - RESU-02
  - RESU-03
  - RESU-04
duration: 27 min
completed: 2026-03-11
---

# Phase 4 Plan 03: Single-Run Output Extraction Summary

**Completed Phase 4 by adding wall-force integration, body-grouped Cp extraction, and a shared host-facing single-run result surface for both turbulence models**

## Performance

- **Duration:** 27 min
- **Started:** 2026-03-11T00:22:39Z
- **Completed:** 2026-03-11T00:49:34Z
- **Tasks:** 2
- **Files modified:** 10

## Accomplishments
- Added `SurfaceForceIntegrator` to resolve wall-face pressure plus shear into `Lift`, `Drag`, `Cx`, `Cy`, and the frozen `reference chord x unit span` area convention.
- Added `SurfacePressureExtractor` plus compact-topology wall-surface traversal so `Cp` is grouped by body and emitted in deterministic canonical order for single- and multi-element sections.
- Added `SingleRunResult` and `TurbulentFlowSolver.RunSingle(...)` so both `StandardKOmega` and `SstKOmega` return one shared host-facing result object with outputs, warnings, and model metadata.

## Task Commits

Implementation for both plan tasks landed together because force extraction, Cp extraction, and the host-facing result wrapper share the same solve-state boundary and regression fixtures:

1. **Task 1 + Task 2: Add aerodynamic output extraction and the shared single-run result contract** - `96fec88` (`feat`)

Plan metadata is recorded in the closing docs commit for `04-03`.

## Files Created/Modified

- `src/CustomFoilSolver.Numerics/Mesh/ControlVolumeMesh.cs` - explicit wall-surface traversal and grouped body provenance
- `src/CustomFoilSolver.Numerics/Surface/SurfaceForceIntegrator.cs` - pressure-plus-shear integration and coefficient conversion
- `src/CustomFoilSolver.Numerics/Surface/SurfacePressureExtractor.cs` - body-grouped canonical-order Cp extraction
- `src/CustomFoilSolver.Numerics/Results/SingleRunResult.cs` - shared Phase 4 single-run result contract and metadata
- `src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs` - `RunSingle(...)` wrapper over the verified turbulent solve surface
- `docs/single-run-output-conventions.md` - output-axis, reference-area, warning, and grouped-Cp conventions
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Results/single-run-output-manifest.json` - deterministic result regression fixtures for single- and multi-element runs
- `tests/CustomFoilSolver.Numerics.Tests/Results/SingleRunResultTests.cs` - shared result-surface and repeatability coverage
- `tests/CustomFoilSolver.Numerics.Tests/Surface/SurfaceForceIntegratorTests.cs` - analytic wall-force integration coverage
- `tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj` - fixture copy rules for result manifests

## Decisions Made

- Preserve the raw turbulent solve API and add a host-facing wrapper instead of replacing lower-level numerics access with the new result object.
- Move explicit wall-surface ordering into `ControlVolumeMesh` so later validation and API layers reuse the same canonical provenance path.

## Deviations from Plan

No material deviations.

- The plan allowed either a compact-topology extension or a separate provenance helper for canonical wall traversal; the implementation chose the compact-topology route in `ControlVolumeMesh`.

## Issues Encountered

- The full numerics lane needed a longer command timeout than earlier waves because the new result regression fixtures exercise both turbulence models across single- and multi-element cases.
- Microsoft Defender flagged a one-off reflective PowerShell inspection command while I was probing deterministic output values; I switched back to ordinary test-driven capture and removed the temporary helper before the final verification pass.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Phase 5 can now classify solve credibility and add provenance on top of one stable single-run result shape.
- Result regression fixtures already freeze repeatable output bands for both turbulence models and both single- and multi-element cases.

---
*Phase: 04-turbulence-solvers-and-single-case-outputs*
*Completed: 2026-03-11*
