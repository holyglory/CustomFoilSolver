# Requirements: CustomFoilSolver

**Defined:** 2026-03-14
**Core Value:** Produce trustworthy 2D airfoil coefficients and polars in a .NET-native library, especially for cases where XFoil is too fragile or fails to converge.

## v1 Requirements

Requirements for milestone `v1.2 Visualization`.

### Field Export

- [x] **VIS-01**: User can export cell-centered flow fields for a solved case, including at least velocity components, speed magnitude, pressure, `k`, and `omega`
- [x] **VIS-02**: User can write those fields to a stable post-processing format suitable for external visualization tools

### Surface And Review Artifacts

- [x] **VIS-03**: User can export surface-distribution artifacts such as `Cp` and wall-shear style data in a form suitable for plotting and review
- [x] **VIS-04**: User can generate shipped validation-oriented field artifacts for promoted benchmark cases without changing the existing async host solve contract

### Performance-Safe Integration

- [x] **VIS-05**: User can request visualization artifacts without forcing them into every standard solve result by default

## v2 Requirements

Deferred beyond milestone `v1.2`.

### Benchmark Expansion

- **BEXP-01**: User can rely on a broader credible public-reference benchmark corpus beyond the current promoted pair

### Performance and Scale

- **PERF-04**: User can execute supported fidelity studies on GPU hardware
- **PERF-05**: User can accelerate repeated validation studies through persistent restart and cache reuse

### Physics Expansion

- **PHYS-04**: User can choose from additional turbulence or transition models beyond the current standard `k-omega` and SST `k-omega`
- **PHYS-05**: User can run unsteady 2D analyses for cases where steady RANS fidelity remains insufficient

## Out of Scope

| Feature | Reason |
|---------|--------|
| Broad benchmark-corpus expansion in v1.2 | Visualization should land without reopening the gate-credibility scope |
| GPU execution in v1.2 | Important later, but not part of the field-export milestone |
| Full in-app plotting or GUI tooling | The product remains a library for an existing host application |
| 3D CFD | The product remains intentionally focused on 2D section aerodynamics |

## Traceability

| Requirement | Phase | Status |
|-------------|-------|--------|
| VIS-01 | Phase 12 | Complete |
| VIS-02 | Phase 12 | Complete |
| VIS-03 | Phase 13 | Complete |
| VIS-04 | Phase 13 | Complete |
| VIS-05 | Phase 14 | Complete |

**Coverage:**
- v1 requirements: 5 total
- Mapped to phases: 5
- Unmapped: 0

---
*Requirements defined: 2026-03-14*
