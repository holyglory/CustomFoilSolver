# Phase 13: Visualization Artifacts - Context

**Gathered:** 2026-03-14
**Status:** Ready for planning

<domain>
## Phase Boundary

Phase 13 should build visualization-ready artifacts on top of the exported field and surface contracts from Phase 12. The job here is to turn raw exported fields and grouped surface data into reviewable visualization outputs for ordinary solved cases and promoted benchmark cases, while keeping artifact generation opt-in and preserving the lean default solve contract. This phase is about review artifacts and render-friendly data surfaces, not about forcing visualization into every solve or building a full plotting GUI.

</domain>

<decisions>
## Implementation Decisions

### Artifact Shape
- Phase 13 should still ship derived review artifacts as the primary deliverable rather than pivoting entirely to rendered raster image files.
- Phase 13 should also expose a render-friendly API for the host application that can deliver raw numeric image-ready payloads, likely float-array style sampled field data.
- The raw rendering payload should use regular sampled grids rather than only native mesh cells, so the host app can render pressure/speed images more directly.
- Native-mesh-only rendering data is not sufficient for the primary Phase 13 host-rendering surface.

### Benchmark Scope
- Phase 13 should treat general solved cases and promoted benchmark cases through the same visualization pipeline rather than inventing a benchmark-only artifact path.
- Even with that shared pipeline, the promoted benchmark pair remains the key validation consumer for this phase and must receive the shipped visualization bundle cleanly.
- Visualization work in Phase 13 must not broaden the benchmark corpus or reopen benchmark credibility policy.

### Output Behavior
- Visualization artifacts should be written only when the caller explicitly requests them and provides an output root.
- Phase 13 should not auto-write visual artifacts for every field export or every solve by default.
- The render-friendly host payload may coexist with disk artifacts, but disk output should stay opt-in and explicit.

### Claude's Discretion
- The exact split between field-contour artifacts and surface-review artifacts, as long as both ordinary cases and promoted benchmarks can use the same underlying pipeline.
- The exact artifact file set and naming, as long as the outputs remain deterministic and review-oriented.
- The exact typed shape for sampled-grid render payloads, as long as it is straightforward for a host application to consume for image rendering.
- The exact interpolation/resampling strategy from native solver mesh to regular visualization grids, as long as it is documented and stable.

</decisions>

<specifics>
## Specific Ideas

- The user wants a path for the host app to render images itself, so Phase 13 should not stop at disk-only report files.
- The host-facing render payload should be practical for pressure, speed, and similar contour-style images rather than exposing only raw native cells that the host must reconstruct manually.
- Because Phase 12 already established `VTK` and `CSV` export plus a separate export API, Phase 13 should reuse those foundations rather than add a second unrelated visualization pipeline.
- Surface-review outputs still matter; `Cp` and wall-shear-style data should remain part of the visual artifact story rather than being overshadowed by field contours alone.

</specifics>

<code_context>
## Existing Code Insights

### Reusable Assets
- `FieldExportProjector` and `FieldExportSnapshot` already provide canonical cell, surface, and mesh export data for solved cases.
- `FieldExportWriter`, `VtkFieldExportWriter`, and `CsvFieldExportWriter` already establish deterministic field-artifact writing and output-root handling.
- `BenchmarkArtifactWriter`, `BenchmarkConvergenceArtifactWriter`, and `BlockingBenchmarkArtifactWriter` already provide established patterns for synchronized JSON/Markdown/CSV artifact bundles and benchmark-oriented output layout.
- `FieldExportResult` and `ExportSingleCaseAsync(...)` already enforce the opt-in output-root pattern that Phase 13 should preserve.

### Established Patterns
- The codebase prefers typed result payloads plus deterministic artifact writers, not ad hoc file dumping.
- Benchmark and general host surfaces already share real solver paths; Phase 13 should extend that pattern instead of creating benchmark-only visualization logic.
- The library keeps the default solve result lean and introduces heavier outputs only through explicit opt-in APIs.

### Integration Points
- Phase 13 should layer on top of the exported field/surface contracts from Phase 12 instead of deriving visualization data directly from mutable solver state again.
- The render-friendly sampled-grid payload should be generated from the canonical field export path so host rendering and disk artifacts stay consistent.
- Promoted benchmark visualization artifacts should reuse the same visualization core, with only packaging and naming differing where benchmark review requires it.

</code_context>

<deferred>
## Deferred Ideas

- Full GUI or in-library interactive plotting tooling.
- Forcing visualization payloads into every standard solve result.
- Expanding the public benchmark corpus beyond the current promoted pair.
- GPU visualization acceleration or broader post-processing performance work.
- Native-mesh and sampled-grid dual render payloads in the same first Phase 13 contract unless planning proves both are truly necessary.

</deferred>

---

*Phase: 13-visualization-artifacts*
*Context gathered: 2026-03-14*
