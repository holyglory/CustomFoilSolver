# Field Export Conventions

Phase 12 field export is an opt-in artifact path. It does not change the default `RunSingleAsync` result contract.

## Formats

- `VTK` is the primary topology-preserving export for external visualization tools.
- `CSV` is the companion inspection/export surface.
- `CSV` is split into:
  - one cell table
  - one grouped surface table

## Required Cell Channels

Every Phase 12 field export includes cell-centered:

- `velocityX`
- `velocityY`
- `speedMagnitude`
- `pressure`
- `turbulentKineticEnergy`
- `specificDissipationRate`

The export also includes deterministic cell geometry data:

- cell index
- original cell id
- cell center
- cell area
- ordered polygon vertices

## Surface Channels

Every Phase 12 field export includes grouped surface samples per body in canonical body order.

Surface samples currently include:

- `cp`
- `approximateWallShearStressMagnitudePascal`

`approximateWallShearStressMagnitudePascal` is a first-version derived wall quantity based on local tangent speed, effective viscosity, and cell-to-wall distance from the shipped solver state. It is intentionally named as an approximate wall-shear-style export, not a higher-fidelity wall-function or experimental wall-stress claim.

## File Layout

The host writer creates one directory per export id under the caller-provided output root:

- `{exportId}.vtk`
- `{exportId}-cells.csv`
- `{exportId}-surfaces.csv`

The export id is sanitized for filesystem safety before writing.
