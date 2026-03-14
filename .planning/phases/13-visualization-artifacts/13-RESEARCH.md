# Phase 13: Visualization Artifacts - Research

**Researched:** 2026-03-14
**Domain:** Visualization-ready review artifacts and host-render payloads built on the Phase 12 export foundation
**Confidence:** HIGH

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| `VIS-03` | User can export surface-distribution artifacts such as `Cp` and wall-shear style data in a form suitable for plotting and review | Phase 12 already exports grouped surface series with `Cp` and approximate wall shear. Phase 13 should transform those into review-oriented artifact bundles and host-render-ready surfaces without inventing a second surface data path. |
| `VIS-04` | User can generate shipped validation-oriented field artifacts for promoted benchmark cases without changing the existing async host solve contract | The benchmark layer already owns deterministic JSON/Markdown/CSV/SVG packaging patterns. Phase 13 should reuse the same conventions while sourcing visualization content from the new shared export and sampled-grid path. |
</phase_requirements>

## Summary

Phase 13 is not about adding another raw export format. Phase 12 already solved the foundational problem by creating one canonical `FieldExportSnapshot`, deterministic `VTK` and `CSV` writers, and an opt-in async host export API. The planning implication is that Phase 13 should stay one layer above that. It should derive reviewable visualization artifacts and host-render-friendly sampled-grid payloads from the canonical export snapshot, not go back to mutable `TurbulentSolveState` or invent a parallel “visualization-only” projection path.

The strongest architectural seam is sampled-grid generation. The user explicitly wants a host path that can receive raw numeric arrays for image rendering, and the Phase 13 context locked regular sampled grids rather than native-mesh-only payloads. That means the first slice of the phase should not be image files; it should be a deterministic resampler that maps the exported cell-centered fields onto regular 2D grids with documented extent, resolution, out-of-body masking, and stable interpolation behavior. Once that exists, both disk artifacts and host-facing render payloads can reuse it.

The second planning implication is reuse of existing artifact-writer style. The codebase already has a clear artifact philosophy in the benchmark layer: one typed result payload feeds JSON, Markdown, CSV, and SVG outputs, with deterministic file naming and reviewer-first summaries. Phase 13 should reuse that pattern for visualization artifacts. For ordinary solved cases, that likely means a visualization bundle containing surface-review tables and a small SVG suite built from sampled fields and grouped surface series. For promoted benchmarks, the same visualization core should plug into benchmark-oriented packaging rather than becoming a benchmark-only separate system.

The third planning implication is scope discipline around “images.” The user’s answer points toward raw float-array payloads for host rendering, but the context also kept derived review artifacts as the primary deliverable. That argues for Phase 13 shipping lightweight rendered review assets that are still deterministic and file-based, such as SVG contour-like slices or surface plots, while deferring full raster image-generation pipelines and GUI-style rendering concerns. The host app can render richer pressure/speed images itself from the sampled-grid payload.

**Primary recommendation:** plan Phase 13 as three sequential slices: `(13-01) sampled-grid visualization payloads and resampling contracts`, `(13-02) general solved-case visualization artifact bundle built from sampled fields plus grouped surfaces`, and `(13-03) promoted benchmark visualization packaging on the same shared pipeline, with no async host-solve contract inflation`.

## Standard Stack

### Core
| Library / Component | Version | Purpose | Why Standard |
|---------------------|---------|---------|--------------|
| `FieldExportSnapshot` + Phase 13 sampled-grid layer | current repo | Canonical source data plus resampled render payloads for host-side image rendering | Prevents visualization logic from drifting away from the Phase 12 export contract. |
| `CustomFoilSolver` visualization writers | current repo | Deterministic JSON/Markdown/CSV/SVG artifact bundles for solved cases and benchmark review | Matches the existing artifact philosophy already used by benchmarks and convergence review. |
| Existing benchmark artifact-writer pattern | current repo | Packaging conventions and synchronized multi-format projection | Already proven in benchmark and convergence reporting. |
| Plain SVG generation | .NET 10 BCL | Lightweight deterministic visualization artifacts without adding a graphics stack | Good fit for review artifacts and low-overhead repository-friendly outputs. |

### Supporting
| Library / Asset | Version | Purpose | When to Use |
|-----------------|---------|---------|-------------|
| `FieldExportWriter` and `FieldExportResult` | current repo | Existing output-root and opt-in behavior for field exports | Reuse these patterns when adding Phase 13 visualization entrypoints. |
| `BenchmarkArtifactWriter`, `BenchmarkConvergenceArtifactWriter`, `BlockingBenchmarkArtifactWriter` | current repo | Existing synchronized artifact bundles and naming/layout patterns | Reuse for benchmark-specific packaging and summary style. |
| `docs/field-export-conventions.md` | current repo | Baseline field/surface contract documentation | Extend it with sampled-grid and visualization-bundle semantics rather than replacing it. |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| Regular sampled grids for host rendering | Native mesh cells only | More faithful to solver topology, but much harder for the host to convert into image rendering. |
| Shared visualization core for general and benchmark cases | A benchmark-only visualization subsystem | Faster for `VIS-04`, but violates the locked decision to treat general and benchmark cases through the same pipeline. |
| Deterministic SVG and data artifacts | Full raster rendering pipeline now | Much heavier scope and less aligned with the existing file-oriented review surfaces. |
| Visualization built from Phase 12 exports | Re-project directly from `TurbulentSolveState` | Reopens the drift problem Phase 12 just solved. |

## Architecture Patterns

### Pattern 1: Resample once, then reuse
**What:** Build a typed sampled-grid payload from the canonical field export snapshot, then drive both host-render payloads and disk review artifacts from that same resampled data.

**When to use:** For pressure, speed, or similar contour-oriented visualization outputs.

**Why:** The user wants raw numeric arrays for image rendering, and reusing one sampled representation keeps host rendering and artifact output aligned.

### Pattern 2: Keep surface-review artifacts separate from field-grid artifacts
**What:** Field contours and sampled-grid payloads should live alongside, not replace, grouped surface-review artifacts for `Cp` and wall-shear-style data.

**When to use:** In the general visualization bundle and benchmark visualization package.

**Why:** `VIS-03` explicitly requires surface distributions suitable for plotting and review.

### Pattern 3: Package benchmark visualization on the shared core
**What:** Promoted benchmark visualization should reuse the same sampled-grid and surface-artifact generation core, with only benchmark-specific naming and summary packaging layered on top.

**When to use:** For `VIS-04`.

**Why:** This preserves one visualization pipeline for general and benchmark cases.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Host rendering payload | Ad hoc arrays disconnected from field export contracts | Typed sampled-grid payloads derived from `FieldExportSnapshot` | Keeps render data and artifact data synchronized. |
| Benchmark visuals | Separate benchmark-only contour generation logic | Shared visualization core plus benchmark packaging | Avoids duplicate semantics and drift. |
| Artifact presentation | New arbitrary output style unrelated to existing writers | The same JSON/Markdown/CSV/SVG bundle style already used in benchmark reporting | Keeps review surfaces coherent across the codebase. |

## Common Pitfalls

### Pitfall 1: Recomputing field values after resampling
Resampling should map existing exported values to regular grids, not introduce a second physics calculation path.

### Pitfall 2: Treating contour artifacts as the only visualization output
Phase 13 still needs surface-review outputs like `Cp` and wall-shear-style artifacts.

### Pitfall 3: Making benchmark visualization a special case too early
Benchmark packaging can differ, but the underlying visualization generation should stay shared.

### Pitfall 4: Auto-writing artifacts for every export
The context explicitly locked opt-in output-root behavior; Phase 13 should not quietly attach itself to every field export by default.

## Code Examples

### Sampled-grid payload
```csharp
public sealed record SampledFieldGrid(
    int Width,
    int Height,
    double OriginX,
    double OriginY,
    double SpacingX,
    double SpacingY,
    IReadOnlyList<float> Pressure,
    IReadOnlyList<float> SpeedMagnitude,
    IReadOnlyList<byte> CoverageMask);
```

### Shared visualization bundle
```csharp
public sealed record VisualizationArtifacts(
    string OutputDirectory,
    string SummaryJsonPath,
    string SurfaceCsvPath,
    IReadOnlyList<string> SvgPaths);
```

## Open Questions

1. **What exact sampled-grid resolution controls belong in Phase 13 versus Phase 14?**
   - What we know: the host needs regular sampled grids for rendering.
   - Recommendation: keep Phase 13 to a small preset family plus explicit overrides, and leave broader host integration tuning to Phase 14.

2. **How many visualization artifact types should Phase 13 ship immediately?**
   - What we know: derived review artifacts stay primary and surface review still matters.
   - Recommendation: plan one compact field plot suite plus one compact surface-review suite, rather than a large gallery.

## Sources

### Project sources
- `D:/Agents/CustomFoilSolver/.planning/ROADMAP.md`
- `D:/Agents/CustomFoilSolver/.planning/REQUIREMENTS.md`
- `D:/Agents/CustomFoilSolver/.planning/STATE.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/13-visualization-artifacts/13-CONTEXT.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/12-field-export-foundations/12-VERIFICATION.md`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Export/FieldExportSnapshot.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Export/FieldExportProjector.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Visualization/FieldExportWriter.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Visualization/VtkFieldExportWriter.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Visualization/CsvFieldExportWriter.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkArtifactWriter.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceArtifactWriter.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BlockingBenchmarkArtifactWriter.cs`

## Metadata

**Confidence breakdown:**
- Sampled-grid render payload direction: HIGH
- Shared artifact writer strategy: HIGH
- Exact first visualization bundle composition: MEDIUM

**Research date:** 2026-03-14
**Valid until:** 2026-06-14
