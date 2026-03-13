# Phase 12: Field Export Foundations - Context

**Gathered:** 2026-03-14
**Status:** Ready for planning

<domain>
## Phase Boundary

Phase 12 should establish the first trustworthy field-export contract for solved cases. The job here is to make solver-owned flow fields and basic surface distributions exportable in stable, tool-friendly formats without bloating the default runtime solve result. This phase is about export foundations and contract boundaries, not about building rich rendered visuals, benchmark-gallery presentation, or a new plotting subsystem.

</domain>

<decisions>
## Implementation Decisions

### Export Surface
- Field export should be opt-in through a separate host-facing export API rather than folded into the normal single-run result contract.
- The default `RunSingleAsync` and `RunPolarAsync` surfaces should remain lean; Phase 12 should add visualization/export capability without forcing extra payload into every solve.
- Phase 12 may reuse existing benchmark execution paths, but it should not be benchmark-only; the export foundation should work for ordinary solved cases too.

### Export Payload
- The first guaranteed field payload should include cell-centered `u`, `v`, speed magnitude, pressure, `k`, and `omega`.
- Phase 12 should also carry surface-oriented outputs in the first contract rather than deferring them completely: at minimum the already-shipped `Cp` distribution plus a wall-shear-style surface quantity if the current numerics surface can support it credibly.
- The export payload should include enough mesh coordinates and connectivity/topology metadata for downstream post-processing tools to reconstruct the section field consistently.
- Heavy debug channels such as full residual history and large provenance dumps should stay outside the first field-export payload unless needed as lightweight metadata.

### Formats
- Phase 12 should ship both `VTK` and `CSV` export paths rather than choosing only one.
- `VTK` should be treated as the primary visualization-oriented contract for external post-processing tools.
- `CSV` should exist as a stable inspection and automation-friendly companion export, not as the sole visualization path.

### Claude's Discretion
- The exact split between numerics-owned export DTOs and host-level orchestration, as long as the public API stays opt-in and the core solve contract stays lean.
- The exact `VTK` flavor and file layout, as long as it is stable, tool-friendly, and realistic for 2D cell-centered fields.
- The exact `CSV` file decomposition, as long as field data and surface-distribution data are emitted in a deterministic, documented structure.
- Whether wall-shear-style export in Phase 12 is true physically integrated wall shear, a credible derived surrogate, or a documented limited first version, as long as the contract is honest about what it represents.

</decisions>

<specifics>
## Specific Ideas

- The user explicitly wants image-style post-processing eventually, but Phase 12 should stop at exportable raw data and stable file contracts.
- Since existing benchmark/report infrastructure is already disk-artifact-oriented, Phase 12 should likely follow the same operational pattern instead of inventing an in-memory rendering pipeline first.
- The exported data should be useful for both ad hoc user inspection in ParaView-like tools and regression-oriented artifact generation in later phases.
- Surface export should preserve body grouping for multi-element cases so later visualization work does not lose element identity.

</specifics>

<code_context>
## Existing Code Insights

### Reusable Assets
- `SingleRunResult` already carries per-body `CpByBody`, force coefficients, and reference-area metadata for converged runs.
- `SingleRunOutcome` already owns richer evidence and provenance, which gives Phase 12 a place to source lightweight metadata without redesigning the standard host result.
- `CustomFoilSolverFacade` already centralizes prepare-and-solve orchestration, making it the obvious place to hang an opt-in export flow without reopening the numerics contract boundary.
- `BenchmarkArtifactWriter`, `BenchmarkConvergenceArtifactWriter`, and `BlockingBenchmarkArtifactWriter` already provide the established pattern for deterministic artifact directories and synchronized multi-format outputs.

### Established Patterns
- Host-facing async APIs are intentionally typed and lean, with advanced detail surfaced separately rather than merged into every normal result.
- The codebase already prefers source-owned, deterministic artifact contracts over ad hoc diagnostic dumping.
- Multi-element identity is preserved throughout geometry import, meshing, pressure-series output, and benchmark review; field export should keep that same discipline.

### Integration Points
- Phase 12 should build on the existing numerics solve outputs rather than changing solver execution semantics.
- The export path should remain compatible with the shipped benchmark entrypoints so later phases can generate benchmark-focused field artifacts without duplicating solve plumbing.
- The current contracts suggest a clean layering: numerics produces exportable field/surface data, and the host layer decides when and where those artifacts are written.

</code_context>

<deferred>
## Deferred Ideas

- Rendered contour images, streamline plots, and pressure/speed heatmaps as first-class library outputs.
- Rich benchmark-gallery presentation or artifact dashboards.
- Full per-iteration debug-field dumps.
- Forcing visualization/export material into the default single-run result surface.
- Any broader benchmark-expansion, GPU work, or new solver physics.

</deferred>

---

*Phase: 12-field-export-foundations*
*Context gathered: 2026-03-14*
