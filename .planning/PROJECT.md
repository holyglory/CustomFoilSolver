# CustomFoilSolver

## What This Is

CustomFoilSolver is a shipped C#/.NET 10 library for 2D CFD meshing and solving around airfoils and related section geometries. It is designed as a modern, embeddable alternative to XFoil for aviation workflows that need better convergence behavior and a much lighter integration footprint than OpenFOAM. The library accepts SELIG-defined shapes, runs asynchronously inside the host application, and returns typed aerodynamic results or full polar data directly to code.

## Core Value

Produce trustworthy 2D airfoil coefficients and polars in a .NET-native library, especially for cases where XFoil is too fragile or fails to converge.

## Current State

- `v1.0 MVP` shipped on 2026-03-12.
- `v1.1 Fidelity` shipped on 2026-03-13.
- `v1.2 Visualization` shipped on 2026-03-14.
- Delivered 14 total phases, 53 plans, and 42 validated milestone requirements across the three shipped milestones.
- Current implementation is a CPU-first 2D external-aero stack with source-owned benchmark trust, paired blocking public-reference gates, opt-in field export, and sampled-grid review visualization surfaces on the shipped `.NET` host API.
- Current codebase is about 22.6k C# LOC across 191 C# source and test files.

## Requirements

### Validated

- [validated] Import SELIG airfoils and SELIG-defined multi-element section geometries - v1.0
- [validated] Generate in-process 2D external-flow meshes with wall-layer, wake, and gap handling - v1.0
- [validated] Solve steady low-Mach 2D flows with standard `k-omega` and SST `k-omega` - v1.0
- [validated] Accept medium, speed, and angle of attack as typed case inputs with explicit preflight diagnostics - v1.0
- [validated] Return `Lift`, `Drag`, `Cx`, `Cy`, reference area, `Cp`, and runtime evidence through an async C# API - v1.0
- [validated] Run fixed-speed AoA sweeps and return retained-point polar data - v1.0
- [validated] Promote one single-element and one multi-element public-reference benchmark lane to paired `Blocking` gates - v1.1
- [validated] Require matching current `Ready` convergence evidence before any benchmark can claim `Blocking` authority - v1.1
- [validated] Preserve the shipped async host API while benchmark fidelity and stability work lands underneath it - v1.1
- [validated] Export canonical cell-centered flow fields and grouped surface data for solved cases - v1.2
- [validated] Write stable `VTK` and `CSV` post-processing artifacts from the shipped solve state - v1.2
- [validated] Generate ordinary-case and promoted-benchmark review visualization bundles on one shared sampled-grid core - v1.2
- [validated] Keep field export and visualization explicitly opt-in so `RunSingleAsync(...)` stays lean - v1.2

### Active

- [ ] Raise visualization fidelity beyond sampled-grid SVG heatmaps to contour-grade engineering review outputs
- [ ] Expand the credible public-reference benchmark corpus beyond the current promoted pair
- [ ] Improve throughput through restart reuse, caching, and later GPU execution
- [ ] Explore broader model fidelity such as transition, extra turbulence models, or unsteady 2D where steady RANS remains insufficient

### Out of Scope

- 3D CFD - the current product remains intentionally focused on 2D section aerodynamics
- GUI or standalone desktop tooling - the product is a library for an existing host application
- Full OpenFOAM runtime dependency - selective reuse is acceptable, but the shipped library must stay lightweight to embed

## Context

v1.0 proved the library-first 2D solver direction. v1.1 then proved the trust model: benchmark governance, convergence evidence, public-reference promotion, and blocking-gate stability can all live on the shipped `.NET` surface without turning the product into a heavyweight external toolchain. v1.2 extended that same additive contract posture into field export and visualization by shipping canonical export snapshots, stable file writers, benchmark-aligned visualization packaging, and explicit opt-in host APIs.

The next milestones are no longer about whether the basic solver, benchmark architecture, or first export surfaces work. They are about raising visualization fidelity beyond coarse review heatmaps, broadening benchmark coverage carefully, improving throughput, and exploring deeper model fidelity while preserving the typed host-facing contract that now spans runtime solving, trust evidence, and opt-in export/visualization.

## Constraints

- **Runtime integration**: Remain a cleanly embeddable `.NET 10` library for the existing aviation application
- **Geometry contract**: Keep SELIG and explicit multi-element section handling as the primary import path
- **Numerical scope**: Stay focused on 2D external aerodynamics unless a future milestone explicitly changes scope
- **Trust model**: Favor explicit status, evidence, and validation surfaces over optimistic but ambiguous outputs
- **Dependency posture**: Avoid heavy operational/runtime dependency chains that undermine embeddability

## Key Decisions

| Decision | Rationale | Outcome |
|----------|-----------|---------|
| Build a library-first `.NET` API instead of a standalone CFD tool | The solver must run inside an existing aviation application | Good |
| Use SELIG as the initial geometry format | It matches the target airfoil and spline input workflow | Good |
| Support multi-element 2D geometries in v1 | Several isolated regions are part of the first intended workload | Good |
| Preserve explicit physical-chord and reference-area conventions across geometry, meshing, and results | Downstream phases need one stable normalization contract | Good |
| Use deterministic in-process cartesian cut-cell meshing | External meshing tools would undermine the embeddable product goal | Good |
| Keep turbulence model selection explicit in the public API | Host callers should never rely on hidden solver defaults | Good |
| Separate `SingleRunOutcome` from `SingleRunResult` | Non-success runs need honest evidence and status without fabricated coefficients | Good |
| Preserve completed sweep points and request-order records | Robust batch behavior matters more than thin abort-only semantics | Good |
| Keep public-reference validation cases `ReportOnly` until solver fidelity improves | Trust signaling must stay honest even when the solver still drifts | Good |
| Promote only a tiny paired blocking benchmark program in v1.1 | Trust should start from a small credible subset instead of a shallow broad gate | Good |
| Treat convergence evidence as a separate prerequisite contract | Promotion authority should be blocked by stale or inconclusive readiness evidence | Good |
| Give promoted gates their own failure-evidence and stability surface | Regression protection should be explicit and reviewable, not implied by generic benchmark runs | Good |
| Keep field export and visualization opt-in instead of widening `RunSingleAsync(...)` | New artifact surfaces should not bloat the default runtime contract | Good |
| Derive visualization from the canonical export snapshot rather than a second solver-state projection path | One truthful field/source contract is easier to verify and reuse | Good |
| Keep ordinary and benchmark visualization on one shared sampled-grid and artifact core | Packaging differences should not fork the underlying review pipeline | Good |
| Be explicit that shipped SVG heatmaps are review-grade, not contour-grade | Output quality limits should be encoded honestly in API and documentation surfaces | Good |

## Next Milestone Goals

- Raise visualization fidelity beyond coarse sampled-grid SVG heatmaps while preserving the shipped export/host contracts
- Expand the credible public-reference benchmark corpus without weakening the blocking-gate bar already established in v1.1
- Improve throughput through restart reuse, caching, and later GPU-friendly architecture work while keeping the embedded `.NET` library posture

## Milestone Archives

- [v1.0 roadmap](/D:/Agents/CustomFoilSolver/.planning/milestones/v1.0-ROADMAP.md)
- [v1.0 requirements](/D:/Agents/CustomFoilSolver/.planning/milestones/v1.0-REQUIREMENTS.md)
- [v1.1 roadmap](/D:/Agents/CustomFoilSolver/.planning/milestones/v1.1-ROADMAP.md)
- [v1.1 requirements](/D:/Agents/CustomFoilSolver/.planning/milestones/v1.1-REQUIREMENTS.md)
- [v1.2 roadmap](/D:/Agents/CustomFoilSolver/.planning/milestones/v1.2-ROADMAP.md)
- [v1.2 requirements](/D:/Agents/CustomFoilSolver/.planning/milestones/v1.2-REQUIREMENTS.md)

---
*Last updated: 2026-03-14 after v1.2 milestone completion*
