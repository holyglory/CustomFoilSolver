# Meshing Conventions

Phase 2 freezes a small host-facing meshing contract for later solver and API work:

- Supported presets are `SolverDefault`, `HighLiftGapAware`, and `ValidationFarfield`.
- Presets are intent-level starting points, not raw meshing knobs. Overrides stay section-wide and deterministic.
- `SolverDefault` is the normal solver-ready path. `HighLiftGapAware` tightens multi-element gap and wake treatment. `ValidationFarfield` expands the outer domain for drag-sensitive or validation work.

Wall treatment is solver-oriented and always records the assumption that produced the mesh:

- `MeshGenerationRequest` may carry an operating-point hint, but every accepted or rejected result still returns `MeshRecipeMetadata`.
- When no operating hint is supplied, the mesher uses the conservative default wall-spacing envelope and persists that assumption in `MeshRecipeMetadata.WallSpacing`.
- `MeshRecipeMetadata` is the source of truth for preset, effective override summary, wall-spacing assumption, reference chord, and explicit wake plus gap refinement regions.

Phase 2 warning and rejection policy is explicit:

- Unsafe override envelopes reject with stable `MESH_*` error codes instead of throwing through the host boundary.
- Marginal but usable meshes may remain `Accepted = true` with warning diagnostics, including narrow-gap layer relaxation and corner-angle warnings.
- Callers should key behavior off diagnostic codes and recipe metadata, not freeform message text or raw mesh snapshots.

Regression coverage for Phase 2 stays semantic:

- The oracle is accepted versus rejected status, body identity, stable diagnostic codes, recipe metadata, wake-region presence, and bounded cell-count or cut-cell-count ranges.
- The regression corpus intentionally does not snapshot full raw meshes.
