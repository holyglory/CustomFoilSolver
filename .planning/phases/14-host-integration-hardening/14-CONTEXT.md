# Phase 14: Host Integration Hardening - Context

**Gathered:** 2026-03-14
**Status:** Ready for planning

<domain>
## Phase Boundary

Phase 14 should harden the host-facing visualization integration path around the exported field and artifact surfaces shipped in Phases 12 and 13. The core job is to satisfy `VIS-05`: callers must be able to request visualization artifacts explicitly without forcing them into every standard solve result by default. This phase is about host orchestration, option shape, result semantics, and honest output behavior. It is not the phase to broaden the milestone into a full solver-fidelity or contour-rendering overhaul.

</domain>

<decisions>
## Implementation Decisions

### Host Request Shape
- `RunSingleAsync(...)` should remain lean and unchanged as the default single-case solve surface.
- Phase 14 may add a higher-level ordinary-case solve-plus-visualization orchestration surface so callers do not have to manually chain low-level export and visualization steps.
- Even if that combined orchestration surface is added, visualization must remain explicitly requested rather than silently attached to all normal solve flows.
- The exact request/result type names and whether Phase 14 keeps a separate visualization request object or a composed orchestration request are at Claude's discretion during planning.

### Visualization Quality Controls
- The host-facing visualization surface should expose a small preset family plus advanced overrides rather than forcing one fixed quality level on every caller.
- The default preset should bias toward honest engineering review output rather than a misleading ultra-fast preview.
- If the existing shipped artifact style cannot honestly meet a requested quality tier, the implementation should degrade honestly or report limits explicitly rather than pretending a coarse preview is a true contour product.
- Phase 14 should not market low-resolution sampled heatmaps as if they were final high-fidelity CFD contour plots.

### Failure And Result Semantics
- If visualization is requested and the run does not converge, the host should receive a typed non-success result with warnings and any honest evidence or failure artifacts that can be produced.
- Non-converged visualization requests should not throw as part of the normal domain path.
- The phase should prefer typed branches and explicit status over exceptions or ambiguous partial success.
- Artifact emission on failure is allowed when it is honest and clearly labeled; fabricated "successful-looking" outputs are not acceptable.

### Claude's Discretion
- The exact preset names, quality dimensions, and override knobs, as long as the public surface stays compact and host-friendly.
- The exact ordinary-case result envelope for visualization requests, as long as the default solve result remains lean and visualization stays opt-in.
- The exact relationship between ordinary-case visualization and benchmark visualization entrypoints, as long as they continue sharing one underlying visualization core.
- The exact artifact layout and failure-artifact split, as long as the host can reason clearly about what was requested, what was produced, and what quality level was applied.

</decisions>

<specifics>
## Specific Ideas

- The current Phase 13 SVG outputs proved the pipeline works, but the user explicitly does not accept the coarse block-grid pressure image as the end-state visualization experience.
- Phase 14 should therefore harden the host integration in a way that is honest about output quality and lets the caller request denser or more review-ready artifacts explicitly.
- Ordinary single-case visualization should feel like one supported host workflow rather than a manual combination of low-level export and writer calls.
- Failure behavior matters: the user wants the CFD and visualization story to stay numerically honest, not to hide non-convergence behind pretty files.

</specifics>

<code_context>
## Existing Code Insights

### Reusable Assets
- `FieldExportProjector`, `FieldExportSnapshot`, and the Phase 13 sampled-grid contracts already provide one canonical visualization source path.
- `VisualizationArtifactWriter` and `BenchmarkVisualizationArtifactWriter` already provide deterministic file-oriented artifact bundles.
- `ExportSingleCaseAsync(...)` and `ExportBenchmarkVisualizationAsync(...)` already establish the project's explicit output-root and typed-result patterns.
- `RunSingleAsync(...)` remains the lightweight core solve surface that Phase 14 should preserve.

### Established Patterns
- The codebase prefers explicit async methods, typed success and rejection branches, and opt-in heavier surfaces instead of inflating core runtime results.
- Artifact output is already deterministic and caller-rooted rather than auto-written globally.
- Benchmark and ordinary visualization already share one real solver/export/sampling pipeline; Phase 14 should extend that pattern, not fork it.

### Integration Points
- Ordinary-case visualization still hangs off file-export-centric requests and writers; Phase 14 should make the host-facing orchestration cleaner without forcing visualization into the default solve path.
- The new quality presets and advanced overrides should sit above the existing sampled-grid and artifact writers rather than duplicating rendering logic.
- Result typing for visualization requests should stay aligned with the existing `GeometryRejected`, `MeshRejected`, `CaseRejected`, and typed non-converged patterns rather than inventing exception-driven control flow.

</code_context>

<deferred>
## Deferred Ideas

- A later phase or milestone should upgrade visualization fidelity enough to produce clearly engineering-grade contours instead of coarse sampled-rectangle previews.
- A later phase or milestone may need to address deeper field/solver credibility expectations for visual gradients if the current numerical field behavior is not yet sufficient for the desired presentation quality.
- Broader roadmap reframing toward "solver and field fidelity first, host API second" is noted, but it is outside the fixed boundary of Phase 14.
- Built-in GUI tooling or a full in-library plotting subsystem remains out of scope.

</deferred>

---

*Phase: 14-host-integration-hardening*
*Context gathered: 2026-03-14*
