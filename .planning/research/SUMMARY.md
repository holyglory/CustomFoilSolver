# Project Research Summary

**Project:** CustomFoilSolver
**Domain:** 2D airfoil CFD mesher and solver library for C#/.NET
**Researched:** 2026-03-10
**Confidence:** MEDIUM

## Executive Summary

This product should be built as an airfoil-first, in-process `.NET 10` library rather than as a thin wrapper around a general-purpose CFD suite. The research consistently points toward a custom 2D hybrid-mesh plus cell-centered finite-volume RANS architecture, with geometry normalization, aerodynamic mesh quality, and verification discipline treated as first-class parts of the product instead of implementation details.

The strongest recommendation is to stay narrow and opinionated in v1: own the SELIG-to-mesh-to-solution pipeline, support single- and multi-element sections, implement standard `k-omega` and `SST k-omega` against NASA TMR definitions, and return coefficients, `Cp`, convergence status, and polar outputs through a clean async `.NET` API. This keeps the product aligned with the stated goal of replacing fragile `XFOIL` workflows without inheriting the operational weight of `OpenFOAM`.

The main risks are also clear. The project can fail even with working numerics if geometry normalization corrupts topology, if the mesh is merely valid instead of aerodynamically credible, if convergence is judged by residuals alone, or if the API hides provenance and solver quality state. The roadmap should therefore build verification and diagnostics alongside the solver, not after it.

## Key Findings

### Recommended Stack

The recommended stack is a custom CPU-first `.NET 10` / `C# 14` library with a hybrid 2D mesher, a structure-of-arrays finite-volume steady RANS core, and narrowly scoped helper packages for geometry hygiene, preprocessing, data export, benchmarking, and optional future GPU work. The strongest evidence supports staying in-process and avoiding an embedded `OpenFOAM` or `Gmsh` runtime dependency.

**Core technologies:**
- `.NET 10`: runtime and packaging base for a high-performance embeddable library
- Custom hybrid 2D mesher: boundary-layer quad collars plus constrained Delaunay outer fill for airfoil-quality viscous meshes
- Custom cell-centered finite-volume RANS core: best fit for arbitrary 2D airfoils, multi-element sections, and future backend portability
- `NetTopologySuite 2.6.0`: geometry validation and topology cleanup for SELIG and multi-body import
- `ILGPU 1.5.3` behind an optional backend seam: future GPU path after CPU validation

### Expected Features

The table-stakes feature set is very close to your original statement, but the research adds two requirements that matter just as much as lift and drag: convergence reporting and trustworthy diagnostics. A solver that returns coefficients without quality state is treated as untrustworthy in this domain.

**Must have (table stakes):**
- Geometry import and normalization for SELIG-defined single- and multi-element sections
- Automated 2D airfoil-aware meshing with wake and boundary-layer handling
- Steady viscous solve with operating-condition inputs and `k-omega` / `SST k-omega`
- Integral outputs plus `Cp` and convergence metadata
- Angle-of-attack sweeps and polar generation
- Multi-element support as a first-class workflow

**Should have (competitive):**
- One-call geometry-to-polar workflow
- Better separated-flow robustness than panel-method tools
- Warm-started sweep reuse with per-angle quality status
- Benchmark-backed credibility against NASA-style cases

**Defer (v2+):**
- Unsteady `URANS` / `LES` / `DES`
- General-purpose CFD scope expansion
- GPU execution as a first-release requirement

### Architecture Approach

The recommended architecture is a layered airfoil-analysis library: immutable case definitions feed geometry preparation, geometry feeds a dedicated 2D meshing pipeline, the resulting mesh feeds a shared finite-volume numerical core, turbulence and low-Mach behavior sit in a physics layer, and async sweep orchestration plus diagnostics stay outside the hot solver kernels. This architecture matches both the product goal and the dependency order implied by the research.

**Major components:**
1. Geometry ingestion and normalization - converts raw SELIG input into canonical tagged bodies
2. Meshing pipeline - generates aerodynamic-quality layered and wake-aware 2D meshes
3. Numerical core - owns topology, fields, gradients, fluxes, and steady nonlinear control
4. Physics layer - supplies laminar, standard `k-omega`, and `SST k-omega` model behavior
5. Execution and API layer - runs async cases and sweeps, exposes diagnostics, and returns typed results

### Critical Pitfalls

1. **Geometry normalization drift** - preserve topology, tags, and reference quantities before meshing
2. **Aerodynamically non-credible meshes** - validate wake, trailing-edge, farfield, and gap refinement, not just geometric validity
3. **Residual-only convergence** - require force stabilization and explicit terminal-state classification
4. **Weak verification ladder** - validate against canonical cases before trusting benchmark polar matches
5. **API outputs without provenance** - return conventions, convergence state, and warnings with coefficients

## Implications for Roadmap

Based on research, suggested phase structure:

### Phase 1: Geometry Foundations and Domain Conventions
**Rationale:** Every later subsystem depends on canonical geometry, stable reference quantities, and explicit coefficient conventions.
**Delivers:** SELIG parsing, multi-body topology handling, normalization rules, reference geometry conventions, and early fixtures.
**Addresses:** Geometry import, multi-element support, trustworthy coefficient conventions.
**Avoids:** Geometry normalization drift and ambiguous API semantics.

### Phase 2: Airfoil-Aware Meshing
**Rationale:** Solver credibility depends on mesh quality more than on API polish.
**Delivers:** Surface discretization, boundary-layer collar generation, outer-field triangulation, wake refinement, and mesh-quality reporting.
**Uses:** Hybrid meshing recommendations from STACK.md.
**Implements:** Meshing pipeline and mesh-quality artifacts.

### Phase 3: Core Flow Solver and Low-Mach Numerics
**Rationale:** A stable baseline solver must exist before turbulence, sweeps, or integration polish.
**Delivers:** Mesh topology store, field storage, finite-volume residual assembly, boundary conditions, convergence classification, and low-Mach-capable steady solve.
**Uses:** Structure-of-arrays numerics and custom sparse/iterative solver path.
**Implements:** Numerical core and baseline physics plumbing.

### Phase 4: Turbulence Models and Near-Wall Treatment
**Rationale:** Standard `k-omega` and `SST k-omega` are central to the product promise and depend on stable solver foundations.
**Delivers:** Exact-form `k-omega` and `SST k-omega`, wall-distance handling, y+ diagnostics, and turbulence validation hooks.
**Implements:** Physics layer extensions and near-wall correctness.

### Phase 5: Verification Harness and Regression Baselines
**Rationale:** Without a verification ladder, the solver will be tuned blind.
**Delivers:** Canonical benchmark fixtures, nested mesh families, coefficient and `Cp` regression checks, and automated acceptance thresholds.
**Addresses:** Benchmark credibility and solver trust.
**Avoids:** Cherry-picked validation and hidden mesh bias.

### Phase 6: Validation Envelope and Result Credibility
**Rationale:** v1 needs a known-valid operating envelope, not just implemented equations.
**Delivers:** NASA/UIUC-backed validation cases, acceptable error bands, model-limit documentation, and warnings for out-of-envelope usage.
**Implements:** User-facing trust model for results.

### Phase 7: Public API, Diagnostics, and Host Integration
**Rationale:** The core product is a `.NET` library, so the API contract must carry solver provenance instead of only scalar outputs.
**Delivers:** Async `RunAsync` surface, typed result objects, progress/cancellation, convergence metadata, and host-friendly diagnostics.
**Implements:** API and execution layer.

### Phase 8: Polar Sweeps, Warm Starts, and Performance Groundwork
**Rationale:** Sweeps are a primary user workflow, but they multiply failure modes and should build on a trusted single-case engine.
**Delivers:** Warm-started AoA sweeps, per-angle result persistence, cold-start spot checks, path-dependence detection, and early performance profiling.
**Implements:** Sweep orchestration and reuse strategy.

### Phase Ordering Rationale

- Geometry and conventions come first because bad input semantics poison meshing, forces, and API outputs.
- Meshing precedes advanced physics because aerodynamic mesh quality is a prerequisite for believable coefficients.
- The baseline numerical core must exist before turbulence and validation can be meaningful.
- Verification and validation are separate on purpose: first prove the math and numerics behave, then prove the product is credible on reference airfoil cases.
- API polish and sweep automation come after solver trust, because otherwise they only make unverified results easier to consume.

### Research Flags

Phases likely needing deeper research during planning:
- **Phase 3:** Low-Mach compressible numerics, flux/preconditioning choice, and convergence-control strategy
- **Phase 4:** Wall-distance implementation, y+ policy, and exact turbulence-model treatment
- **Phase 6:** Selection of the initial validation matrix and acceptable benchmark tolerances
- **Phase 8:** Warm-start policy, hysteresis/path-dependence detection, and sweep failure recovery

Phases with standard patterns:
- **Phase 1:** Geometry ingestion and coefficient conventions are domain-specific but structurally straightforward
- **Phase 7:** Async .NET API integration, cancellation, and typed result contracts follow well-known platform patterns

## Confidence Assessment

| Area | Confidence | Notes |
|------|------------|-------|
| Stack | MEDIUM | Current platform and package data are strong, but solver/mesher choices remain design recommendations rather than off-the-shelf standards |
| Features | MEDIUM | Strong agreement across domain tools and product expectations, but some prioritization is still project-specific |
| Architecture | MEDIUM | Well-supported by CFD practice and .NET constraints, though build details will need phase-level decisions |
| Pitfalls | HIGH | The warning set is consistent across NASA/SU2/OpenFOAM guidance and matches the product risks closely |

**Overall confidence:** MEDIUM

### Gaps to Address

- Low-Mach formulation choice still needs phase-level confirmation before implementation hardens
- The first validation set should be narrowed to a concrete single-element and multi-element benchmark matrix during planning
- The exact public result schema should be designed early enough to encode provenance, warnings, and coefficient conventions without rework

## Sources

### Primary (HIGH confidence)
- Microsoft Learn and .NET support policy - current `.NET 10` runtime and compatibility posture
- NASA / TMBWG Turbulence Modeling Resource - turbulence-model definitions and validation cases
- NuGet package pages for `NetTopologySuite`, `MathNet.Numerics`, `CsvHelper`, `BenchmarkDotNet`, `ILGPU`, and `HDF.PInvoke`

### Secondary (MEDIUM confidence)
- SU2 theory and solver documentation - modern open CFD architecture and numerics patterns
- OpenFOAM force and turbulence documentation - expected outputs and turbulence feature conventions
- UIUC airfoil database - geometry-ingestion corpus and practical SELIG input source
- Gmsh and Triangle references - mesh-generation guidance and triangulation foundations

---
*Research completed: 2026-03-10*
*Ready for roadmap: yes*
