# Phase 4: Turbulence Solvers and Single-Case Outputs - Research

**Researched:** 2026-03-11
**Domain:** Wall-resolved `k-omega` / `SST k-omega` RANS closure and single-run aerodynamic outputs for a .NET airfoil solver
**Confidence:** MEDIUM-HIGH

<user_constraints>
## User Constraints (from CONTEXT.md)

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
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| `SOLV-01` | User can run a steady 2D RANS solve using the standard `k-omega` turbulence model | Plan a wall-resolved `k-omega` slice that extends the existing Phase 3 steady core with turbulence field storage, wall distance support, and explicit freestream turbulence initialization. |
| `SOLV-02` | User can run a steady 2D RANS solve using the `SST k-omega` turbulence model | Reuse the same solver surface and turbulence-state plumbing, then add the SST blending, production limiter, and model-selection path as a second wave. |
| `RESU-01` | User can retrieve lift and drag for a completed case | Add pressure-plus-shear force integration over wall boundaries grouped from mesh body identity. |
| `RESU-02` | User can retrieve `Cx` and `Cy` for a completed case | Reuse the frozen freestream-axis conventions and section reference area metadata from earlier phases when converting forces to coefficients. |
| `RESU-03` | User can retrieve the reference area used for the reported coefficients | Carry through the existing section reference metadata directly into the Phase 4 result object. |
| `RESU-04` | User can retrieve surface pressure coefficient data for a completed case | Build a body-grouped wall-surface extraction path that preserves canonical traversal order. |
</phase_requirements>

## Summary

Phase 4 should be planned as three linked deliverables rather than a single broad "RANS solver" task:

1. Extend the Phase 3 baseline solve core with turbulence field storage, wall-distance support, near-wall boundary treatment, and the wall-resolved standard `k-omega` model.
2. Add `SST k-omega` as a second model on the same run surface, using explicit model selection and preserving a shared host-facing result contract.
3. Add aerodynamic result extraction, including total forces and coefficients plus body-grouped `Cp`, while keeping raw history and warnings intact for Phase 5.

The strongest planning implication is that Phase 4 needs one more shared infrastructure layer before the second turbulence model or output DTOs land: wall distance, turbulence field buffers, and turbulence initialization policy. Both Wilcox `k-omega` and SST rely on stable near-wall handling and wall distance, so those pieces belong early in the phase rather than being hidden inside one model's implementation.

The second planning implication is that Phase 4 should not collapse into a "results-only" surface. The roadmap still defers convergence classification and result trust to Phase 5, so the production single-run result should coexist with the raw Phase 3 solve state rather than replacing it. The likely pattern is a shared solve result that contains aerodynamic outputs plus the existing warnings and enough links back to raw history or restart state for later trust work.

**Primary recommendation:** Plan Phase 4 around three waves: `(04-01) wall-resolved standard k-omega and turbulence-state infrastructure`, `(04-02) SST plus shared model-selection plumbing`, and `(04-03) force/Cp extraction and single-run result contracts with benchmark-backed regression fixtures`.

## Standard Stack

### Core
| Library / Component | Version | Purpose | Why Standard |
|---------------------|---------|---------|--------------|
| `CustomFoilSolver.Numerics` | current repo | Extend the steady baseline core with turbulence transport, eddy viscosity, wall distance, and surface force integration | Keeps turbulence and result extraction adjacent to the existing finite-volume core and avoids premature extra projects. |
| `CustomFoilSolver.Cases` | current repo | Hold explicit turbulence-model selection and any host-facing run configuration additions | Matches the existing immutable contract-first pattern for host inputs. |
| Wall-resolved `k-omega` / `SST` closures | in-house implementation | Two-equation RANS turbulence transport over the existing compressible low-Mach path | Directly matches the project requirements and existing wall-resolved meshing goals. |

### Supporting
| Library / Asset | Version | Purpose | When to Use |
|-----------------|---------|---------|-------------|
| NASA Turbulence Modeling Resource | current website | Canonical equations, implementation notes, and benchmark cases for Wilcox `k-omega`, SST, and compressible RANS conventions | Use as the primary source of truth for model form and later validation fixtures. |
| Existing meshing regression corpus | current repo | Reuse trusted single-element and multi-element geometries with preserved body identity | Use for deterministic regression and output-shape tests before Phase 5 validation deepens the benchmark lane. |
| xUnit test projects | current repo | Regression, transport, and result-object coverage | Continue the existing test-lane pattern established in earlier phases. |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| One shared turbulence execution surface | Separate solver entry points per model | Simpler per model, but duplicates orchestration and makes the Phase 4 result contract harder to keep uniform. |
| Wall-resolved near-wall treatment first | Wall functions as the default Phase 4 path | Easier to get running on coarse meshes, but conflicts with the Phase 2 wall-resolved meshing goal and the explicit "warn but run" policy for marginal wall resolution. |
| Keep result DTOs in `CustomFoilSolver.Numerics` for now | Spin up a separate `Results` project in Phase 4 | A separate project may be warranted later, but it introduces extra surface area before the Phase 4 output contract is stable. |

## Architecture Patterns

### Pattern 1: Shared Turbulence Run Surface, Model-Specific Kernels
**What:** Add one explicit turbulence-model enum to the run contract, but keep model-specific source terms and coefficients behind a shared orchestration path.
**When to use:** For all Phase 4 single-case runs.
**Example:**
```csharp
var request = TurbulentRunRequest.Create(case, TurbulenceModelKind.SstKOmega);
var result = turbulentSolver.Run(request);
```

### Pattern 2: Wall Distance and Turbulence Buffers as Shared Infrastructure
**What:** Compute wall distance, wall ownership, and turbulence field buffers once, then let both `StandardKOmega` and `SstKOmega` consume them.
**When to use:** Before implementing the first turbulence model.
**Example:**
```csharp
var wallMetrics = WallDistanceField.Build(controlVolumeMesh);
var turbulence = TurbulenceFieldState.Allocate(controlVolumeMesh);
```

### Pattern 3: Force and Cp Extraction from Body-Grouped Wall Faces
**What:** Integrate pressure and shear only over wall boundary zones, then group outputs by `BodyId` while preserving canonical traversal order for `Cp`.
**When to use:** In the single-run result extraction wave.
**Example:**
```csharp
var forces = SurfaceForceIntegrator.Integrate(mesh, fields, reference);
var cp = SurfacePressureExtractor.BuildBodySeries(mesh, fields, reference);
```

### Pattern 4: Warning-Bearing Outputs, Not Trust Labels
**What:** Phase 4 returns aerodynamic outputs even when wall-resolution or setup warnings exist, but it does not decide whether the run is "credible."
**When to use:** For all completed turbulence runs until Phase 5 lands.
**Example:**
```csharp
return SingleRunResult.CreateCompleted(outputs, warnings, modelKind, rawState);
```

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Model definition | An ad hoc hybrid between old Wilcox and SST variants | One documented Wilcox standard form and one documented SST form | Avoids silent variant drift and makes validation possible later. |
| Near-wall treatment | Default wall functions for everything | Wall-resolved near-wall treatment first, with explicit warnings when wall resolution is marginal | Aligns with the existing mesh strategy and the user's warning policy. |
| Output shape | Separate DTOs per turbulence model | One shared single-run result contract with model metadata | Preserves API simplicity and meets the locked Phase 4 context. |
| Cp organization | A flat x-sorted list across all elements | Body-grouped canonical-loop series | Preserves multi-element identity and later sweep/API consistency. |
| Results scope | Full converged field arrays in the Phase 4 result | Scalar outputs, reference area, body-grouped `Cp`, warnings, and links to raw state | Keeps Phase 4 inside scope and avoids stealing from later API/result phases. |

## Common Pitfalls

### Pitfall 1: Treating "standard k-omega" as an undefined label
**What goes wrong:** Different Wilcox variants produce materially different behavior, and validation becomes ambiguous.
**How to avoid:** Lock one named variant in the plan and document it explicitly. NASA TMR identifies Wilcox (2006) as the latest "standard" version.

### Pitfall 2: Implementing SST without freezing the exact variant
**What goes wrong:** Production limiter and blending details drift between papers and codebases.
**How to avoid:** Choose one documented SST form up front. NASA TMR and OpenFOAM both point to the 2003 form, with explicit notes about the corrected production term and limiter.

### Pitfall 3: Hiding wall-resolution problems behind silent fallback behavior
**What goes wrong:** Runs appear "successful" but the user cannot tell when mesh resolution is weak for wall-resolved turbulence closure.
**How to avoid:** Compute wall metrics explicitly, attach machine-readable warnings, and keep outputs warning-bearing rather than silently changing treatment.

### Pitfall 4: Assuming current wall-face ordering is already the user-facing Cp order
**What goes wrong:** Multi-element `Cp` series become unstable or hard to plot because mesh boundary ordering is not explicitly normalized to a body-level traversal contract.
**How to avoid:** Plan a dedicated surface-series builder that groups by body and freezes canonical ordering semantics in tests.

### Pitfall 5: Letting Phase 4 absorb Phase 5 responsibilities
**What goes wrong:** The result object grows terminal-status, trust scoring, and benchmark judgment logic before the turbulence outputs are even stable.
**How to avoid:** Keep Phase 4 focused on producing outputs plus warnings and raw state; reserve trust, convergence labeling, and benchmark judgment for Phase 5.

## Planning Guidance

### Recommended Project Structure for This Phase
```text
src/
`-- CustomFoilSolver.Numerics/
    |-- BoundaryConditions/
    |-- Fields/
    |-- Physics/
    |-- Results/
    |-- Solvers/
    |-- Surface/
    `-- Turbulence/
tests/
`-- CustomFoilSolver.Numerics.Tests/
    |-- Fixtures/
    |-- Results/
    |-- Solvers/
    `-- Turbulence/
```

### Wave Breakdown Recommendation
- `04-01`: add turbulence field state, wall-distance support, freestream turbulence initialization policy, and wall-resolved standard `k-omega`.
- `04-02`: add `SST k-omega`, model enum selection, shared solver plumbing, and regression coverage that exercises both models on the same host-facing surface.
- `04-03`: add force integration, coefficient conversion, body-grouped `Cp`, and single-run result contracts with benchmark-backed repeatability coverage.

### Minimum Useful Verification in Phase 4
- Model-level transport tests that prove positivity clamps or lower bounds, wall-boundary handling, and shared field layout for both models.
- Single-case regression fixtures for at least one single-element airfoil and one multi-element airfoil that assert repeatable `Lift`, `Drag`, `Cx`, `Cy`, reference area, and body-grouped `Cp` structure.
- Contract tests that prove both turbulence models return the same top-level result shape and echo model selection in metadata.

## Open Questions

1. **How explicit should freestream turbulence initialization be in the public contract?**
   - What we know: model selection must be explicit; turbulence model defaults must not be hidden.
   - What is still open: whether turbulence intensity and length scale become explicit caller inputs in Phase 4, or whether Phase 4 starts with a documented default policy and adds explicit knobs later.
   - Recommendation: planner may choose a compact turbulence-initialization contract with documented defaults if omitted, but should not bury the policy inside solver internals.

2. **What exact Wilcox form should map to `StandardKOmega`?**
   - What we know: the project requirement says "standard `k-omega`."
   - What is still open: whether the implementation names and documents Wilcox 2006 directly or introduces a looser alias.
   - Recommendation: plan around the documented Wilcox 2006 standard form so Phase 5 validation and future comparison work have a precise target.

3. **How should `Cp` sampling granularity be defined?**
   - What we know: `Cp` must be grouped by body and preserve canonical order.
   - What is still open: whether Phase 4 returns face-centered samples, node-centered samples, or a resampled body series.
   - Recommendation: face-centered wall samples are the smallest useful Phase 4 contract and align naturally with the current control-volume boundary representation.

## Sources

### Primary sources
- NASA Turbulence Modeling Resource: Wilcox `k-omega`
  - https://tmbwg.github.io/turbmodels/wilcox.html
- NASA Turbulence Modeling Resource: Menter SST
  - https://tmbwg.github.io/turbmodels/sst.html
- NASA Turbulence Modeling Resource: compressible RANS implementation notes
  - https://tmbwg.github.io/turbmodels/implementrans.html
- NASA Turbulence Modeling Resource: 2D NACA 0012 validation
  - https://tmbwg.github.io/turbmodels/naca0012_val.html
- OpenFOAM official SST user guide
  - https://www.openfoam.com/documentation/guides/latest/doc/guide-turbulence-ras-k-omega-sst.html

### Project sources
- `D:/Agents/CustomFoilSolver/.planning/phases/04-turbulence-solvers-and-single-case-outputs/04-CONTEXT.md`
- `D:/Agents/CustomFoilSolver/.planning/ROADMAP.md`
- `D:/Agents/CustomFoilSolver/.planning/REQUIREMENTS.md`
- `D:/Agents/CustomFoilSolver/.planning/STATE.md`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Cases/Contracts/SimulationCaseContracts.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Solvers/SteadyFlowSolver.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Solvers/SteadySolveState.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Mesh/ControlVolumeMesh.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Meshing/Domain/SolverMesh.cs`
- `D:/Agents/CustomFoilSolver/docs/low-mach-flow-conventions.md`

## Metadata

**Confidence breakdown:**
- Shared run-surface and result-contract guidance: HIGH
- Wall-distance and turbulence-field infrastructure needs: HIGH
- Exact turbulence initialization policy and Cp sample granularity: MEDIUM

**Research date:** 2026-03-11
**Valid until:** 2026-06-11
