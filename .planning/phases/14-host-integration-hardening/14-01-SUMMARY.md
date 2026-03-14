# Plan 14-01 Summary

## What shipped

- Added `SingleCaseVisualizationRequest` and `SingleCaseVisualizationResult` as the dedicated ordinary-case visualization host contracts.
- Added `VisualizationQualityPreset`, `VisualizationRequestOptions`, and `VisualizationRealizedQuality`.
- Added focused contract tests for preset defaults, override validation, typed non-success branches, and separation from the standard solve result.

## Key details

- Visualization is now explicitly requested through its own host workflow instead of widening `RunSingleAsync(...)`.
- The public quality model is intentionally small: `Preview`, `Review`, and `DenseReview`, plus optional explicit row and column overrides.
- Realized quality carries an explicit honesty note that the current shipped artifact style is `SampledSvgHeatmapV1`, which is deterministic and reviewable but not yet contour-grade.

## Verification

- `dotnet test tests/CustomFoilSolver.Tests/CustomFoilSolver.Tests.csproj --filter "FullyQualifiedName~VisualizationContractTests" -m:1`

## Outcome

Wave 1 completed successfully. Phase 14 now has a frozen host-facing visualization contract that stays opt-in, quality-aware, and typed for non-success outcomes.
