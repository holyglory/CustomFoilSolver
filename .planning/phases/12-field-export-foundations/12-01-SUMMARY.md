# Plan 12-01 Summary

## What shipped

- Added the canonical numerics-owned export snapshot in `CustomFoilSolver.Numerics.Export`.
- Added `FieldExportProjector` to project converged solver state into immutable cell, surface, and metadata export payloads.
- Added `TurbulentFlowSolver.CreateFieldExportSnapshot(...)` so export uses the real shipped solve state instead of a parallel diagnostic path.

## Key details

- Cell-centered export now includes `u`, `v`, speed magnitude, pressure, `k`, and `omega`.
- Each exported cell also carries deterministic geometry data: center, area, original cell id, and ordered polygon vertices.
- Surface export preserves canonical body order and now includes existing `Cp` plus `ApproximateWallShearStressMagnitudePascal`, explicitly labeled as an approximate first-version wall-shear-style quantity.

## Verification

- `dotnet test tests/CustomFoilSolver.Numerics.Tests/CustomFoilSolver.Numerics.Tests.csproj --filter "FullyQualifiedName~FieldExportProjectorTests" -m:1`

## Outcome

Wave 1 completed successfully. Phase 12 now has one truthful export payload that later file writers and host APIs can consume without recomputing field values.
