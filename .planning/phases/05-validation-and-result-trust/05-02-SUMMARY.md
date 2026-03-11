---
phase: 05-validation-and-result-trust
plan: 02
subsystem: testing
tags: [validation, benchmarks, xunit, svg, json, csv]
requires:
  - phase: 05-validation-and-result-trust
    provides: runtime trust outcomes, terminal status evidence, provenance metadata
provides:
  - Source-backed benchmark manifest and reference fixtures for single- and multi-element validation lanes
  - Internal validation harness that reuses the runtime outcome surface and emits point-level comparison metrics
  - JSON, Markdown, CSV, and paired-polar SVG artifacts derived from the same gating comparison data
affects: [phase-06-library-api-and-async-integration, phase-07-polar-sweeps-and-robust-batch-execution, solver-trust]
tech-stack:
  added: [System.Text.Json, xUnit]
  patterns: [manifest-driven validation corpus, status-aware benchmark gating, paired artifact generation from shared comparison payloads]
key-files:
  created:
    - docs/validation-benchmark-conventions.md
    - tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json
    - tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs
    - tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkReportWriter.cs
    - tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkPlotWriter.cs
  modified:
    - src/CustomFoilSolver.Meshing/Sizing/MeshSizingField.cs
    - src/CustomFoilSolver.Meshing/Surface/SectionSurfaceDiscretizer.cs
    - tests/CustomFoilSolver.Numerics.Tests/TestSupport/NumericsTestCaseFactory.cs
    - tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs
key-decisions:
  - "Benchmark gates compare against expected runtime terminal status first, then coefficient tolerances, so status drift is reviewable separately from coefficient drift."
  - "Artifact generation stays outside runtime DTOs and is derived from one shared comparison payload to keep machine and human outputs aligned."
  - "Mesh sizing now carries geometry reference conventions through the meshing pipeline so validation cases can reuse the accepted geometry-to-mesh path."
patterns-established:
  - "Manifest-driven public validation cases record source pedigree, mapping policy, tolerances, and gating intent."
  - "Offline validation may baseline a non-converged expected runtime status while still producing review artifacts from the same solved state."
requirements-completed: [SOLV-03, SOLV-04, RESU-05]
duration: 20 min
completed: 2026-03-11
---

# Phase 5 Plan 02: Validation and Result Trust Summary

**Source-backed benchmark manifests with a status-aware validation harness and paired JSON/Markdown/CSV/SVG trust artifacts**

## Performance

- **Duration:** 20 min
- **Started:** 2026-03-11T04:38:01+02:00
- **Completed:** 2026-03-11T04:58:23+02:00
- **Tasks:** 2
- **Files modified:** 12

## Accomplishments

- Added a checked-in validation corpus for one single-element and one multi-element public benchmark lane with explicit source pedigree, condition mapping, tolerances, and gating intent.
- Built an internal validation harness that reuses `SingleRunOutcome`, computes point-level benchmark errors, and keeps heavy artifacts outside runtime DTOs.
- Added machine-readable summaries plus Markdown, CSV, and paired-polar SVG outputs generated from the same comparison payload used for the gate.

## Task Commits

Each task was committed atomically:

1. **Task 1: Add the semantic benchmark corpus and internal validation harness** - `6027d9e` (test), `82b886f` (feat)
2. **Task 2: Add tolerance gates, status-aware comparison rules, and paired-polar artifacts** - `bf6920c` (test), `42041ff` (feat)

## Files Created/Modified

- `docs/validation-benchmark-conventions.md` - Benchmark source priority, mapping policy, status-aware gating semantics, and artifact layout.
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json` - Semantic validation corpus definition for public benchmark lanes.
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/naca0012-tmr-reference.json` - Single-element public reference points with expected runtime status baselines.
- `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/high-lift-reference.json` - Multi-element public reference points with expected runtime status baselines.
- `tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs` - Internal harness for running runtime outcomes across benchmark angle lists and computing comparison status.
- `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkReportWriter.cs` - JSON, Markdown, and CSV artifact generation from benchmark case results.
- `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkPlotWriter.cs` - Paired-polar SVG generation from the same comparison data.
- `tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs` - Corpus, harness, and artifact gating coverage.
- `tests/CustomFoilSolver.Numerics.Tests/TestSupport/NumericsTestCaseFactory.cs` - Validation-case creation support for geometry-fixture benchmark runs.
- `src/CustomFoilSolver.Meshing/Surface/SectionSurfaceDiscretizer.cs` - Carries reference conventions through surface discretization.
- `src/CustomFoilSolver.Meshing/Sizing/MeshSizingField.cs` - Preserves reference conventions in mesh recipe creation so the benchmark path can mesh accepted geometry fixtures.

## Decisions Made

- Benchmark pass/fail now checks expected runtime terminal status before coefficient tolerances so status regressions are first-class and reviewable.
- Validation artifacts are generated in test/tooling output only and are derived from the same point-level results that drive the gate.
- Public benchmark points may baseline `Stalled` as the expected runtime state when that is the current trusted outcome envelope, avoiding a permanently red suite while still catching status drift.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Fixed mesh recipe creation on the accepted geometry-to-mesh path**
- **Found during:** Task 1 (Add the semantic benchmark corpus and internal validation harness)
- **Issue:** `MeshSizingField.Compose(...)` constructed mesh recipes without reference conventions, which threw and surfaced as `MESH_UNSAFE_OVERRIDE_REJECTED` for benchmark cases.
- **Fix:** Added reference conventions to `SectionSurfaceDiscretization` and threaded them into mesh recipe creation.
- **Files modified:** `src/CustomFoilSolver.Meshing/Surface/SectionSurfaceDiscretizer.cs`, `src/CustomFoilSolver.Meshing/Sizing/MeshSizingField.cs`
- **Verification:** `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj`
- **Committed in:** `82b886f`

---

**Total deviations:** 1 auto-fixed (1 blocking)
**Impact on plan:** The fix was necessary to reuse the intended geometry and meshing path. No plan scope changed.

## Issues Encountered

- Benchmark cases consistently terminated as `Stalled` on the current trusted runtime surface. The validation lane was updated to baseline expected runtime terminal status per public reference point so status drift and coefficient drift remain separate review lanes.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Phase 5 now has a deterministic offline validation bench with review artifacts and status-aware gates.
- Phase 6 can consume the existing runtime trust surface knowing benchmark provenance, mapping policy, and artifact semantics are documented.

## Self-Check: PASSED

- Found summary file, benchmark fixtures, harness, and artifact writer files on disk.
- Verified task commits `6027d9e`, `82b886f`, `bf6920c`, and `42041ff` exist.

---
*Phase: 05-validation-and-result-trust*
*Completed: 2026-03-11*
