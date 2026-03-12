# Roadmap: CustomFoilSolver

## Overview

CustomFoilSolver will be built as an airfoil-first .NET library in seven phases. The sequence follows the technical dependency chain surfaced by research: first make geometry and conventions trustworthy, then generate aerodynamic meshes, then stand up the steady low-Mach solver core, then add production turbulence models and outputs, then lock in validation and result trust, then expose the host-facing API, and only then turn the engine into a robust polar-sweep workflow.

## Phases

- [x] **Phase 1: Geometry Foundations** - Import and normalize single- and multi-element SELIG geometries with stable reference conventions.
- [x] **Phase 2: Airfoil-Aware Meshing** - Generate repeatable 2D external-flow meshes with boundary-layer and wake treatment.
- [x] **Phase 3: Core Flow Setup and Low-Mach Numerics** - Build the case model, operating-condition handling, and steady low-Mach solver foundation.
- [x] **Phase 4: Turbulence Solvers and Single-Case Outputs** - Add standard k-omega, SST k-omega, and production single-run result extraction.
- [x] **Phase 5: Validation and Result Trust** - Add convergence credibility, provenance, and benchmark-backed result confidence.
- [x] **Phase 6: .NET Library API and Async Integration** - Expose the solver cleanly inside a .NET 10 host with cancellation and typed results.
- [x] **Phase 7: Polar Sweeps and Robust Batch Execution** - Turn single-case execution into a reliable angle-sweep and polar workflow.

## Phase Details

### Phase 1: Geometry Foundations
**Goal**: Deliver canonical single- and multi-element geometry ingestion with explicit aerodynamic conventions.
**Depends on**: Nothing (first phase)
**Requirements**: GEOM-01, GEOM-02, GEOM-03, GEOM-04
**Success Criteria** (what must be TRUE):
1. User can import both single-airfoil and multi-element SELIG geometries without losing element identity.
2. Invalid or unsafe geometries are rejected with actionable validation errors instead of silently producing bad topology.
3. Imported cases expose stable chord and reference-area conventions that later phases can reuse without reinterpretation.
**Plans**: 7 plans

Plans:
- [x] 01-01-PLAN.md - Stand up the geometry solution, project skeleton, and interface-first import contracts.
- [x] 01-02-PLAN.md - Implement the hand-rolled SELIG parser and canonical accepted-import flow.
- [x] 01-03-PLAN.md - Define the structured diagnostics contract and mixed tolerance policy.
- [x] 01-04-PLAN.md - Add topology-safe validation, importer integration, and invalid-geometry rejection coverage.
- [x] 01-05-PLAN.md - Freeze reference chord and area conventions and build the Phase 1 geometry regression corpus.
- [x] 01-06-PLAN.md - Correct multi-element canonicalization so one section transform preserves physical spacing and local body chords.
- [x] 01-07-PLAN.md - Enforce mixed-tolerance duplicate-point cleanup and normalization diagnostics in the import path.

### Phase 2: Airfoil-Aware Meshing
**Goal**: Generate solver-ready 2D meshes for single- and multi-element sections without external tools.
**Depends on**: Phase 1
**Requirements**: MESH-01, MESH-02, MESH-03, MESH-04
**Success Criteria** (what must be TRUE):
1. User can generate an automatic 2D external-flow mesh from an imported geometry inside the library.
2. Meshes include boundary-layer treatment, wake refinement, and gap handling suitable for k-omega and SST runs.
3. Mesh-quality diagnostics identify whether a case is suitable for solving before the solver is trusted.
**Plans**: 7 plans

Plans:
- [x] 02-01-PLAN.md - Stand up the meshing workspace and freeze the host-facing meshing contracts.
- [x] 02-02-PLAN.md - Build deterministic surface discretization and all-body boundary-layer collar planning.
- [x] 02-03-PLAN.md - Define the deterministic sizing field, far-field domain, and explicit wake plus gap rules.
- [x] 02-04-PLAN.md - Implement the core cartesian background grid, cut-cell clipping, and single-element mesher.
- [x] 02-05-PLAN.md - Extend the mesher for wake-aware and gap-aware multi-element generation.
- [x] 02-06-PLAN.md - Add typed mesh diagnostics, quality evaluation, and acceptance gating.
- [x] 02-07-PLAN.md - Freeze Phase 2 behavior with a meshing regression corpus and conventions note.

### Phase 3: Core Flow Setup and Low-Mach Numerics
**Goal**: Stand up the case model, operating-condition inputs, and steady low-Mach-capable finite-volume solver foundation.
**Depends on**: Phase 2
**Requirements**: FLOW-01, FLOW-02, FLOW-03, FLOW-04
**Success Criteria** (what must be TRUE):
1. User can define medium properties, speed, and angle of attack as first-class case inputs.
2. The solver can execute a steady low-Mach baseline case on the generated mesh using the documented v1 flow model.
3. Core numerical loops, conservation checks, and restartable case state are stable enough to support turbulence-model work next.
**Plans**: 3 plans

Plans:
- [x] 03-01-PLAN.md - Build immutable case definitions and freestream-condition handling
- [x] 03-02-PLAN.md - Implement mesh topology storage, field storage, and baseline finite-volume operators
- [x] 03-03-PLAN.md - Add steady solve control, low-Mach numerics, and baseline convergence plumbing

### Phase 4: Turbulence Solvers and Single-Case Outputs
**Goal**: Deliver production single-case analysis with standard k-omega, SST k-omega, and aerodynamic outputs.
**Depends on**: Phase 3
**Requirements**: SOLV-01, SOLV-02, RESU-01, RESU-02, RESU-03, RESU-04
**Success Criteria** (what must be TRUE):
1. User can solve a case with either standard k-omega or SST k-omega.
2. User can retrieve lift, drag, Cx, Cy, reference area, and Cp for a completed single run.
3. Single-case results are repeatable on benchmark fixtures and suitable for deeper validation work.
**Plans**: 3 plans

Plans:
- [x] 04-01-PLAN.md - Add the explicit turbulence-run contract, wall-distance infrastructure, and wall-resolved standard k-omega path
- [x] 04-02-PLAN.md - Add SST k-omega and explicit shared model-selection plumbing on the common turbulence surface
- [x] 04-03-PLAN.md - Add aerodynamic result extraction, body-grouped Cp, and the shared single-run result contract

### Phase 5: Validation and Result Trust
**Goal**: Make solver outcomes trustworthy by classifying convergence, exposing provenance, and wiring in benchmark-backed checks.
**Depends on**: Phase 4
**Requirements**: SOLV-03, SOLV-04, RESU-05
**Success Criteria** (what must be TRUE):
1. Every run ends with an explicit terminal state such as converged, stalled, diverged, or iteration-limit reached.
2. Result objects include residual history, force-stabilization evidence, conventions, and operating-condition provenance.
3. Benchmark and regression checks can detect numerical drift before users consume misleading coefficients.
**Plans**: 5 plans

Plans:
- [x] 05-01-PLAN.md - Add explicit terminal-status classification, runtime trust evidence, and provenance plumbing
- [x] 05-02-PLAN.md - Build the source-backed benchmark corpus, validation harness, and drift gates
- [x] 05-03-PLAN.md - Wire invalid-state divergence through the live runtime solver path
- [x] 05-04-PLAN.md - Replace placeholder benchmark fixtures with traceable public references and real drift gates
- [x] 05-05-PLAN.md - Turn declared benchmark gates into true blocking automation

### Phase 6: .NET Library API and Async Integration
**Goal**: Expose the solver as a clean host-ready .NET library with async execution and cancellation.
**Depends on**: Phase 5
**Requirements**: API-01, API-02, API-03, API-04
**Success Criteria** (what must be TRUE):
1. User can run single-case solves and thin sweeps asynchronously from a .NET 10 application.
2. User can cancel long-running work without corrupting solver state.
3. User receives typed in-memory results without external case-directory management or command-line tooling.
**Plans**: 3 plans

Plans:
- [x] 06-01-PLAN.md - Create the host-facing facade project, single-case contract family, and orchestration backbone.
- [x] 06-02-PLAN.md - Thread honest cancellation through setup and solve seams, then freeze single-case progress and API conventions.
- [x] 06-03-PLAN.md - Add thin async polar sweep orchestration, finalize sweep contracts, and freeze safe setup reuse boundaries.

### Phase 7: Polar Sweeps and Robust Batch Execution
**Goal**: Deliver reliable angle-of-attack sweeps and polar construction on top of the trusted single-case engine.
**Depends on**: Phase 6
**Requirements**: SWEP-01, SWEP-02, SWEP-03
**Success Criteria** (what must be TRUE):
1. User can run a fixed-speed angle-of-attack sweep and receive a polar with per-angle outputs and statuses.
2. Completed sweep points are preserved even when one or more angles fail.
3. Warm-start and reuse strategies improve throughput without hiding path dependence or weak convergence.
**Plans**: 2 plans

Plans:
- [x] 07-01-PLAN.md - Build sweep orchestration, warm-start policy, and per-angle persistence
- [x] 07-02-PLAN.md - Add partial-failure handling, path-dependence checks, and polar result assembly

## Progress

**Execution Order:**
Phases execute in numeric order: 1 -> 2 -> 3 -> 4 -> 5 -> 6 -> 7

| Phase | Plans Complete | Status | Completed |
|-------|----------------|--------|-----------|
| 1. Geometry Foundations | 7/7 | Complete | 2026-03-10 |
| 2. Airfoil-Aware Meshing | 7/7 | Complete | 2026-03-10 |
| 3. Core Flow Setup and Low-Mach Numerics | 3/3 | Complete | 2026-03-10 |
| 4. Turbulence Solvers and Single-Case Outputs | 3/3 | Complete | 2026-03-11 |
| 5. Validation and Result Trust | 5/5 | Complete | 2026-03-11 |
| 6. .NET Library API and Async Integration | 3/3 | Complete | 2026-03-12 |
| 7. Polar Sweeps and Robust Batch Execution | 2/2 | Complete | 2026-03-12 |
