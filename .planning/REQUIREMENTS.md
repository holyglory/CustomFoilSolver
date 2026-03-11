# Requirements: CustomFoilSolver

**Defined:** 2026-03-10
**Core Value:** Produce trustworthy 2D airfoil coefficients and polars in a .NET-native library, especially for cases where XFoil is too fragile or fails to converge.

## v1 Requirements

### Geometry

- [x] **GEOM-01**: User can load a single airfoil from SELIG coordinate format
- [x] **GEOM-02**: User can load a multi-element 2D section composed of several isolated SELIG-defined loops
- [x] **GEOM-03**: User receives validation errors when input geometry is degenerate, self-intersecting, or cannot be normalized safely
- [x] **GEOM-04**: User receives consistent reference geometry metadata for each imported section, including chord and reference area conventions

### Meshing

- [x] **MESH-01**: User can generate an automatic 2D external-flow mesh for an imported section without using an external meshing tool
- [x] **MESH-02**: User can generate meshes with boundary-layer resolution suitable for wall-resolved standard k-omega and SST k-omega runs
- [x] **MESH-03**: User can generate meshes that preserve separate bodies, narrow gaps, and wake refinement for multi-element sections
- [x] **MESH-04**: User can inspect mesh-quality diagnostics for a generated case before or after solving

### Flow Conditions

- [x] **FLOW-01**: User can define the working medium either from a preset or explicit fluid properties
- [x] **FLOW-02**: User can set freestream speed for a case
- [x] **FLOW-03**: User can set angle of attack for a case
- [x] **FLOW-04**: User can run low-Mach compressible cases within the documented v1 operating envelope

### Solver

- [x] **SOLV-01**: User can run a steady 2D RANS solve using the standard k-omega turbulence model
- [x] **SOLV-02**: User can run a steady 2D RANS solve using the SST k-omega turbulence model
- [ ] **SOLV-03**: User receives explicit solve status for each run, including converged, stalled, diverged, or iteration-limit reached
- [ ] **SOLV-04**: User can retrieve solver diagnostics that include residual history and force-stabilization evidence for a run

### Results

- [x] **RESU-01**: User can retrieve lift and drag for a completed case
- [x] **RESU-02**: User can retrieve Cx and Cy for a completed case
- [x] **RESU-03**: User can retrieve the reference area used for the reported coefficients
- [x] **RESU-04**: User can retrieve surface pressure coefficient data for a completed case
- [ ] **RESU-05**: User receives result metadata that makes the coefficient axis conventions and operating conditions unambiguous

### Sweeps

- [ ] **SWEP-01**: User can run an angle-of-attack sweep at a fixed speed and working medium
- [ ] **SWEP-02**: User can receive a polar containing per-angle aerodynamic coefficients and solve status
- [ ] **SWEP-03**: User can keep completed sweep points even when one or more angles fail to converge

### API

- [ ] **API-01**: User can launch a single-case solve asynchronously from a .NET 10 application
- [ ] **API-02**: User can launch a polar sweep asynchronously from a .NET 10 application
- [ ] **API-03**: User can cancel an in-flight solve or sweep
- [ ] **API-04**: User can consume typed in-memory results without managing external case directories or command-line tools

## v2 Requirements

### Physics Expansion

- **PHYS-01**: User can choose from additional turbulence models beyond standard k-omega and SST k-omega
- **PHYS-02**: User can run unsteady 2D analyses for regimes where steady RANS is not credible
- **PHYS-03**: User can run analyses outside the initial low-Mach operating envelope

### Performance and Scale

- **PERF-01**: User can execute supported solvers on GPU hardware
- **PERF-02**: User can run larger batch studies with persistent restart and cache reuse controls
- **PERF-03**: User can use adaptive mesh refinement to improve accuracy automatically

### Interoperability

- **IO-01**: User can export full-field results and restart data in richer interchange formats
- **IO-02**: User can interoperate with external CFD ecosystems without making them a runtime dependency

## Out of Scope

| Feature | Reason |
|---------|--------|
| 3D CFD | Initial product is intentionally limited to 2D section aerodynamics |
| GUI or standalone desktop application | First deliverable is a library for an existing .NET host application |
| GPU execution in v1 | Important later, but not necessary before the CPU solver is validated |
| Unsteady URANS, LES, or DNS in v1 | Adds major physics and validation complexity before the steady product is proven |
| General-purpose internal-flow or arbitrary-domain CFD | Would dilute the airfoil-focused meshing, validation, and API design |
| Full OpenFOAM runtime dependency | Conflicts with the requirement for a lightweight embeddable .NET library |

## Traceability

Which phases cover which requirements. Updated during roadmap creation.

| Requirement | Phase | Status |
|-------------|-------|--------|
| GEOM-01 | Phase 1 | Complete |
| GEOM-02 | Phase 1 | Complete |
| GEOM-03 | Phase 1 | Complete |
| GEOM-04 | Phase 1 | Complete |
| MESH-01 | Phase 2 | Complete |
| MESH-02 | Phase 2 | Complete |
| MESH-03 | Phase 2 | Complete |
| MESH-04 | Phase 2 | Complete |
| FLOW-01 | Phase 3 | Complete |
| FLOW-02 | Phase 3 | Complete |
| FLOW-03 | Phase 3 | Complete |
| FLOW-04 | Phase 3 | Complete |
| SOLV-01 | Phase 4 | Complete |
| SOLV-02 | Phase 4 | Complete |
| RESU-01 | Phase 4 | Complete |
| RESU-02 | Phase 4 | Complete |
| RESU-03 | Phase 4 | Complete |
| RESU-04 | Phase 4 | Complete |
| SOLV-03 | Phase 5 | Pending |
| SOLV-04 | Phase 5 | Pending |
| RESU-05 | Phase 5 | Pending |
| API-01 | Phase 6 | Pending |
| API-02 | Phase 6 | Pending |
| API-03 | Phase 6 | Pending |
| API-04 | Phase 6 | Pending |
| SWEP-01 | Phase 7 | Pending |
| SWEP-02 | Phase 7 | Pending |
| SWEP-03 | Phase 7 | Pending |

**Coverage:**
- v1 requirements: 28 total
- Mapped to phases: 28
- Unmapped: 0

---
*Requirements defined: 2026-03-10*
*Last updated: 2026-03-11 after 04-03 single-run outputs and Phase 4 verification closeout*
