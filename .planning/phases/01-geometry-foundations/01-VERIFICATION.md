Status: gaps_found

# Phase 01 Verification

## Scope checked

- Read `.planning/ROADMAP.md`, `.planning/REQUIREMENTS.md`, `.planning/STATE.md`, all `01-0*-PLAN.md`, and all `01-0*-SUMMARY.md` under `.planning/phases/01-geometry-foundations`.
- Reviewed the Phase 01 implementation in `src/CustomFoilSolver.Geometry` and the supporting tests/fixtures in `tests/CustomFoilSolver.Geometry.Tests`.
- Ran `dotnet test tests/CustomFoilSolver.Geometry.Tests/CustomFoilSolver.Geometry.Tests.csproj` on 2026-03-10: 35 passed, 0 failed.

## Verdict

Phase 01 achieved most of the geometry foundation, but it did not fully deliver the phase goal from `.planning/ROADMAP.md:20`: canonical single- and multi-element geometry ingestion with explicit aerodynamic conventions.

What is solid:

- `GEOM-01` is materially satisfied. The typed request contract requires explicit chord and declared elements (`src/CustomFoilSolver.Geometry/Import/GeometryImportContracts.cs:29-69`), the SELIG parser accepts noisy standard files and reversed traversal (`src/CustomFoilSolver.Geometry/Selig/SeligParser.cs:8-90`), and acceptance coverage exists for noisy single-element import (`tests/CustomFoilSolver.Geometry.Tests/Import/GeometryImporterTests.cs:10-35`).
- `GEOM-03` is materially satisfied. Unsafe geometry is rejected through the validation gate (`src/CustomFoilSolver.Geometry/Validation/GeometryValidator.cs:17-32`) and NetTopologySuite-backed topology checks (`src/CustomFoilSolver.Geometry/Validation/SectionTopologyAnalyzer.cs:18-156`), with tests for self-intersection, overlap, containment, and below-tolerance gaps (`tests/CustomFoilSolver.Geometry.Tests/Validation/GeometryValidatorTests.cs:9-88`, `tests/CustomFoilSolver.Geometry.Tests/Import/GeometryImporterTests.cs:71-125`).
- `GEOM-04` is materially satisfied. Accepted imports carry explicit reference chord, area, unit span, and axis metadata (`src/CustomFoilSolver.Geometry/Reference/ReferenceGeometryFactory.cs:5-36`, `src/CustomFoilSolver.Geometry/Sections/SectionGeometry.cs:19-50`), and those conventions are documented for downstream phases (`docs/geometry-import-conventions.md:3-18`).

## Gaps

1. `GEOM-02` is not fully achieved because multi-element canonicalization distorts physical geometry.

- The Phase 01 goal and success criteria require trustworthy multi-element import (`.planning/ROADMAP.md:20-26`), and Plan `01-02` explicitly says multi-element requests should become "canonical physical-space section objects" (`.planning/phases/01-geometry-foundations/01-02-PLAN.md:22-24`).
- `GeometryImporter.BuildSectionElement` computes `normalizedChord` per element, then applies `scale = request.PhysicalReferenceChord / normalizedChord` (`src/CustomFoilSolver.Geometry/Import/GeometryImporter.cs:100-114`).
- That means each element is independently stretched to the full requested reference chord. In the NASA three-element fixture, the raw flap spans `x = 2.80..3.20` with a local chord of `0.40` (`tests/CustomFoilSolver.Geometry.Tests/Fixtures/Geometry/Corpus/nasa-tmr-three-element.json:21-23`), but the regression manifest locks the canonical flap at `x = 7.0..8.0` while the section reference chord remains `1.0` (`tests/CustomFoilSolver.Geometry.Tests/Fixtures/Geometry/fixture-manifest.json:79-108`).
- `GeometryRegressionTests` then asserts those distorted feature points as the correct semantic contract (`tests/CustomFoilSolver.Geometry.Tests/Reference/GeometryRegressionTests.cs:24-48`).
- Result: element IDs and order are preserved, but the multi-element section is not canonical in physical space. Phase 2 meshing would inherit the wrong body sizes and separations.

2. One Plan 01-03 must-have is specified but not enforced: mixed-tolerance duplicate-point cleanup.

- Plan `01-03` requires duplicate-point cleanup and near-contact checks to follow an explicit mixed tolerance policy (`.planning/phases/01-geometry-foundations/01-03-PLAN.md:18-20`, `.planning/phases/01-geometry-foundations/01-03-PLAN.md:98-103`).
- The policy exists in `GeometryValidationOptions.GetDuplicatePointTolerance` (`src/CustomFoilSolver.Geometry/Validation/GeometryValidationOptions.cs:43-61`) and the code taxonomy exists in `GeometryDiagnosticCodes.NormalizeDuplicatePoint` (`src/CustomFoilSolver.Geometry/Diagnostics/GeometryDiagnosticCodes.cs:9`).
- But the import path does not use either. The parser only removes exact repeated trailing-edge endpoints (`src/CustomFoilSolver.Geometry/Selig/SeligParser.cs:58-66`), and the only in-repo references to `GetDuplicatePointTolerance` / `NormalizeDuplicatePoint` outside declarations are test-only (`tests/CustomFoilSolver.Geometry.Tests/Validation/GeometryDiagnosticsTests.cs:12`, `:92`).
- This is secondary to the multi-element canonicalization issue, but it means one explicit Phase 01 must-have is only documented, not implemented.

## Requirement accounting

All Phase 01 requirement IDs are accounted for in `.planning/REQUIREMENTS.md` and in the Phase 01 plans:

| Requirement | Requirement file | Phase 01 plans claiming it | Verification result |
| --- | --- | --- | --- |
| `GEOM-01` | `.planning/REQUIREMENTS.md:10` | `01-01`, `01-02`, `01-05` | Satisfied |
| `GEOM-02` | `.planning/REQUIREMENTS.md:11` | `01-01`, `01-02`, `01-04`, `01-05` | Not satisfied for canonical multi-element physical geometry |
| `GEOM-03` | `.planning/REQUIREMENTS.md:12` | `01-03`, `01-04` | Satisfied |
| `GEOM-04` | `.planning/REQUIREMENTS.md:13` | `01-05` | Satisfied |

Traceability is complete. The failure is implementation-level, not planning-level.

## Phase 2 readiness

Phase 2 should not build on the current multi-element geometry contract yet. Before meshing depends on Phase 01, the importer and regression corpus need to be corrected so multi-element sections use one section-level canonical transform instead of per-element chord scaling.
