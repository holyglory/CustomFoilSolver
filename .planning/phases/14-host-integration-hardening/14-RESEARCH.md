# Phase 14 Research: Host Integration Hardening

## Scope

Phase 14 is the final `v1.2` phase and only needs to close `VIS-05`: callers must be able to request visualization artifacts without forcing them into every standard solve result by default. The focus is therefore host-surface hardening, not a fresh contour-rendering or solver-fidelity phase.

## Current Code State

### Existing ordinary-case surfaces

- `RunSingleAsync(...)` is the lean default solve entrypoint and returns typed aerodynamic outputs only.
- `ExportSingleCaseAsync(...)` is a separate field-export path built around `SingleCaseFieldExportRequest` and `FieldExportResult`.
- Phase 13 added `FieldGridSampler`, `FieldVisualizationData`, and `VisualizationArtifactWriter`, but ordinary callers still have no one-call solve-plus-visualization path.

### Existing benchmark surfaces

- `ExportBenchmarkVisualizationAsync(...)` already packages promoted benchmark visualization bundles through the same shared visualization core.
- Benchmark visualization therefore has a clearer top-level workflow than ordinary single-case visualization today.

### Current gaps relative to Phase 14

- Ordinary visualization is still file-export-centric rather than host-orchestration-centric.
- Visualization quality is hard-coded around current sampler defaults and writer behavior; there is no preset family or advanced override surface.
- The current artifact pipeline does not surface realized quality choices clearly enough to prevent callers from mistaking coarse heatmaps for final contour-grade output.
- Non-converged visualization behavior is not yet defined through a dedicated visualization result surface for ordinary cases.

## Planning Implications

### Keep the default solve path lean

The codebase already has the right separation instinct: heavy outputs live behind explicit APIs. Phase 14 should continue that. `RunSingleAsync(...)` should stay untouched as the minimal solve surface.

### Add one host-friendly orchestration path

The highest-value improvement is a dedicated ordinary-case visualization request/result surface that can:

1. prepare geometry and mesh,
2. run the turbulence solve,
3. project sampled visualization data,
4. emit visualization artifacts when appropriate,
5. return a typed result envelope.

This should sit alongside `RunSingleAsync(...)`, not inside it.

### Surface quality honestly

Phase 13 proved the pipeline, but the user explicitly rejected the coarse sampled-rectangle SVG output as an acceptable end-state visualization. Phase 14 should not attempt to solve the whole fidelity problem, but it should make quality an explicit host contract:

- small preset family,
- optional advanced overrides,
- reported realized grid/artifact settings,
- clear distinction between requested quality and current shipped artifact style.

### Preserve typed failure semantics

The project consistently uses typed rejected/not-converged branches instead of exceptions for domain outcomes. Phase 14 should follow that pattern for visualization requests:

- `GeometryRejected`
- `MeshRejected`
- `CaseRejected`
- `NotConverged`
- `Completed`

Failure artifacts are acceptable when honest, but the implementation must not emit fake successful-looking plots for non-converged solves.

## Recommended Wave Split

### Wave 1: visualization host contracts

Define the request/result surface, preset family, advanced overrides, and realized-quality metadata.

### Wave 2: ordinary-case orchestration

Implement the facade path that keeps `RunSingleAsync(...)` lean while enabling explicit solve-plus-visualization requests.

### Wave 3: regression hardening and benchmark alignment

Ensure benchmark packaging and ordinary-case visualization continue to share one core, freeze docs and tests, and prove the default solve path remains unaffected.

## Research Verdict

Phase 14 should be planned as a host-surface hardening phase with three sequential waves:

1. contracts,
2. orchestration,
3. hardening/docs/regression.

That is enough to close `VIS-05` honestly while deferring true contour-fidelity upgrades to a later milestone.
