# Feature Research

**Domain:** 2D airfoil CFD mesher and solver library
**Researched:** 2026-03-10
**Confidence:** MEDIUM

## Feature Landscape

### Table Stakes (Users Expect These)

Features users assume exist. Missing these = product feels incomplete.

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| Coordinate import and geometry normalization | Airfoil tools are expected to start from coordinate files, not a hand-built CFD case | LOW | Must accept SELIG-style coordinates, normalize chord/orientation, detect trailing-edge closure issues, and preserve multiple isolated bodies. |
| Automated 2D external-flow meshing | A library product only works if it owns the airfoil-aware mesh pipeline instead of pushing that burden to users | HIGH | Needs C-grid or equivalent wake-aware topology, boundary-layer spacing control, growth-rate limits, and farfield defaults suitable for coefficient work. |
| Steady 2D viscous solve with operating-condition inputs | Users expect Reynolds/Mach/AoA-driven external aerodynamics, not a single hard-coded case | HIGH | Scope should cover incompressible through low-Mach compressible operation, plus standard k-omega and SST k-omega turbulence models. |
| Surface and integral aerodynamic outputs | Airfoil analysis is judged by coefficients and pressure distributions, not raw field files alone | MEDIUM | Return Cl, Cd, Cm, Cx, Cy, reference-area handling, and Cp distributions from the same run. |
| Polar sweep automation | XFOIL and MSES both treat sweeps and polars as first-class workflows | MEDIUM | Must batch angle-of-attack runs, retain per-point convergence status, and support warm starts or restart chaining. |
| Convergence and run-quality reporting | A replacement for XFOIL has to explain when a result is trustworthy and when it is not | MEDIUM | Include residual history, force stabilization checks, iteration counts, and explicit non-converged or diverged states. |
| Multi-element section support | High-lift 2D work commonly includes flap/slat-style isolated bodies; this project also requires it from the start | HIGH | Requires region-aware geometry handling, gap-sensitive meshing, wake treatment for multiple bodies, and coefficient aggregation across elements. |

### Differentiators (Competitive Advantage)

Features that set the product apart. Not required, but valuable.

| Feature | Value Proposition | Complexity | Notes |
|---------|-------------------|------------|-------|
| One-call geometry-to-polar workflow | Closes the gap between XFOIL convenience and RANS-level credibility | HIGH | Accept coordinates and operating points, generate mesh internally, solve, and return coefficients or full polars without external case management. |
| Robust separated-flow and high-lift convergence behavior | The core product value is producing usable answers on cases where panel methods become fragile | HIGH | Needs staged initialization, conservative defaults, damping or continuation strategies, and failure reporting that is more informative than "did not converge." |
| Warm-started mesh and solution reuse across sweeps | Makes polar generation fast enough for embedded design loops and batch studies | MEDIUM | Reuse the same mesh where valid, step AoA intelligently, and carry forward prior solutions to reduce total solve time. |
| Benchmark-backed credibility pack | Trust matters as much as raw capability in engineering workflows | MEDIUM | Ship regression cases against NASA TMR single-airfoil and multielement references, with acceptable coefficient error bands and known-valid operating envelopes. |
| High-quality multielement automation | Differentiates the product from isolated-airfoil tools without inheriting the workflow burden of general-purpose CFD | HIGH | Auto-detect bodies and gaps, select appropriate wake treatment, and keep the API and output shape consistent between single- and multi-element cases. |

### Anti-Features (Commonly Requested, Often Problematic)

Features that seem good but create problems.

| Feature | Why Requested | Why Problematic | Alternative |
|---------|---------------|-----------------|-------------|
| Fully manual mesh control as the primary workflow | Power users often ask for every topology and spacing knob up front | Turns the library into a thin wrapper over CFD setup, hurts consistency, and slows polar throughput | Provide strong automatic meshing defaults with a small expert override surface for first-cell height, farfield size, and wake length |
| Unsteady LES, DES, or DNS in v1 | It sounds like the fastest route to "more accurate" airfoil answers | Explodes runtime, validation burden, and API complexity before steady 2D RANS is trustworthy | Finish steady 2D RANS, coefficients, and polars first; add targeted unsteady models only after validated demand |
| Coefficient-only output with no diagnostics | A minimal API is attractive to integrators | Encourages false trust when meshes are poor or the solve has not stabilized | Return coefficients together with convergence metadata and optional Cp traces by default |
| General-purpose CFD scope expansion | Users may request arbitrary 2D shapes, internal flows, or non-airfoil physics once a solver exists | Dilutes meshing and solver design away from airfoil-specific quality, benchmarkability, and sweep performance | Stay focused on external 2D section aerodynamics and extend within that envelope first |

## Feature Dependencies

```text
Geometry import and normalization
    -> requires -> Airfoil-aware 2D meshing
        -> requires -> Steady 2D solve
            -> requires -> Coefficient extraction
                -> requires -> Polar sweeps

Multi-element region handling
    -> requires -> Multi-element meshing
        -> requires -> Multi-element coefficient aggregation

Surface pressure and wall-shear reconstruction
    -> enhances -> Coefficient extraction
    -> enhances -> Cp output and convergence checks

Benchmark regression suite
    -> enhances -> Solver defaults
    -> enhances -> Trustworthy polar generation

General-purpose CFD scope
    -> conflicts with -> Airfoil-focused automation
```

### Dependency Notes

- **Geometry import and normalization requires airfoil-aware 2D meshing:** bad point ordering, trailing-edge defects, or inconsistent scaling will poison every later stage.
- **Airfoil-aware 2D meshing requires the steady 2D solve:** the solver can only be credible if the mesh honors wake topology, near-wall spacing, and farfield placement expected by the equations and turbulence model.
- **Steady 2D solve requires coefficient extraction:** the solver is only useful if it produces stable integrated forces and moments from the converged flow state.
- **Coefficient extraction requires polar sweeps:** once single-point coefficients are reliable, sweep orchestration is the natural product layer users expect for airfoil work.
- **Multi-element region handling requires multi-element meshing:** isolated bodies create topology, gap-resolution, and wake-placement problems that do not exist for a single closed contour.
- **Surface pressure and wall-shear reconstruction enhance coefficient extraction:** Cp and shear are the diagnostics that let users understand why a given Cl or Cd value moved.
- **Benchmark regression suite enhances trustworthy polar generation:** without reference cases, fast polars are just fast numbers.
- **General-purpose CFD scope conflicts with airfoil-focused automation:** the more arbitrary the domain becomes, the harder it is to keep meshing defaults and polar workflows opinionated and reliable.

## MVP Definition

### Launch With (v1)

Minimum viable product - what's needed to validate the concept.

- [ ] Coordinate import and normalization for single- and multi-element 2D sections - this is the irreducible input contract.
- [ ] Automated 2D boundary-layer mesh generation with airfoil and wake topology - without this, the library is not meaningfully easier than general-purpose CFD.
- [ ] Steady 2D solve with standard k-omega and SST k-omega, plus Reynolds/Mach/AoA inputs - this is the core physics promise.
- [ ] Cl, Cd, Cm, Cx, Cy, and Cp output with convergence metadata - minimum trustworthy result package.
- [ ] Warm-started angle-of-attack polar sweeps - this turns a point solver into a usable airfoil-analysis product.

### Add After Validation (v1.x)

Features to add once core is working.

- [ ] Mesh adaptation or local refinement heuristics - add when benchmark deltas show that static meshing leaves too much accuracy on the table.
- [ ] Multielement tuning controls - add when baseline multielement support is stable and users need tighter control over gaps, overlap resolution, or wake treatment.
- [ ] Parallel sweep scheduling and cache reuse - add when host workloads become throughput-bound rather than capability-bound.

### Future Consideration (v2+)

Features to defer until product-market fit is established.

- [ ] Unsteady URANS and dynamic-stall workflows - defer until steady predictions are trusted and a real demand signal exists.
- [ ] Adjoint or shape-optimization hooks - valuable later, but not necessary to validate a robust XFOIL replacement.
- [ ] GPU acceleration or alternative solver families - important for scale, but it should follow a validated CPU baseline and stable API contract.

## Feature Prioritization Matrix

| Feature | User Value | Implementation Cost | Priority |
|---------|------------|---------------------|----------|
| Coordinate import and normalization | HIGH | LOW | P1 |
| Automated 2D boundary-layer mesh generation | HIGH | HIGH | P1 |
| Steady k-omega and SST k-omega solve | HIGH | HIGH | P1 |
| Coefficients plus Cp output | HIGH | MEDIUM | P1 |
| Polar sweep automation | HIGH | MEDIUM | P1 |
| Multi-element section support | HIGH | HIGH | P1 |
| Convergence and run-quality reporting | HIGH | MEDIUM | P1 |
| Benchmark-backed regression cases | MEDIUM | MEDIUM | P2 |
| Mesh adaptation heuristics | MEDIUM | HIGH | P2 |
| Unsteady URANS workflows | LOW | HIGH | P3 |

**Priority key:**
- P1: Must have for launch
- P2: Should have, add when possible
- P3: Nice to have, future consideration

## Competitor Feature Analysis

| Feature | Competitor A | Competitor B | Our Approach |
|---------|--------------|--------------|--------------|
| Geometry-in to coefficient workflow | XFOIL reads airfoil coordinates directly and writes polar save files | SU2/OpenFOAM-class RANS tools typically start from a mesh plus case files | Accept section coordinates directly, build the mesh internally, and return coefficients in-memory |
| Polar generation | XFOIL supports multiple polars inside the airfoil workflow | MSES uses MPOLAR for parameter sweeps over the solved section | Make polar generation a first-class library API with warm starts and per-point quality status |
| Multi-element sections | XFOIL is centered on isolated airfoils | MSES explicitly supports single- and multi-element airfoils with dedicated preprocessing and grid tools | Keep multi-element geometry and meshing in the mainline product path, not as an expert-only branch |
| Turbulent separated-flow handling | XFOIL supports viscous analysis with limited separation capability | SU2/OpenFOAM-class tools provide RANS and SST-style turbulence models but at a much heavier workflow cost | Provide steady 2D RANS tuned for section analysis, with lighter meshing and orchestration than general-purpose CFD |

## Sources

- Project context: `D:/Agents/CustomFoilSolver/.planning/PROJECT.md`
- XFOIL official page: https://web.mit.edu/drela/Public/web/xfoil/
- MSES official overview: https://web.mit.edu/drela/Public/web/mses/
- SU2 turbulent NACA 0012 tutorial: https://su2code.github.io/tutorials/Inc_Turbulent_NACA0012/
- SU2 governing equations and turbulence overview: https://su2code.github.io/docs_v7/Theory/
- OpenFOAM `forceCoeffs` documentation: https://doc.openfoam.com/2306/tools/post-processing/function-objects/forces/forceCoeffs/
- OpenFOAM `kOmegaSST` documentation: https://doc.openfoam.com/2306/tools/processing/models/turbulence/ras/linear-evm/rtm/kOmegaSST/
- NASA Turbulence Modeling Resource NACA 0012 grids: https://turbmodels.larc.nasa.gov/naca0012numerics_grids.html
- NASA Turbulence Modeling Resource multielement grids: https://turbmodels.larc.nasa.gov/multielementverif_grids.html

---
*Feature research for: 2D airfoil CFD mesher and solver library*
*Researched: 2026-03-10*
