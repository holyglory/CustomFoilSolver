# Phase 1: Geometry Foundations - Context

**Gathered:** 2026-03-10
**Status:** Ready for planning

<domain>
## Phase Boundary

Phase 1 delivers canonical geometry ingestion and reference conventions for single-airfoil and multi-element SELIG-defined 2D sections. This phase decides how geometry is accepted, normalized, validated, and reported back to the caller. Meshing, flow boundary conditions, and solver behavior are not part of this phase.

</domain>

<decisions>
## Implementation Decisions

### Reference rules
- `refArea` follows the 2D aerodynamic convention of `reference chord x unit span`.
- The reference chord must be based on the real physical size used for simulation, not only the normalized SELIG coordinates.
- For multi-element sections, the caller supplies the reference chord explicitly.
- `Lift`, `Drag`, `Cx`, and `Cy` are all reported in the freestream axis convention.
- Default canonical geometry frame is leading edge at `X=0`, chord aligned to `+X`, and upper surface positive `Y`.
- The library may allow a caller-specified frame for non-obvious geometries, but the default normalization frame is fixed.

### Geometry input contract
- The public contract is a typed geometry request object, not a raw file-path-only API.
- Phase 1 must support normalized SELIG geometry with an explicit physical chord input so real dimensions are unambiguous.
- Multi-element sections may be supplied either as separate element inputs or as one combined payload.
- The importer should be tolerant of normal SELIG file noise such as headers, comments, and blank lines.
- The importer should not use best-effort guessing when the geometry becomes ambiguous.

### Validation and diagnostics
- The library may perform only safe, non-topology-changing cleanup automatically.
- Duplicate points, ordering cleanup, and similar harmless normalization steps are acceptable automatic fixes.
- Ambiguous topology, self-intersections, overlapping bodies, and similar geometry meaning changes must be rejected with diagnostics.
- Trailing-edge cleanup should be exposed through API diagnostics rather than loose warnings; callers must be able to inspect what was accepted and what normalization occurred.
- Accepted geometry returns together with a structured machine-readable diagnostics report.

### Claude's Discretion
- Exact typed request shape, as long as it preserves explicit scale and element identity.
- Exact diagnostic schema and codes, as long as they remain machine-readable and distinguish fixes from hard validation failures.
- Exact mechanism for representing caller-specified alternate frames for non-obvious geometries.
- Exact combined-payload separator rules for multi-element import, as long as ambiguous input is rejected rather than guessed through.

</decisions>

<specifics>
## Specific Ideas

- Real physical dimensions matter because the library will be used for real profiles where Reynolds number and viscosity sensitivity depend on scale.
- The product is a library first, so diagnostics must be part of the API contract instead of being treated as informal warnings.

</specifics>

<code_context>
## Existing Code Insights

### Reusable Assets
- None yet - the workspace is greenfield and Phase 1 will define the initial geometry models and import contracts.

### Established Patterns
- None yet - no existing source code or codebase maps were present during the scout step.

### Integration Points
- Phase 1 outputs should become the canonical geometry artifact consumed by Phase 2 meshing and the reference conventions reused by later coefficient/result phases.
- The typed geometry request should align with the future `.NET` library API direction already established in project initialization.

</code_context>

<deferred>
## Deferred Ideas

- Flow boundary conditions and solver input handling belong to Phase 3, not Phase 1.
- Detailed multi-element naming and ordering policy was not locked here; it can be finalized during planning as long as element identity is preserved.

</deferred>

---

*Phase: 01-geometry-foundations*
*Context gathered: 2026-03-10*
