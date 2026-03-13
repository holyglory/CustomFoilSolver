# CustomFoilSolver

## What This Is

CustomFoilSolver is a shipped C#/.NET 10 library for 2D CFD meshing and solving around airfoils and related section geometries. It is designed as a modern, embeddable alternative to XFoil for aviation workflows that need better convergence behavior and a much lighter integration footprint than OpenFOAM. The library accepts SELIG-defined shapes, runs asynchronously inside the host application, and returns typed aerodynamic results or full polar data directly to code.

## Core Value

Produce trustworthy 2D airfoil coefficients and polars in a .NET-native library, especially for cases where XFoil is too fragile or fails to converge.

## Current State

- `v1.0 MVP` shipped on 2026-03-12.
- `v1.1 Fidelity` shipped on 2026-03-13.
- Delivered 11 total phases, 44 plans, and 37 validated milestone requirements across the two shipped milestones.
- Current implementation is a CPU-first 2D external-aero stack with source-owned benchmark contracts, convergence studies, paired blocking public-reference gates, and dedicated blocking-gate stability evidence.
- Current codebase is about 19.8k C# LOC across 162 C# source and test files.
- Next milestone focus: richer field-level visualization and export without destabilizing the shipped host-facing solver contract.

## Requirements

### Validated

- [validated] Import SELIG airfoils and SELIG-defined multi-element section geometries - v1.0
- [validated] Generate in-process 2D external-flow meshes with wall-layer, wake, and gap handling - v1.0
- [validated] Solve steady low-Mach 2D flows with standard `k-omega` and SST `k-omega` - v1.0
- [validated] Accept medium, speed, and angle of attack as typed case inputs with explicit preflight diagnostics - v1.0
- [validated] Return `Lift`, `Drag`, `Cx`, `Cy`, reference area, `Cp`, and runtime evidence through an async C# API - v1.0
- [validated] Run fixed-speed AoA sweeps and return retained-point polar data - v1.0

### Validated

- [validated] Promote one single-element and one multi-element public-reference benchmark lane to paired `Blocking` gates - v1.1
- [validated] Require matching current `Ready` convergence evidence before any benchmark can claim `Blocking` authority - v1.1
- [validated] Preserve the shipped async host API while benchmark fidelity and stability work lands underneath it - v1.1

### Active

- [ ] Export richer field-level artifacts for post-processing and visualization
- [ ] Expand the credible public-reference benchmark corpus beyond the current promoted pair
- [ ] Improve throughput through restart reuse, caching, and later GPU execution
- [ ] Explore broader model fidelity such as transition, extra turbulence models, or unsteady 2D where steady RANS remains insufficient

### Out of Scope

- 3D CFD - the current product remains intentionally focused on 2D section aerodynamics
- GUI or standalone desktop tooling - the product is a library for an existing host application
- Full OpenFOAM runtime dependency - selective reuse is acceptable, but the shipped library must stay lightweight to embed

## Context

v1.0 proved the library-first 2D solver direction. v1.1 then proved the trust model: benchmark governance, convergence evidence, public-reference promotion, and blocking-gate stability can all live on the shipped `.NET` surface without turning the product into a heavyweight external toolchain.

The next milestones are no longer about whether the basic solver or benchmark architecture works. They are about deepening fidelity, broadening benchmark coverage carefully, improving throughput, and eventually exposing richer field outputs while preserving the typed host-facing contract that now spans both runtime solving and benchmark trust.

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

## Next Milestone Goals

- Add opt-in cell-centered field export and stable post-processing formats for solved cases
- Add validation-oriented field and surface-review artifacts without bloating the default solve contract
- Keep benchmark expansion, broader physics, and GPU work deferred while the visualization surface settles

## Milestone Archives

- [v1.0 roadmap](/D:/Agents/CustomFoilSolver/.planning/milestones/v1.0-ROADMAP.md)
- [v1.0 requirements](/D:/Agents/CustomFoilSolver/.planning/milestones/v1.0-REQUIREMENTS.md)
- [v1.1 roadmap](/D:/Agents/CustomFoilSolver/.planning/milestones/v1.1-ROADMAP.md)
- [v1.1 requirements](/D:/Agents/CustomFoilSolver/.planning/milestones/v1.1-REQUIREMENTS.md)

---
*Last updated: 2026-03-14 after starting v1.2 milestone definition*
