# Phase 3: Core Flow Setup and Low-Mach Numerics - Context

**Gathered:** 2026-03-10
**Status:** Ready for planning

<domain>
## Phase Boundary

Stand up the typed case model, operating-condition inputs, and steady low-Mach-capable solver foundation on top of the existing in-memory mesh. This phase covers medium definition, freestream inputs, baseline solve state, and low-Mach envelope behavior. Turbulence-model selection, production aerodynamic outputs, and async host orchestration remain in later phases.

</domain>

<decisions>
## Implementation Decisions

### Medium Definition
- Phase 3 should support both built-in working-medium presets and a custom explicit-properties path.
- The minimum explicit custom-medium property set is density plus viscosity.
- Preset media should use fixed documented default properties in Phase 3; temperature-driven preset tuning is deferred.
- Incomplete or unsupported custom-medium definitions should be rejected early with structured diagnostics before solve state is created.

### Freestream Conventions
- Freestream speed should enter the Phase 3 case definition as a scalar in meters per second.
- Angle of attack should be stored as an explicit scalar, and Phase 3 should derive the freestream direction internally from that value.
- The mesh should remain fixed while the freestream orientation changes, so the same generated mesh can be reused across incidence changes.
- Positive angle of attack should remain equivalent to the existing positive nose-up aerodynamic convention.
- Invalid freestream inputs should be rejected early instead of clamped or accepted raw.

### Baseline Solve Surface
- A successful Phase 3 baseline solve should return typed in-memory solver state, field data, and raw iteration history.
- Phase 3 should not expose provisional aerodynamic coefficients; production result extraction remains a later phase.
- Restartable case state should be exposed as an in-memory typed handle rather than a serialized payload in this phase.

### Operating Envelope
- The initial low-Mach envelope should be defined primarily by a documented Mach limit plus basic positive-property sanity checks.
- Cases outside the documented low-Mach envelope may still run with warnings rather than being hard-rejected by default.
- Envelope warnings should be explicit and machine-readable so later trust/convergence phases can build on them.

### Claude's Discretion
- The exact built-in medium preset catalog and naming.
- The exact field set and iteration-history shape returned by the Phase 3 baseline solve state.
- The exact warning-code taxonomy and threshold wording for out-of-envelope cases, as long as behavior matches the decisions above.
- The exact typed shape of the in-memory restart handle.

</decisions>

<specifics>
## Specific Ideas

- The user explicitly wants speed and angle of attack to stay first-class host-facing inputs.
- Reusing the same mesh across angle-of-attack changes is preferred; incidence should be represented by freestream orientation, not mesh rotation.
- Positive AoA should still match the established lift/sign convention from earlier phases.

</specifics>

<code_context>
## Existing Code Insights

### Reusable Assets
- `SectionGeometry` and `GeometryReferenceMetadata`: Phase 1 already defines stable geometry scale and axis conventions for the case model.
- `SolverMesh` and `MeshRecipeMetadata`: Phase 2 already produces the in-memory mesh and meshing provenance that Phase 3 should consume directly.
- `MeshGenerationDiagnostics` and the existing `GEOM_*`/`MESH_*` code systems: the project already has a precedent for structured host-visible validation and warning surfaces.
- `MeshOperatingPointHint`: Phase 2 already introduced a typed operating-condition hint pattern that can inform how Phase 3 shapes freestream inputs.

### Established Patterns
- The codebase favors immutable typed records and explicit request/result contracts.
- Invalid host inputs are rejected early with structured diagnostics rather than silently clamped.
- Library-native in-memory state is preferred over external files, processes, or tool-managed case directories.

### Integration Points
- Phase 3 should sit directly on top of `CustomFoilSolver.Meshing` and consume `SolverMesh` as the flow-domain source of truth.
- The new case-definition and solver-state contracts should preserve the geometry and freestream conventions already frozen in earlier phases so later force/coefficient work does not reinterpret them.
- The in-memory baseline solve state should be compatible with later turbulence-model work and the eventual Phase 6 async host surface.

</code_context>

<deferred>
## Deferred Ideas

- Temperature-derived preset property evaluation.
- Serializable restart snapshots or disk-backed restart persistence.
- Reynolds-based or preset-specific operating-envelope policies.

</deferred>

---

*Phase: 03-core-flow-setup-and-low-mach-numerics*
*Context gathered: 2026-03-10*
