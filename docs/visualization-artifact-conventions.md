# Visualization Artifact Conventions

Phase 13 adds review-oriented visualization artifacts on top of the Phase 12 export snapshot.

Phase 14 hardens the host-facing integration around those artifacts. Visualization remains explicitly requested; it is not forced into the default `RunSingleAsync(...)` result.

## Quality Controls

The ordinary and benchmark visualization paths now share one small preset family:

- `Preview`
- `Review`
- `DenseReview`

The default host-facing preset is `Review`. Advanced callers may override grid columns and rows explicitly.

The current shipped artifact style is still `SampledSvgHeatmapV1`. That means the output is deterministic and useful for inspection, but it is not yet a final contour-grade rendering system. The API and artifact metadata should be interpreted honestly with that limit in mind.

## Ordinary Host Workflow

`ICustomFoilSolver.RunSingleVisualizationAsync(...)` is the explicit ordinary-case solve-plus-visualization path.

- It keeps `RunSingleAsync(...)` lean and unchanged.
- It returns typed rejected, non-converged, and completed branches.
- It returns both raw sampled visualization data and the written artifact bundle on successful converged runs.

## Ordinary Solved Cases

`VisualizationArtifactWriter` writes one deterministic directory per requested artifact id:

- `{id}-visualization-summary.json`
- `{id}-visualization-report.md`
- `{id}-field-grid.csv`
- `{id}-surface-review.csv`
- `{id}-pressure-contour.svg`
- `{id}-speed-contour.svg`
- `{id}-cp-plot.svg`
- `{id}-wall-shear-plot.svg`

The field grid is a regular sampled grid derived from `FieldExportSnapshot`. It is not a second direct projection from live solver state. Uncovered samples are explicit through the `covered` column in CSV and null channel values in the host payload.

Surface review artifacts stay grouped by body in canonical input order. The first shipped surface channels are:

- `Cp`
- `ApproximateWallShearStressMagnitudePascal`

These are review artifacts, not a full in-library plotting system. The shipped field contours are lightweight SVG heatmaps for pressure and speed magnitude, intended for quick inspection and regression artifacts.

## Promoted Benchmark Cases

Promoted benchmark visualization artifacts reuse the same sampled-grid and review-artifact pipeline as ordinary solved cases. Benchmark packaging adds benchmark-specific summary files and point grouping, but does not fork the underlying visualization generation path.

`ICustomFoilSolver.ExportBenchmarkVisualizationAsync(...)` accepts the same quality preset and advanced override model as the ordinary visualization path, so the promoted benchmark pair and ordinary solved cases stay aligned on one visualization core.
