# Plan 12-03 Summary

## What shipped

- Added `SingleCaseFieldExportRequest` and `FieldExportResult` host contracts.
- Extended `ICustomFoilSolver` and `CustomFoilSolverFacade` with `ExportSingleCaseAsync(...)`.
- Added host-level API tests covering successful export, setup rejection, and non-converged solve behavior.

## Key details

- Field export is opt-in and separate from `RunSingleAsync`, so the normal solve contract remains lean.
- The new API reuses the shipped import, meshing, case validation, and turbulence solve path before writing artifacts.
- Successful exports return typed artifact paths for `VTK`, cell `CSV`, and surface `CSV`; non-converged solves return a typed `NotConverged` branch with the solver outcome.

## Verification

- `dotnet test tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj --filter "FullyQualifiedName~FieldExportApiTests" -m:1`

## Outcome

Wave 3 completed successfully. Phase 12 now exposes a supported async field-export surface without inflating the default single-case result path.
