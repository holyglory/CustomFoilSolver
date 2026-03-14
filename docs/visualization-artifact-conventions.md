# Visualization Artifact Conventions

Phase 13 adds review-oriented visualization artifacts on top of the Phase 12 export snapshot.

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
