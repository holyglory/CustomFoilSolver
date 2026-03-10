# Phase 2: Airfoil-Aware Meshing - Context

**Gathered:** 2026-03-10
**Status:** Ready for planning

<domain>
## Phase Boundary

Generate solver-ready 2D external-flow meshes from imported single-element and multi-element section geometry inside the library. This phase covers automatic meshing, boundary-layer treatment, wake/gap handling, and mesh-quality diagnostics. Solver physics, operating conditions, and execution remain in later phases.

</domain>

<decisions>
## Implementation Decisions

### Mesh Control Surface
- Phase 2 should expose a small preset family plus optional overrides, not a raw expert-only mesh API.
- Built-in profiles should be a small named set rather than one single mode or many specialized variants.
- The default mesh should prioritize solver-ready quality for later standard k-omega and SST runs, not fast preview meshing.
- The effective meshing recipe should be preserved in mesh output/report metadata for reproducibility.
- Overrides should be intent-level and section-wide rather than low-level raw knobs or per-element tuning.
- Unsafe override requests should be rejected with diagnostics rather than silently clamped.
- Preset behavior may evolve over time; preset names do not need to be treated as a strict compatibility contract.
- Meshing should be deterministic for identical geometry and meshing inputs.
- Phase 2 should not include a "force mesh anyway" escape hatch.
- Mesh generation may succeed with warnings when quality is below target but not outright invalid.

### Boundary-Layer Behavior
- The default wall-layer strategy should be wall-resolved and solver-oriented.
- All solid bodies in a multi-element section should receive wall-layer treatment by default.
- When full wall layers do not fit in a narrow gap, the mesher should relax/compress them locally and warn rather than fail by default.
- The layer-to-core transition should prioritize a smooth transition over minimizing total cell count.

### Mesh Topology Preference
- There is a strong preference for a rectangular/cartesian mesh style with two broad cell situations: cells fully in the fluid and cells that intersect the solid boundary.
- This is a strong preference, not a hard locked requirement for Phase 2 planning.

### Claude's Discretion
- Exact profile names and the minimum useful override set.
- Exact wake-length, far-field-size, and layer-growth heuristics within the decisions above.
- Exact warning thresholds and the shape of the typed mesh diagnostics object, as long as it stays host-friendly and machine-readable.

</decisions>

<specifics>
## Specific Ideas

- The meshing surface should feel library-native: simple default path first, with explicit overrides only where they change intent.
- The host should be able to tell exactly what meshing recipe produced a given mesh.
- The user explicitly wants the planner to consider a rectangular/cut-cell style mesh where practical.

</specifics>

<code_context>
## Existing Code Insights

### Reusable Assets
- `SectionGeometry` and `SectionElement`: Phase 1 already exposes canonical physical-space loops for each body; Phase 2 should consume these directly as meshing input.
- `GeometryReferenceMetadata`: Reference chord, area, and axis conventions are already explicit and should anchor meshing scales and report metadata.
- `GeometryDiagnostics`: The existing typed diagnostics model provides a precedent for machine-readable warnings/errors with codes, measured values, and tolerances.
- Fixture corpus and regression tests: The existing synthetic, UIUC, and NASA fixtures can seed meshing fixtures and acceptance tests.

### Established Patterns
- The codebase favors immutable typed records and explicit request/result contracts over loose dictionaries or hidden state.
- Diagnostics are surfaced explicitly instead of silently repairing or hiding weak inputs.
- Regression coverage is manifest-driven and semantic rather than snapshot-heavy.

### Integration Points
- The mesher should sit on top of `CustomFoilSolver.Geometry` and consume `SectionGeometry.Elements[*].CanonicalLoop` as the geometry source of truth.
- Mesh diagnostics should align with the existing host-facing pattern of accepted result plus structured warnings/errors.
- Phase 2 outputs must be usable by the later solver phases without reinterpreting geometry scale or axis conventions.

</code_context>

<deferred>
## Deferred Ideas

None - discussion stayed within phase scope.

</deferred>

---

*Phase: 02-airfoil-aware-meshing*
*Context gathered: 2026-03-10*
