# CustomFoilSolver

## What This Is

CustomFoilSolver is a shipped C#/.NET 10 library for 2D CFD meshing and solving around airfoils and related section geometries. It is designed as a modern, embeddable alternative to XFoil for aviation workflows that need better convergence behavior and a much lighter integration footprint than OpenFOAM. The library accepts SELIG-defined shapes, runs asynchronously inside the host application, and returns typed aerodynamic results or full polar data directly to code.

## Core Value

Produce trustworthy 2D airfoil coefficients and polars in a .NET-native library, especially for cases where XFoil is too fragile or fails to converge.

## Current State

- `v1.0 MVP` shipped on 2026-03-12.
- Delivered 7 phases, 30 plans, and 28 validated v1 requirements.
- Current implementation is a CPU-first 2D external-aero stack with geometry import, in-process meshing, steady low-Mach RANS, trusted single-run outputs, async host APIs, and retained-point polar sweeps.
- Current codebase is about 14.3k C# LOC across 128 source and test files.

## Current Milestone: v1.1 Fidelity

**Goal:** Turn solver trust from report-only validation into benchmark-backed credibility that can start blocking regressions.

**Target features:**
- Promote at least a subset of public-reference benchmark cases from `ReportOnly` to true blocking gates.
- Improve solver-model and numerical fidelity where current drift still prevents credible benchmark promotion.
- Tighten validation evidence and promotion criteria without destabilizing the shipped host-facing API.

## Requirements

### Validated

- [validated] Import SELIG airfoils and SELIG-defined multi-element section geometries - v1.0
- [validated] Generate in-process 2D external-flow meshes with wall-layer, wake, and gap handling - v1.0
- [validated] Solve steady low-Mach 2D flows with standard `k-omega` and SST `k-omega` - v1.0
- [validated] Accept medium, speed, and angle of attack as typed case inputs with explicit preflight diagnostics - v1.0
- [validated] Return `Lift`, `Drag`, `Cx`, `Cy`, reference area, `Cp`, and runtime evidence through an async C# API - v1.0
- [validated] Run fixed-speed AoA sweeps and return retained-point polar data - v1.0

### Active

- [ ] Promote at least one single-element and one multi-element public-reference benchmark lane from `ReportOnly` to blocking
- [ ] Reduce coefficient and pressure-distribution drift on the promoted benchmark corpus enough that blocking gates are credible
- [ ] Define and lock the validation criteria, evidence, and tolerance policy used to justify benchmark promotion
- [ ] Preserve the shipped async host API and typed runtime-result surface while solver fidelity work lands underneath it

### Out of Scope

- 3D CFD - the current product remains intentionally focused on 2D section aerodynamics
- GUI or standalone desktop tooling - the product is a library for an existing host application
- Full OpenFOAM runtime dependency - selective reuse is acceptable, but the shipped library must stay lightweight to embed

## Context

v1.0 proved the core product direction: a library-first, in-process, CPU-based 2D solver is viable and integrates cleanly into the intended aviation host workflow. The major remaining challenge is no longer basic feature coverage; it is increasing solver fidelity and throughput while preserving the typed, host-friendly API surface established in v1.0.

The current validation posture is honest: runtime results expose explicit terminal status and provenance, and public-reference benchmark lanes are traceable but still `ReportOnly` while the solver drifts against those references. That makes the next milestone primarily a quality-and-capability expansion effort rather than another greenfield architecture pass.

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

## Next Milestone Goals

- Promote a trustworthy blocking subset of the public-reference benchmark suite
- Improve the solver where current drift still undermines engineering trust on benchmark cases
- Leave broader physics, GPU, and export expansion for later milestones once benchmark credibility is stronger

---
*Last updated: 2026-03-12 after starting v1.1 milestone definition*
