# Phase 12: Field Export Foundations - Research

**Researched:** 2026-03-14
**Domain:** Source-owned field and surface export contracts for CustomFoilSolver solved cases
**Confidence:** HIGH

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| `VIS-01` | User can export cell-centered flow fields for a solved case, including at least velocity components, speed magnitude, pressure, `k`, and `omega` | The current numerics stack already holds compact mesh topology in `ControlVolumeMesh`, converged primitive-state data in `FlowFieldState`, and turbulence channels in `TurbulenceFieldState`, so Phase 12 should project those into a stable export DTO rather than inventing a second solver-state model. |
| `VIS-02` | User can write those fields to a stable post-processing format suitable for external visualization tools | The repo already favors deterministic file artifacts via typed writers; Phase 12 should reuse that pattern with `VTK` as the primary field format and `CSV` as a companion inspection/export format generated from one shared export payload. |
</phase_requirements>

## Summary

Phase 12 does not need new physics. The existing solver already owns almost everything needed for a trustworthy export foundation: `TurbulentSolveState` carries the converged field state and full control-volume topology, `FlowFieldState` exposes density, momentum, and energy arrays from which primitive variables can be recovered, `TurbulenceFieldState` exposes `k`, `omega`, and eddy viscosity, and `ControlVolumeMesh` already provides cell centers, areas, face geometry, wall-boundary grouping, and deterministic body ordering. The planning implication is that Phase 12 should formalize an export snapshot projected from the shipped numerics state rather than bolting file writers directly onto the mutable live solver objects.

The main architecture decision is layering. The codebase has a clear split today: numerics owns truthful solve-state data, and the host project owns artifact orchestration and async entrypoints. That same split should continue. Phase 12 should create numerics-owned field and surface export DTOs plus the low-level projection logic that turns a converged `TurbulentSolveState` into cell-centered values and grouped wall/surface samples. Then the top-level `CustomFoilSolver` project should add explicit opt-in export APIs and deterministic writers that serialize those DTOs to disk. That keeps the default `RunSingleAsync` result lean and matches the user’s locked preference for a separate host-facing export surface.

The second planning implication is honesty around surface data. The user asked for core fields plus wall/surface outputs in Phase 12, but the milestone roadmap still reserves full plotting/review artifacts for Phase 13. The clean boundary is to export raw or lightly derived surface distributions now, not to build the whole review layer yet. `SurfacePressureExtractor` already produces grouped `CpByBody` in stable body order, and `ControlVolumeMesh.GetWallSurfaces()` already gives deterministic wall loops. If a wall-shear-style quantity is added in Phase 12, it should be sourced from currently available near-wall state and clearly documented as whatever it physically is, rather than over-claiming a richer wall-visualization product.

The third planning implication is format scope. Supporting both `VTK` and `CSV` in Phase 12 is reasonable because they serve different jobs and can still share one export payload. `VTK` should be the primary visualization contract because it preserves topology and scalar/vector fields for ParaView-class tools. `CSV` should complement it with deterministic tabular exports for automation, fixtures, and quick inspection. The trap to avoid is duplicating field derivation logic across two writers. Phase 12 should create one canonical export snapshot and project both formats from it.

**Primary recommendation:** plan Phase 12 as three sequential slices: `(12-01) numerics-owned export snapshot and deterministic surface/mesh projection`, `(12-02) stable `VTK` and `CSV` writers plus regression coverage`, and `(12-03) opt-in host export API and benchmark-compatible orchestration that keeps the default solve contract unchanged`.

## Standard Stack

### Core
| Library / Component | Version | Purpose | Why Standard |
|---------------------|---------|---------|--------------|
| `CustomFoilSolver.Numerics` export DTOs/projection layer | current repo | Truthful cell-centered and wall-surface export payloads sourced from converged solves | The numerics project already owns `TurbulentSolveState`, `ControlVolumeMesh`, and field arrays. |
| `ControlVolumeMesh` | current repo | Stable cell centers, areas, faces, boundary zones, and wall-surface grouping | Already the canonical compact topology store for solved meshes. |
| `FlowFieldState` and `TurbulenceFieldState` | current repo | Raw field arrays for velocity, pressure derivation, `k`, and `omega` | Already the canonical storage for converged flow and turbulence state. |
| `CustomFoilSolver` host project | current repo | Async export orchestration and disk-writer entrypoints | Already owns the user-facing facade and artifact-writing style. |
| `System.Text.Json` and plain file I/O | .NET 10 BCL | Deterministic metadata and `CSV`/text artifact writing | Already used throughout benchmark/report surfaces. |

### Supporting
| Library / Asset | Version | Purpose | When to Use |
|-----------------|---------|---------|-------------|
| `SurfacePressureExtractor` | current repo | Reuse grouped `Cp` sampling and body ordering | Use as the seed for Phase 12 surface export. |
| Benchmark and blocking artifact writers | current repo | Established deterministic writer and artifact-layout patterns | Reuse naming/layout conventions rather than inventing a new artifact philosophy. |
| `CustomFoilSolver.Tests` and `CustomFoilSolver.Numerics.Tests` | current repo | Host-surface and numerics-contract regression coverage | Split export payload correctness from host API behavior the same way earlier phases did. |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| One canonical export snapshot projected into both formats | Separate VTK and CSV derivation logic | Faster to start, but risks drift between the formats and doubles verification. |
| Separate export API on the host facade | Inflate `RunSingleAsync` results with optional field blobs | Violates the locked Phase 12 context and bloats the normal runtime surface. |
| Cell-centered `VTK` plus companion `CSV` | `CSV` only | Simpler, but too weak for actual 2D visualization workflows. |
| Raw/lightly derived surface export in Phase 12 | Full plotting/review presentation now | Pulls Phase 13 work forward and muddies the milestone split. |

## Architecture Patterns

### Pattern 1: Export from a canonical solved snapshot, not live mutable state
**What:** Project `TurbulentSolveState` into immutable field/surface export records before any format-specific writing.

**When to use:** As the source of truth for all Phase 12 export writers.

**Why:** This decouples writer behavior from solver internals and prevents `VTK` and `CSV` from each recomputing slightly different field values.

### Pattern 2: Keep numerics projection and host writing separate
**What:** Numerics should own the projection of converged state into exportable values and mesh metadata; the top-level host project should own file-system orchestration and async API wiring.

**When to use:** For all public export entrypoints.

**Why:** It matches the existing solution layering and preserves a lean default solve result.

### Pattern 3: Treat `VTK` as topology-preserving primary output and `CSV` as companion output
**What:** `VTK` should carry cell geometry/topology plus scalar/vector fields; `CSV` should provide deterministic tabular exports for cells and surfaces.

**When to use:** In the first shipped writer pair.

**Why:** They serve different consumers while still sharing one source payload.

### Pattern 4: Preserve multi-element identity all the way to export
**What:** Surface outputs should remain grouped by body, and any mesh/body metadata included in the export contract should preserve canonical loop order and body identity.

**When to use:** For every surface-distribution export and any future benchmark field artifacts.

**Why:** The current solver and benchmark layers already depend on stable body identity; export should not erase it.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Field source model | A second ad hoc field object tree unrelated to `TurbulentSolveState` | One immutable export snapshot projected from `TurbulentSolveState` | Keeps export semantics tied to the shipped solver path. |
| Surface ordering | Fresh ordering heuristics in each writer | `ControlVolumeMesh.GetWallSurfaces()` and existing `Cp` grouping | Stable body order already exists and should not drift. |
| Format logic | Independent field calculations per writer | Shared export snapshot plus thin writer projections | Avoids VTK/CSV disagreement. |
| Host contract | Expanding `SingleCaseSolveResult.Completed` with field blobs | A separate opt-in export API | Preserves performance-safe integration. |

## Common Pitfalls

### Pitfall 1: Letting format writers compute physics
If `VTK` and `CSV` each derive pressure, velocity magnitude, or wall quantities independently, export outputs will drift and tests will turn brittle.

### Pitfall 2: Treating Phase 12 as a plotting phase
The user wants image artifacts eventually, but this phase should stop at truthful raw export contracts and stable files.

### Pitfall 3: Hiding surface-export limits
If wall-shear-style data is only a first-version derived quantity, the contract and docs should say so explicitly instead of implying a fully validated wall-friction product.

### Pitfall 4: Polluting the normal async solve path
Any design that forces full field materialization for every solve would violate the milestone’s performance-safe integration goal and complicate later host adoption.

### Pitfall 5: Losing benchmark compatibility
Phase 13 needs to reuse the same export foundation for promoted benchmark artifacts. If Phase 12 hard-codes only ad hoc single-run file paths, later benchmark integration will fork.

## Code Examples

### Canonical export snapshot
```csharp
public sealed record FieldExportSnapshot(
    FieldMeshTopology Mesh,
    IReadOnlyList<CellFieldSample> Cells,
    IReadOnlyList<SurfaceFieldSeries> Surfaces,
    FieldExportMetadata Metadata);
```

### Thin host export API
```csharp
public interface ICustomFoilSolver
{
    Task<FieldExportResult> ExportSingleCaseAsync(
        SingleCaseFieldExportRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
```

## Open Questions

1. **Which exact VTK flavor should Phase 12 target first?**
   - What we know: the export must be stable and useful for external visualization tools.
   - Recommendation: use a simple legacy or XML VTK layout that is easy to write deterministically from the current compact mesh.

2. **How strong should the wall-shear-style quantity be in Phase 12?**
   - What we know: the context explicitly allows a credible limited first version.
   - Recommendation: plan an honest first contract sourced from current near-wall data and defer a richer validated wall review story to Phase 13.

## Sources

### Project sources
- `D:/Agents/CustomFoilSolver/.planning/ROADMAP.md`
- `D:/Agents/CustomFoilSolver/.planning/REQUIREMENTS.md`
- `D:/Agents/CustomFoilSolver/.planning/STATE.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/12-field-export-foundations/12-CONTEXT.md`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Services/ICustomFoilSolver.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Mesh/ControlVolumeMesh.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Fields/FlowFieldState.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Fields/TurbulenceFieldState.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Solvers/TurbulentSolveState.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Surface/SurfacePressureExtractor.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkArtifactWriter.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceArtifactWriter.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BlockingBenchmarkArtifactWriter.cs`

## Metadata

**Confidence breakdown:**
- Numerics projection boundary: HIGH
- Host API layering: HIGH
- Dual-format writer approach: HIGH
- Exact first wall-shear representation: MEDIUM

**Research date:** 2026-03-14
**Valid until:** 2026-06-14
