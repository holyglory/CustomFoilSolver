# Research Summary: v1.2 Visualization

**Prepared:** 2026-03-14  
**Scope:** Visualization and field-export milestone planning for CustomFoilSolver

## Milestone Direction

The next milestone should stay narrow and additive. The solver now has benchmark trust and blocking-gate stability; the most leveraged next step is to expose richer field-level outputs for engineering review and post-processing without destabilizing the host-facing async contract that is already shipped.

## Recommendations

1. Start with cell-centered field export for solved cases rather than attempting built-in contour rendering first.
2. Keep field artifacts opt-in so standard runtime results stay lightweight.
3. Reuse the existing benchmark and validation artifact patterns when adding visualization outputs for promoted benchmark lanes.
4. Prefer stable external-tool-friendly formats and typed export requests over embedding a plotting subsystem into the library.

## Planned v1.2 Shape

- **Phase 12:** cell-centered field extraction and export contract
- **Phase 13:** benchmark and surface-review visualization artifacts
- **Phase 14:** host-facing orchestration and opt-in integration hardening

## Deferred

- Broad benchmark expansion
- GPU execution
- New turbulence or unsteady physics
- Full in-process visualization UI
