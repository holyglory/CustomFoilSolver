# Stack Research

**Domain:** CFD solver fidelity and benchmark promotion for a shipped .NET airfoil-analysis library
**Researched:** 2026-03-12
**Confidence:** HIGH

## Recommended Stack

### Core Technologies

| Technology | Version | Purpose | Why Recommended |
|------------|---------|---------|-----------------|
| .NET | 10 | Keep numerics, validation, and host APIs in one runtime | The current architecture is already shipped and the research does not justify a runtime stack change for a tight fidelity milestone |
| Existing in-house numerics stack | current workspace baseline | Apply fidelity fixes in the actual production solver path | Benchmark promotion only matters if the real shipped solver improves, not an external comparison harness |
| Checked-in benchmark corpus and regression artifacts | current workspace baseline | Preserve traceable reference data, grids, conditions, and gates in Git | NASA TMR and HLPW both center open geometry/data/case definitions as the basis for reproducible community validation |

### Supporting Libraries

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| No new runtime library by default | n/a | Avoid milestone sprawl | Recommended unless a narrow numerical utility is clearly cheaper than a well-tested in-house implementation |
| Existing JSON/CSV/SVG artifact pipeline | current workspace baseline | Emit promotion evidence, drift margins, and convergence artifacts | Use for all benchmark-promotion reporting so fidelity work stays reviewable in Git and CI |
| Existing xUnit regression suites | current workspace baseline | Turn promoted cases into true blocking automation | Use as the enforcement point once a benchmark lane is proven credible |

### Development Tools

| Tool | Purpose | Notes |
|------|---------|-------|
| NASA TMR reference cases | Official single-element validation geometry, grids, and comparison data | Use as the canonical single-element promotion target rather than ad hoc community copies |
| HLPW public datasets | Official open high-lift validation ecosystem for multi-element cases | Use for multi-element credibility, but treat workshop participant results as guidance rather than truth |
| Richardson extrapolation / GCI workflow | Quantify discretization uncertainty before promoting blocking gates | NASA V&V guidance makes grid-convergence evidence a first-class credibility input, not an optional afterthought |

## Installation

```bash
# No new runtime dependencies recommended for a tight v1.1 fidelity milestone.
# Reuse the shipped .NET 10 solution and extend the existing validation and numerics projects.
```

## Alternatives Considered

| Recommended | Alternative | When to Use Alternative |
|-------------|-------------|-------------------------|
| Improve the shipped solver directly | Build a separate offline calibration tool | Only if a temporary analysis prototype is needed before production implementation, and even then it should not become the milestone truth source |
| Keep the current runtime stack | Introduce an external CFD runtime or heavy co-simulation dependency | Only in a later major milestone if the product direction explicitly changes away from a lightweight embeddable library |
| Promote a small trusted benchmark subset | Try to block on the entire public corpus at once | Only after multiple benchmark families already show stable convergence and credible accuracy |

## What NOT to Use

| Avoid | Why | Use Instead |
|-------|-----|-------------|
| New heavyweight runtime dependencies | They distract from fidelity work and undermine the embeddable library goal | Extend the current solver, validation, and artifact pipeline |
| Workshop participant CFD results as benchmark truth | HLPW explicitly warns those results are workshop-type solutions, not guaranteed production truth | Use open experimental references and official case definitions as the gate baseline |
| Single-grid promotion decisions | NASA V&V guidance shows discretization uncertainty must be examined before claiming accuracy | Require nested-grid or comparable convergence evidence for promoted cases |

## Stack Patterns by Variant

**If the milestone stays tight on benchmark promotion:**
- Reuse the current .NET 10 architecture
- Add only fidelity-focused validation and numerics components
- Because the main risk is credibility, not missing platform capability

**If later milestones expand into GPU or richer physics:**
- Re-evaluate compute backends and solver modularity then
- Because those changes are architectural and should not be smuggled into a trust-focused v1.1

## Version Compatibility

| Package A | Compatible With | Notes |
|-----------|-----------------|-------|
| Current `CustomFoilSolver` solution | .NET 10 | No research finding requires a runtime or language-version change for v1.1 |
| Existing validation artifact writers | Current numerics and host projects | Recommended to keep one artifact story for runtime, validation, and promoted-gate evidence |

## Sources

- NASA TMR NACA 0012 validation case: https://tmbwg.github.io/turbmodels/naca0012_val.html
- NASA TMR numerical-analysis companion: https://tmbwg.github.io/turbmodels/naca0012numerics_val.html
- NASA CFD V&V tutorial: https://www.grc.nasa.gov/www/wind/valid/tutorial/tutorial.html
- NASA spatial convergence guidance: https://www.grc.nasa.gov/www/wind/valid/tutorial/spatconv.html
- ASME V&V 20 overview: https://www.asme.org/codes-standards/find-codes-standards/standard-for-verification-and-validation-in-computational-fluid-dynamics-and-heat-transfer
- HLPW overview: http://aiaa-hlpw.org/HLPW/

---
*Stack research for: v1.1 Fidelity*
*Researched: 2026-03-12*
