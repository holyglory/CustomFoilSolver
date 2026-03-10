# Phase 2: Airfoil-Aware Meshing - Research

**Researched:** 2026-03-10
**Domain:** 2D external-flow meshing for wall-resolved RANS airfoil sections
**Confidence:** MEDIUM

<user_constraints>
## User Constraints (from CONTEXT.md)

### Mesh Control Surface
- Phase 2 should expose a small preset family plus optional overrides, not a raw expert-only mesh API.
- Built-in profiles should be a small named set rather than one single mode or many specialized variants.
- The default mesh should prioritize solver-ready quality for later standard k-omega and SST runs, not fast preview meshing.
- The effective meshing recipe should be preserved in mesh output/report metadata for reproducibility.
- Overrides should be intent-level and section-wide rather than low-level raw knobs or per-element tuning.
- Unsafe override requests should be rejected with diagnostics rather than silently clamped.
- Preset behavior may evolve over time; preset names do not need to be treated as a strict compatibility contract.
- Meshing should be deterministic for identical geometry and meshing inputs.
- Phase 2 should not include a "force mesh anyway" escape hatch.
- Mesh generation may succeed with warnings when quality is below target but not outright invalid.

### Boundary-Layer Behavior
- The default wall-layer strategy should be wall-resolved and solver-oriented.
- All solid bodies in a multi-element section should receive wall-layer treatment by default.
- When full wall layers do not fit in a narrow gap, the mesher should relax/compress them locally and warn rather than fail by default.
- The layer-to-core transition should prioritize a smooth transition over minimizing total cell count.

### Mesh Topology Preference
- There is a strong preference for a rectangular/cartesian mesh style with two broad cell situations: cells fully in the fluid and cells that intersect the solid boundary.
- This is a strong preference, not a hard locked requirement for Phase 2 planning.

### Claude's Discretion
- Exact profile names and the minimum useful override set.
- Exact wake-length, far-field-size, and layer-growth heuristics within the decisions above.
- Exact warning thresholds and the shape of the typed mesh diagnostics object, as long as it stays host-friendly and machine-readable.

### Deferred Ideas
None - discussion stayed within phase scope.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| MESH-01 | User can generate an automatic 2D external-flow mesh for an imported section without using an external meshing tool | Plan a library-native meshing pipeline over `SectionGeometry`, with deterministic staged generation inside the .NET codebase rather than invoking Gmsh/OpenFOAM as runtime dependencies. |
| MESH-02 | User can generate meshes with boundary-layer resolution suitable for wall-resolved standard k-omega and SST k-omega runs | Treat first-layer spacing, layer count, total thickness, and growth ratio as first-class preset outputs; plan for a solver-oriented wall-spacing assumption to be recorded in mesh metadata. |
| MESH-03 | User can generate meshes that preserve separate bodies, narrow gaps, and wake refinement for multi-element sections | Use gap-aware quadtree/cartesian refinement, explicit wake strip refinement behind each trailing edge, and local layer relaxation instead of per-element manual tuning. |
| MESH-04 | User can inspect mesh-quality diagnostics for a generated case before or after solving | Add a typed mesh diagnostics/report contract with stable codes, scalar metrics, warning/error thresholds, and recipe provenance so the host can reject unsafe meshes before solve time. |
</phase_requirements>

## Summary

Phase 2 should be planned as a deterministic, library-native 2D meshing pipeline built on top of the accepted Phase 1 geometry contract: `SectionGeometry.Elements[*].CanonicalLoop` is already canonical physical-space input, and `ReferenceMetadata` already fixes chord, area, and axis conventions. The mesher should not re-interpret geometry or re-parse raw coordinates. It should take valid section loops, derive a solver-oriented sizing field, build a rectangular/quadtree background mesh, cut/snap cells against the body geometry, insert wall-normal layers on every solid body, apply explicit wake and gap refinement, and then run a hard quality gate that returns typed diagnostics and recipe metadata.

The strongest planning implication is that there is no single official .NET package that gives you this whole CFD meshing workflow end-to-end. The official docs reviewed cover robust polygon operations and mainstream meshing patterns, not a ready-made solver-quality airfoil mesher for .NET. Plan to own the staged meshing workflow in `CustomFoilSolver`, but do not hand-roll robust polygon offsetting, clipping, containment, or intersection logic. Reuse `NetTopologySuite` for topology and distance queries and add `Clipper2` for deterministic polygon offsetting/clipping and layer-envelope operations.

For the user-facing API, keep the surface small: a few named presets, a few intent-level overrides, and a typed report object that records what assumptions were used. The planner should explicitly resolve one critical cross-phase issue early: wall-resolved k-omega/SST meshes need a wall-spacing assumption, but Phase 3 flow conditions do not exist yet. The meshing contract therefore needs either an optional reference Reynolds/operating-point hint or a documented conservative default envelope that is stored in mesh metadata.

**Primary recommendation:** Implement Phase 2 as a staged hybrid mesher: quadtree/cartesian background grid -> gap/wake-aware refinement -> cut/snap against canonical loops -> wall-layer insertion with local relaxation -> pre-solve quality gate with typed diagnostics.

## Standard Stack

### Core
| Library / Component | Version | Purpose | Why Standard |
|---------------------|---------|---------|--------------|
| `CustomFoilSolver.Geometry` | current repo | Canonical section loops, reference metadata, and geometry diagnostics | Phase 1 already guarantees trusted physical-space geometry and stable typed diagnostics; meshing should consume this contract directly. |
| `NetTopologySuite` | 2.6.x in repo | Polygon validity, containment, distance, intersection, and spatial predicates | Already used in production geometry validation; it is the right base for section topology, gap measurements, and mesh-boundary clipping checks. |
| `Clipper2` | 1.5.4 | Deterministic polygon clipping, offsetting, simplification, and integer-backed `PathsD` operations | Best fit for layer envelopes, wake strips, far-field boxes, and cut-cell polygon clipping without hand-rolled numeric edge cases. |

### Supporting
| Library / Asset | Version | Purpose | When to Use |
|-----------------|---------|---------|-------------|
| xUnit test project | 2.9.3 | Contract tests and semantic regressions | Reuse the current test style for meshing contracts, diagnostics, and fixture-driven acceptance tests. |
| Geometry fixture corpus | current repo | Single-element, multi-element, UIUC, and NASA regression anchors | Seed mesh acceptance tests, gap cases, and later mesh-quality baselines. |
| Phase 1 diagnostic pattern | current repo | Stable machine-readable codes plus measured values and tolerances | Mirror this design for `MESH_*` diagnostics instead of freeform strings. |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| `Clipper2` for offsets/clipping | Repeated `NetTopologySuite` buffer/intersection workflows | Simpler dependency story, but weaker control over deterministic offsetting and layer-envelope cleanup. |
| Hybrid cartesian/cut-cell core | Fully unstructured triangle-first mesher | Easier generic triangulation, but weaker alignment with the user's strong cartesian preference and weaker control of wake strips and cut-cell diagnostics. |
| Library-native meshing pipeline | External Gmsh/OpenFOAM execution | Faster prototype, but violates `MESH-01` and the project's no-external-tool direction. |

**Installation:**
```bash
dotnet new classlib -n CustomFoilSolver.Meshing -o src/CustomFoilSolver.Meshing
dotnet add src/CustomFoilSolver.Meshing/CustomFoilSolver.Meshing.csproj package Clipper2 --version 1.5.4
dotnet add src/CustomFoilSolver.Meshing/CustomFoilSolver.Meshing.csproj package NetTopologySuite --version 2.6.0
dotnet add src/CustomFoilSolver.Meshing/CustomFoilSolver.Meshing.csproj reference src/CustomFoilSolver.Geometry/CustomFoilSolver.Geometry.csproj
```

## Architecture Patterns

### Recommended Project Structure
```text
src/
|-- CustomFoilSolver.Geometry/        # Existing canonical geometry contracts
`-- CustomFoilSolver.Meshing/
    |-- Contracts/                    # Mesh requests, results, presets, overrides
    |-- Domain/                       # Cells, faces, boundaries, recipe metadata
    |-- Sizing/                       # Chord-, gap-, curvature-, wake-, and far-field rules
    |-- Cartesian/                    # Quadtree background grid and cut-cell generation
    |-- Layers/                       # Wall-normal layer insertion and gap relaxation
    |-- Diagnostics/                  # Mesh codes, metrics, and quality gate
    `-- Serialization/                # Optional mesh/report export helpers
```

### Pattern 1: Deterministic Staged Meshing Pipeline
**What:** Follow the same broad workflow used by mainstream automated meshers: build a background grid, conform it to geometry, then add layers and validate quality. In 2D for this project, that means quadtree/cartesian cell generation, cut-cell clipping against section loops, then explicit layer insertion and diagnostics.
**When to use:** Every automatic mesh build for both single-element and multi-element sections.
**Example:**
```csharp
var sizing = MeshSizingField.From(sectionGeometry, preset, overrides);
var background = CartesianGridBuilder.Create(sectionGeometry, sizing).RefineDeterministically();
var cutMesh = CutCellClipper.Trim(background, sectionGeometry.Elements);
var layered = BoundaryLayerBuilder.Insert(cutMesh, sizing.WallRules, sizing.GapRules);
var diagnostics = MeshQualityEvaluator.Evaluate(layered, sizing.QualityThresholds);
return MeshGenerationResult.From(layered, diagnostics, sizing.RecipeMetadata);
```

### Pattern 2: Size Field Over Raw Meshing Knobs
**What:** Derive cell sizes from a composed sizing field, not from dozens of direct meshing knobs. The sizing field should combine: wall distance, local curvature, trailing-edge thickness, inter-element gap width, wake strip rules, and far-field distance. This matches mainstream meshing tools that separate refinement fields from final topology generation.
**When to use:** For preset definitions and for every user override. Overrides should modify intent-level targets, then regenerate the derived sizing field.
**Example:**
```csharp
var size = Min(
    WallRule(firstLayerHeight, growthRatio, layerCount),
    GapRule(localGapWidth),
    WakeRule(trailingEdge, wakeLength, wakeWidth),
    FarFieldRule(referenceChord, outerBoundaryDistance));
```

### Pattern 3: Layer Stack With Local Relaxation, Not Global Failure
**What:** Insert wall-normal layers on every body by default, but pre-compute whether opposing layer envelopes collide in narrow gaps. If they do, reduce local layer count and/or total thickness, then emit a warning with measured values. This is directly aligned with the locked user decisions and with how mainstream layered meshers expose shrink/relax controls.
**When to use:** Multi-element sections, blunt trailing edges, and any geometry where the nominal wall stack does not fit.
**Example:**
```csharp
if (gapWidth < 2.0 * requestedLayerThickness)
{
    var relaxed = WallLayerRules.RelaxForGap(gapWidth);
    diagnostics.AddWarning(MeshDiagnosticCodes.LayerCompressedInGap, measuredValue: gapWidth);
    Apply(relaxed);
}
```

### Pattern 4: Quality-Gated Result Contract
**What:** Mesh generation should return a typed result with `Accepted`, `Warnings`, `Errors`, scalar quality metrics, and recipe metadata. Keep the Phase 1 pattern: stable codes, severities, measured values, tolerances, and related element IDs.
**When to use:** Every meshing request, including warning-only cases that remain solver-eligible.
**Example:**
```csharp
public sealed record MeshGenerationResult(
    bool Accepted,
    SolverMesh? Mesh,
    MeshRecipeMetadata Recipe,
    MeshDiagnostics Diagnostics);
```

### Anti-Patterns to Avoid
- **Hidden geometry repair during meshing:** Phase 1 already owns topology acceptance; Phase 2 should consume accepted geometry, not silently change loops.
- **Expert-knob explosion:** Raw per-element controls will break determinism, make testing harder, and conflict with the user constraints.
- **Wake refinement inferred only from curvature:** Airfoil wakes need explicit downstream refinement; trailing-edge curvature alone is not enough.
- **Quality judged only by "solver did not crash":** Quality must be measured before solve time with explicit metrics and thresholds.
- **Non-deterministic floating classification:** Stable precision, ordering, and tie-break rules are mandatory if identical inputs must reproduce identical meshes.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Polygon offsetting for wall layers and wake strips | Custom normal-offset and self-intersection cleanup code | `Clipper2` offsetting and simplification | Offset polygons in narrow gaps and around sharp trailing edges produce edge cases quickly; the library already solves this class of robustness problems. |
| Polygon clipping and boolean operations for cut cells | Custom segment-intersection sweeps | `Clipper2` plus `NetTopologySuite` predicates | Cut-cell generation depends on reliable boolean clipping and containment decisions. |
| Gap/overlap/topology checks | Ad hoc point-to-segment loops | `NetTopologySuite` validity, distance, and intersection operations | The repo already trusts NTS for topology validation; meshing should extend that pattern instead of inventing a second geometry kernel. |
| Mesh diagnostics transport | Unstructured log strings | Typed `MeshDiagnostics` + stable `MeshDiagnosticCodes` | The host needs machine-readable warnings/errors before the solver is trusted. |
| Recipe provenance | Freeform text blobs | Typed `MeshRecipeMetadata` stored with every mesh/report | Reproducibility is a locked requirement and should survive preset evolution. |

**Key insight:** Own the meshing workflow, but outsource robust polygon math. The risky part to hand-roll here is not the quadtree itself; it is the geometry robustness around offsets, clipping, gap collisions, and deterministic classification.

## Common Pitfalls

### Pitfall 1: Pretending wall-resolved meshing is purely geometric
**What goes wrong:** The mesh claims to be suitable for standard k-omega/SST, but the first-layer height is disconnected from any operating envelope, so "solver-ready" is arbitrary.
**Why it happens:** Wall-resolved suitability depends on near-wall spacing assumptions that are usually expressed through a target `y+` and a reference operating condition, not just chord fractions.
**How to avoid:** In planning, reserve a request field or preset input for a reference Reynolds/operating envelope, or document a conservative default envelope and always write that assumption into `MeshRecipeMetadata`.
**Warning signs:** First-layer height is hard-coded only as a fraction of chord; metadata cannot tell the host what wall-spacing assumption was used.

### Pitfall 2: Letting narrow-gap layer collisions become hard failures
**What goes wrong:** Multi-element cases fail outright or create tangled cells when opposing wall layers meet in slat/flap gaps.
**Why it happens:** Layer envelopes collide before the core mesh is created, especially when both bodies receive full wall treatment.
**How to avoid:** Measure local gap widths before layer insertion, relax layer count/thickness locally, and emit warning diagnostics instead of silently clamping or globally failing.
**Warning signs:** Negative-area cut cells, missing cells in gaps, abrupt one-cell channels, or unexplained layer drops.

### Pitfall 3: Under-resolving the trailing edge and wake
**What goes wrong:** Drag, wake recovery, and solver convergence become overly sensitive to the mesh even when the body surface looks well resolved.
**Why it happens:** Airfoil validation grids and NASA notes both show that trailing-edge and wake resolution materially affect airfoil results.
**How to avoid:** Treat wake refinement as a dedicated downstream strip rule with its own length and width heuristics; do not rely on generic curvature refinement to handle the wake.
**Warning signs:** Too few streamwise cells behind the trailing edge, large drag shifts when wake length changes, or highly stretched cells leaving the trailing edge immediately.

### Pitfall 4: Using far-field extents that are too small for the claimed use case
**What goes wrong:** Outer-boundary placement contaminates forces or changes high-lift behavior, especially for drag-sensitive studies.
**Why it happens:** Practical production meshes want smaller domains, while validation grids often place far boundaries much farther away.
**How to avoid:** Make far-field size a preset-level decision, include it in recipe metadata, and expose a stricter far-field preset for validation or drag-sensitive studies.
**Warning signs:** Force coefficients change materially when the outer boundary is enlarged while inner resolution is held fixed.

### Pitfall 5: Losing determinism in cut-cell generation
**What goes wrong:** Identical geometry and inputs produce different cell counts, IDs, or diagnostics across runs.
**Why it happens:** Floating-point tie breaks, unstable iteration order, and unconstrained precision models cause small classification differences.
**How to avoid:** Fix a precision policy, sort geometry and cells deterministically, and keep diagnostic emission order stable.
**Warning signs:** Regression diffs with no input change, different diagnostics on repeated runs, or inconsistent mesh recipe hashes.

### Pitfall 6: Making diagnostics human-readable but not machine-usable
**What goes wrong:** The host can display a warning string, but it cannot make policy decisions such as "reject if max skewness exceeds threshold" or "warn if 12 cells collapsed in gaps."
**Why it happens:** Teams often stop at log messages instead of designing a real diagnostics contract.
**How to avoid:** Mirror the Phase 1 diagnostics shape: stable code, severity, measured value, tolerance/threshold, element IDs, and summary rollups.
**Warning signs:** Tests assert message wording instead of codes/values, or callers need regex/string matching to understand a mesh failure.

## Code Examples

Verified patterns from official sources:

### Boundary-layer parameters are separate first-class inputs
```geo
Field[1] = BoundaryLayer;
Field[1].hwall_n = 1e-4;
Field[1].ratio = 1.15;
Field[1].thickness = 8e-3;
Field[1].Quads = 1;
```
Source pattern: [Gmsh reference manual](https://gmsh.info/doc/texinfo/gmsh.html)

### Robust polygon offsetting should be library-backed
```csharp
using Clipper2Lib;

PathsD expanded = Clipper.InflatePaths(surfaceLoops, delta, JoinType.Round, EndType.Polygon, 8);
```
Source pattern: [Clipper2 InflatePaths](https://angusj.com/clipper2/Docs/Units/Clipper/Functions/InflatePaths.htm)

### Mainstream automated meshing is staged, not monolithic
```text
castellatedMesh true;
snap            true;
addLayers       true;
```
Source pattern: [OpenFOAM snappyHexMesh overview](https://doc.openfoam.com/2306/tools/pre-processing/mesh/generation/snappyhexmesh/)

### Project-specific build pattern to preserve current contracts
```csharp
var section = importedGeometry.Geometry!;
var request = MeshGenerationRequest.For(section, MeshPreset.SolverDefault);
var result = mesher.Generate(request);
Assert.Equal(section.ReferenceMetadata!.ReferenceChord, result.Recipe.ReferenceChord);
```
Source pattern: current project contract shape plus the staged meshing references above

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| Manually blocked O-grid/C-grid mesh per case | Automated size-field-driven cartesian/cut-cell mesh with explicit layer insertion | Mainstream by the 2010s and still current in 2026 | Makes library-native automatic meshing feasible without a CAD-style blocking UI. |
| Raw low-level meshing knobs exposed directly to users | Small preset family plus derived heuristics and typed diagnostics | Productized meshing workflows converged on this in the 2010s-2020s | Matches the locked API constraints and keeps heuristics evolvable. |
| Generic refinement around the body only | Dedicated wake, gap, and wall-layer logic | Now standard for airfoil and high-lift workflows | Phase 2 must budget explicit work for wake strips and narrow-gap handling. |
| Solver convergence used as the first mesh check | Pre-solve mesh quality gating with non-orthogonality/skewness and layer diagnostics | Standard best practice in modern CFD toolchains | `MESH-04` needs a real diagnostics object, not just mesh generation success/failure. |

**Deprecated/outdated:**
- Single global cell size for the whole domain: not credible for wall-resolved airfoil work.
- Treating "no invalid polygons" as sufficient mesh quality: solver-facing metrics still need to be checked.
- Assuming trailing-edge refinement emerges automatically from curvature rules: explicit wake treatment is now the safer baseline.

## Open Questions

1. **What exact solver-facing mesh topology should Phase 2 freeze?**
   - What we know: the user prefers cartesian/cut-cell style, and later phases need a solver-ready 2D mesh without external reinterpretation.
   - What's unclear: whether the later solver wants arbitrary polygon cells, quad-dominant cells with optional splits, or another restricted topology.
   - Recommendation: resolve the `SolverMesh` contract in Wave 0 of planning before implementation begins.

2. **How will wall-resolved spacing be parameterized before Phase 3 flow conditions exist?**
   - What we know: wall-resolved k-omega/SST suitability requires an operating assumption, not just a geometry scale.
   - What's unclear: whether v1 should target a fixed conservative Reynolds envelope or accept an optional meshing-time operating hint.
   - Recommendation: add an optional reference operating envelope input or clearly document the default envelope and persist it in metadata.

3. **How many presets are actually needed?**
   - What we know: the user wants a small named set, solver-ready by default, and no expert-only raw API.
   - What's unclear: whether a single default plus density bias is enough, or whether multi-element/high-lift cases need a separate gap-aware preset.
   - Recommendation: plan for no more than three presets: one solver default, one high-lift gap-aware variant, and one far-field/validation-oriented variant.

4. **Which diagnostics should be fatal in Phase 2 versus warning-only?**
   - What we know: unsafe override requests must reject, and marginal but usable meshes may succeed with warnings.
   - What's unclear: where to draw the initial acceptance line for skewness, non-orthogonality, tiny cut cells, and layer compression.
   - Recommendation: design the diagnostics contract now, but expect threshold tuning against Phase 4 solver evidence before locking values permanently.

## Sources

### Primary (HIGH confidence)
- Project contract and conventions:
  - `docs/geometry-import-conventions.md`
  - `.planning/phases/01-geometry-foundations/01-VERIFICATION.md`
  - `src/CustomFoilSolver.Geometry/Sections/SectionGeometry.cs`
  - `src/CustomFoilSolver.Geometry/Diagnostics/GeometryDiagnostics.cs`
  - `src/CustomFoilSolver.Geometry/Validation/SectionTopologyAnalyzer.cs`
- Clipper2 official docs:
  - [Overview](https://angusj.com/clipper2/Docs/Overview.htm)
  - [InflatePaths](https://angusj.com/clipper2/Docs/Units/Clipper/Functions/InflatePaths.htm)
  - [NuGet package](https://www.nuget.org/packages/Clipper2)
- Gmsh official docs:
  - [Reference manual](https://gmsh.info/doc/texinfo/gmsh.html)
- OpenFOAM official docs:
  - [snappyHexMesh overview](https://doc.openfoam.com/2306/tools/pre-processing/mesh/generation/snappyhexmesh/)
  - [snappyHexMesh layers](https://doc.openfoam.com/2306/tools/pre-processing/mesh/generation/snappyhexmesh/layers/)
  - [Mesh quality controls](https://doc.openfoam.com/2306/tools/pre-processing/mesh/generation/snappyhexmesh/meshquality/)
  - [snappyHexMesh quick reference](https://doc.openfoam.com/2306/tools/pre-processing/mesh/generation/snappyhexmesh/quick-reference/)
- NASA Turbulence Modeling Resource:
  - [2D ZPG flat plate grids](https://turbmodels.larc.nasa.gov/2DZPflatplate_grids.html)
  - [NACA 0012 validation notes](https://turbmodels.larc.nasa.gov/naca0012_val.html)
  - [Airfoil wake grid family](https://turbmodels.larc.nasa.gov/airfoilwake_grids.html)
- NetTopologySuite package reference:
  - [NuGet package](https://www.nuget.org/packages/NetTopologySuite)

### Secondary (MEDIUM confidence)
- None needed beyond the primary sources above.

### Tertiary (LOW confidence)
- None. Remaining uncertainty is about project choices, not source quality.

## Metadata

**Confidence breakdown:**
- Standard stack: MEDIUM - official docs strongly support `NetTopologySuite` plus `Clipper2` for geometry robustness, but the end-to-end meshing workflow still has to be implemented in-house.
- Architecture: HIGH - the staged background-grid -> conform -> layers -> quality-gate pattern is strongly supported by mainstream meshing workflows and fits the user constraints well.
- Pitfalls: HIGH - narrow-gap layer conflicts, wake sensitivity, and quality-gate needs are consistently supported by official CFD docs and NASA validation material.

**Research date:** 2026-03-10
**Valid until:** 2026-06-10
