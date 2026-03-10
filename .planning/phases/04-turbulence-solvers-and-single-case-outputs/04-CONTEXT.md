# Phase 4: Turbulence Solvers and Single-Case Outputs - Context

**Gathered:** 2026-03-11
**Status:** Ready for planning

<domain>
## Phase Boundary

Deliver production single-case analysis on top of the verified Phase 3 baseline flow core. This phase adds standard `k-omega`, `SST k-omega`, and the first host-facing aerodynamic result object for a completed single run. Convergence classification, result trust scoring, async orchestration, and sweep workflows remain in later phases.

</domain>

<decisions>
## Implementation Decisions

### Turbulence Model Selection
- Phase 4 library callers should choose the turbulence model explicitly for each run.
- The Phase 4 public model catalog is exactly `StandardKOmega` and `SstKOmega`.
- The library should not hide a default turbulence model in Phase 4.
- If a CLI is added later, defaulting that CLI to `SST k-omega` is acceptable, but that is outside the Phase 4 library scope.
- Standard `k-omega` and `SST k-omega` should return the same top-level single-run result shape.
- The selected turbulence model should be echoed back in result metadata so downstream code does not infer which model ran.

### Warning Policy for Completed Runs
- If a turbulence run completes but carries wall-resolution or similar solver-setup warnings, Phase 4 should still return aerodynamic outputs.
- Warning-bearing completed runs should return `Lift`, `Drag`, `Cx`, `Cy`, `reference area`, and `Cp` together with explicit warnings rather than withholding outputs.
- Phase 4 should not auto-relax into a different wall-treatment policy silently.
- Final trust or terminal-status classification still belongs to Phase 5.

### Single-Run Result Shape
- The Phase 4 single-run result should include total section `Lift`, `Drag`, `Cx`, `Cy`, and `reference area`.
- `Cp` data should be grouped by body for multi-element sections.
- Each body's `Cp` series should preserve canonical loop order rather than being re-sorted by `x` or split into upper/lower lists.
- The top-level result shape should stay shared across both turbulence models.

### Out of Scope for This Phase
- Returning full converged field arrays such as velocity or pressure fields in the Phase 4 single-run result is deferred.
- Per-run convergence classification and richer trust labeling are deferred to Phase 5.
- Async wrappers, cancellation, and sweep orchestration remain deferred to Phases 6 and 7.

</decisions>

<specifics>
## Specific Ideas

- The user wants model choice to be an explicit API enum parameter in the .NET library surface.
- The user prefers warning-bearing completed runs to stay usable instead of blocking outputs.
- The user wants multi-element output to preserve body identity rather than flattening everything into one undifferentiated surface list.

</specifics>

<code_context>
## Existing Code Insights

### Reusable Assets
- `SimulationCase` already freezes medium, speed, angle of attack, and Mach-envelope warnings in an immutable input contract.
- `SteadyFlowSolver` and `SteadySolveState` already provide a deterministic baseline solve path, raw iteration history, warnings, and in-memory restart state.
- `ControlVolumeMesh` preserves boundary-zone identity and body identity, which Phase 4 can reuse for wall treatment and body-grouped `Cp`.
- Phase 1 and earlier discussion already locked aerodynamic conventions: `Lift`, `Drag`, `Cx`, and `Cy` are in freestream axes, and reference area is section reference chord times unit span.

### Established Patterns
- The codebase favors immutable host-facing request/result contracts and explicit enums over hidden policy defaults.
- Structured diagnostics and warnings are already used for geometry, meshing, and flow setup; Phase 4 should continue that machine-readable pattern.
- Manifest-driven semantic regression is already the norm for geometry, meshing, and baseline flow behaviors.

### Integration Points
- Phase 4 should build on the current Phase 3 raw solve surface rather than replacing it, because Phase 5 still needs raw history and restart data.
- Force and coefficient extraction should consume the existing section reference metadata and fixed freestream-axis conventions instead of introducing new interpretation rules.
- Body-grouped `Cp` should align with preserved body identity from geometry and meshing so later sweep and API phases can stay consistent.

</code_context>

<deferred>
## Deferred Ideas

- If a future CLI exists, make `SST k-omega` its default turbulence model.
- Add full converged field arrays such as velocity and pressure to host-facing result objects in a later phase.
- Add per-body force totals if later API or post-processing work proves they are needed.

</deferred>

---

*Phase: 04-turbulence-solvers-and-single-case-outputs*
*Context gathered: 2026-03-11*
