# Requirements: CustomFoilSolver

**Defined:** 2026-03-12
**Core Value:** Produce trustworthy 2D airfoil coefficients and polars in a .NET-native library, especially for cases where XFoil is too fragile or fails to converge.

## v1 Requirements

Requirements for milestone `v1.1 Fidelity`.

### Benchmark Promotion

- [ ] **BENC-01**: User can run a shipped public-reference benchmark case using the exact reference conditions and provenance defined by the validation corpus
- [ ] **BENC-02**: User can see whether a benchmark case is `ReportOnly` or `Blocking`, with explicit reason for that status
- [ ] **BENC-03**: User can review the per-metric pass/fail results and tolerances that determine benchmark status

### Convergence Evidence

- [ ] **CONV-01**: User can generate convergence evidence for benchmark quantities of interest across a defined grid family
- [ ] **CONV-02**: User can review discretization-uncertainty or convergence diagnostics for a candidate blocking benchmark case
- [ ] **CONV-03**: User cannot promote a benchmark case to `Blocking` when required convergence evidence is missing or inconclusive

### Solver Fidelity

- [ ] **FIDL-01**: User can rely on at least one single-element public-reference benchmark case that passes as a `Blocking` automated gate
- [ ] **FIDL-02**: User can rely on at least one multi-element public-reference benchmark case that passes as a `Blocking` automated gate
- [ ] **FIDL-03**: User can keep promoted benchmark gates stable under automated regression checks as solver changes land

## v2 Requirements

Deferred beyond milestone `v1.1`.

### Physics Expansion

- **PHYS-04**: User can choose from additional turbulence or transition models beyond the current standard `k-omega` and SST `k-omega`
- **PHYS-05**: User can run unsteady 2D analyses for cases where steady RANS fidelity remains insufficient

### Performance and Scale

- **PERF-04**: User can execute supported fidelity studies on GPU hardware
- **PERF-05**: User can accelerate repeated validation studies through persistent restart and cache reuse

### Interoperability

- **IO-03**: User can export richer field-level validation and comparison artifacts for external post-processing workflows

## Out of Scope

| Feature | Reason |
|---------|--------|
| Broad new-physics expansion in v1.1 | This milestone is intentionally tight on trust and benchmark promotion |
| Promoting the entire benchmark corpus at once | Would encourage shallow or weak gates instead of a small credible blocking subset |
| GPU execution in v1.1 | Important later, but not part of the tight fidelity release |
| Major host API redesign | The milestone goal is better trust on the shipped surface, not a new orchestration model |

## Traceability

Which phases cover which requirements. Updated during roadmap creation.

| Requirement | Phase | Status |
|-------------|-------|--------|
| BENC-01 | Phase TBD | Pending |
| BENC-02 | Phase TBD | Pending |
| BENC-03 | Phase TBD | Pending |
| CONV-01 | Phase TBD | Pending |
| CONV-02 | Phase TBD | Pending |
| CONV-03 | Phase TBD | Pending |
| FIDL-01 | Phase TBD | Pending |
| FIDL-02 | Phase TBD | Pending |
| FIDL-03 | Phase TBD | Pending |

**Coverage:**
- v1 requirements: 9 total
- Mapped to phases: 0
- Unmapped: 9

---
*Requirements defined: 2026-03-12*
*Last updated: 2026-03-12 after initial milestone definition*
