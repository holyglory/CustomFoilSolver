# CustomFoilSolver

## What This Is

CustomFoilSolver is a C#/.NET 10 library for 2D CFD meshing and solving around airfoils and related section geometries. It is being built for an aviation project that needs a modern, embeddable alternative to XFoil, with better convergence behavior and a much lighter integration footprint than OpenFOAM. The library should accept SELIG-defined shapes, run asynchronously inside the host application, and return coefficients or full polar data directly to code.

## Core Value

Produce trustworthy 2D airfoil coefficients and polars in a .NET-native library, especially for cases where XFoil is too fragile or fails to converge.

## Requirements

### Validated

(None yet - ship to validate)

### Active

- [ ] Import SELIG airfoils and SELIG-defined spline geometries, including multiple isolated regions for multi-element sections
- [ ] Generate a 2D CFD mesh suitable for external aerodynamic analysis of arbitrary airfoil-section shapes
- [ ] Solve steady 2D flows with standard k-omega and SST k-omega turbulence models
- [ ] Accept medium properties, flow speed, and angle of attack as boundary-condition inputs, with low-Mach compressible capability included in v1
- [ ] Return lift, drag, Cx, Cy, and reference area through an async C# API
- [ ] Run multi-angle sweeps and return polar data for a requested speed
- [ ] Keep the solver architecture extensible for additional solvers and future GPU execution

### Out of Scope

- 3D CFD - the initial product is strictly a 2D section solver
- GUI or standalone desktop tooling - the first product is a library consumed by an existing .NET application
- GPU acceleration in v1 - important later, but not required for the first usable release
- Full OpenFOAM-style dependency chain - selective reuse is acceptable, but the resulting solution must stay lightweight to embed

## Context

The immediate driver is that XFoil is too old and does not converge reliably enough for the target aviation workflows. OpenFOAM is seen as more capable, but too heavy as a direct dependency for a C# library that should integrate cleanly into an application. The target usage pattern is: load a SELIG-format profile or multi-element section, execute the solver as an async task inside a .NET 10 program, then consume a few scalar outputs or an entire polar without external case-management overhead.

The product needs to handle arbitrary 2D airfoil shapes, not just a fixed catalog of classic sections. Multi-element support matters from the start because several isolated regions are part of the expected geometry class. Success is defined by two things together: convergence robustness on cases where XFoil struggles, and benchmark credibility good enough that the results can be trusted in engineering workflows.

## Constraints

- **Runtime integration**: C# library targeting .NET 10 - it must embed cleanly inside the existing aviation application
- **Geometry input**: SELIG format is the first geometry contract - it matches the intended airfoil/spline input workflow
- **API shape**: Async task-based calls returning scalar coefficients or full polar datasets - the host application should consume results directly
- **Numerical scope**: 2D external aerodynamics only - the first roadmap must stay focused on airfoil-section analysis
- **Physics scope**: Standard k-omega and SST k-omega are first-class solvers - future solver expansion should not complicate the first release beyond usefulness
- **Extensibility**: Additional solvers and GPU support are planned - architecture should not paint the project into a CPU-only or single-solver corner
- **Dependency posture**: OpenFOAM reuse is allowed only if extracted pieces remain light and practical - importing heavyweight operational complexity defeats the purpose

## Key Decisions

| Decision | Rationale | Outcome |
|----------|-----------|---------|
| Build a library-first .NET API instead of a standalone CFD tool | The solver is meant to run inside an existing aviation application | - Pending |
| Use SELIG as the initial geometry format | It matches the expected airfoil and spline input workflow | - Pending |
| Support multi-element 2D geometries in v1 | Several isolated regions are part of the first intended workload | - Pending |
| Include both standard k-omega and SST k-omega in the first roadmap | These models are central to the target CFD scope | - Pending |
| Include low-Mach compressible capability in v1 | The intended medium support goes beyond a purely incompressible-only design | - Pending |
| Optimize first for robustness and engineering trustworthiness | Replacing XFoil only matters if the new tool converges more reliably and remains credible | - Pending |
| Permit selective OpenFOAM reuse but avoid full-framework adoption | Proven building blocks are useful, heavyweight integration is not | - Pending |

---
*Last updated: 2026-03-10 after initialization*
