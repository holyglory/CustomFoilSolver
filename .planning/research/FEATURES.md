# Feature Research

**Domain:** CFD solver fidelity and benchmark-gate promotion
**Researched:** 2026-03-12
**Confidence:** HIGH

## Feature Landscape

### Table Stakes (Users Expect These)

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| Benchmark promotion criteria | A "blocking" benchmark must mean something explicit and repeatable | MEDIUM | ASME V&V 20 centers accuracy claims on specified variables at specified validation points under matched conditions |
| Grid-convergence evidence for promoted quantities | Credible CFD accuracy claims require discretization-error assessment | MEDIUM | NASA V&V guidance treats grid refinement and Richardson-style analysis as standard credibility evidence |
| Condition-normalized benchmark comparison | Users need assurance that Reynolds number, Mach, turbulence assumptions, and tripping choices match the reference case | MEDIUM | TMR NACA 0012 explicitly calls out Mach, Reynolds, turbulence inflow reporting, farfield extent, and tripped vs untripped drag interpretation |
| Multi-metric validation, not force-only matching | Airfoil fidelity cannot be judged from `Cl` alone | HIGH | TMR highlights `Cl-alpha`, `Cd-Cl`, `Cp(x/c)`, and `Cf(x/c)` as quantities of interest |
| Honest regime boundaries | Promoted gates must not quietly include cases where the experiment or solver assumptions are already weak | LOW | TMR warns that near-stall two-dimensional experimental fidelity degrades and should be interpreted carefully |

### Differentiators (Competitive Advantage)

| Feature | Value Proposition | Complexity | Notes |
|---------|-------------------|------------|-------|
| Promotion-ready benchmark dossiers | Makes every promoted gate reviewable with one artifact bundle | MEDIUM | Strong fit for the existing JSON/Markdown/CSV/SVG artifact pipeline |
| Per-regime fidelity targeting | Improves the cases users actually care about instead of chasing global averages | HIGH | Lets the milestone promote a small credible subset first |
| Explicit benchmark trust tiers | Distinguishes `ReportOnly`, candidate, and blocking benchmarks clearly | MEDIUM | Keeps trust signaling honest while fidelity improves incrementally |

### Anti-Features (Commonly Requested, Often Problematic)

| Feature | Why Requested | Why Problematic | Alternative |
|---------|---------------|-----------------|-------------|
| Add more physics models immediately | More models seem like a faster path to better agreement | Expands scope before the current solver has a trustworthy validation discipline | Keep v1.1 tight on validation contract plus targeted fidelity work |
| Promote the whole benchmark corpus at once | Feels ambitious and complete | Encourages shallow gates and hides regime-specific weaknesses | Promote a small single-element and multi-element subset first |
| Use workshop CFD submissions as ground truth | They are plentiful and easy to compare against | HLPW explicitly says workshop results are not guaranteed production-type truth | Use open experimental references and official case definitions as truth sources |

## Feature Dependencies

```text
[Blocking benchmark promotion]
    --requires--> [Matched reference conditions]
                   --requires--> [Traceable benchmark corpus]

[Blocking benchmark promotion]
    --requires--> [Grid-convergence evidence]
                   --requires--> [Nested-grid or equivalent study support]

[Solver-fidelity fixes] --enhance--> [Benchmark promotion]

[New physics expansion] --conflicts with--> [Tight v1.1 fidelity scope]
```

### Dependency Notes

- **Blocking benchmark promotion requires matched reference conditions:** without aligned Reynolds/Mach/tripping assumptions, the gate is not defensible.
- **Blocking benchmark promotion requires grid-convergence evidence:** otherwise the milestone risks overfitting to a single discretization.
- **Solver-fidelity fixes enhance benchmark promotion:** validation alone cannot promote a gate if the solver still drifts materially.
- **New physics expansion conflicts with tight scope:** it broadens the milestone before the current validation story is trustworthy.

## MVP Definition

### Launch With (v1.1)

- [ ] Promote a small trusted subset of public-reference benchmark cases to blocking
- [ ] Require matched-condition and convergence evidence for every promoted case
- [ ] Improve solver behavior enough that promoted cases pass without weakening tolerances dishonestly

### Add After Validation (v1.x)

- [ ] Expand the promoted benchmark subset to more flow regimes once the first gates stay stable
- [ ] Add richer trust-tier reporting if multiple promotion levels become useful

### Future Consideration (v2+)

- [ ] Transition modeling or additional turbulence families
- [ ] Unsteady validation and broader-envelope operating regimes
- [ ] GPU acceleration and larger batch-credibility studies

## Feature Prioritization Matrix

| Feature | User Value | Implementation Cost | Priority |
|---------|------------|---------------------|----------|
| Blocking subset promotion | HIGH | HIGH | P1 |
| Grid-convergence evidence | HIGH | MEDIUM | P1 |
| Multi-metric comparison (`Cl`, `Cd`, `Cp`, optional `Cf`) | HIGH | MEDIUM | P1 |
| Trust tiers beyond blocking/report-only | MEDIUM | MEDIUM | P2 |
| New physics model in same milestone | MEDIUM | HIGH | P3 |

**Priority key:**
- P1: Must have for v1.1
- P2: Helpful if scope permits after the P1 contract is solid
- P3: Defer

## Competitor Feature Analysis

| Feature | NASA TMR / HLPW | ASME / NASA V&V guidance | Our Approach |
|---------|------------------|--------------------------|--------------|
| Reference cases | Open geometry, grids, and comparison data | Requires specified variables at specified validation points | Reuse open official cases as gate baselines |
| Accuracy claim discipline | Case-specific and metric-specific | Requires quantified accuracy relative to data and uncertainty | Promote only cases with explicit evidence bundles |
| Grid-convergence practice | Nested-grid families and numerical-analysis pages | Richardson extrapolation / discretization assessment | Add convergence evidence before promoting blocking gates |

## Sources

- NASA TMR NACA 0012 validation case: https://tmbwg.github.io/turbmodels/naca0012_val.html
- NASA TMR numerical-analysis companion: https://tmbwg.github.io/turbmodels/naca0012numerics_val.html
- NASA CFD V&V tutorial: https://www.grc.nasa.gov/www/wind/valid/tutorial/tutorial.html
- NASA spatial convergence guidance: https://www.grc.nasa.gov/www/wind/valid/tutorial/spatconv.html
- ASME V&V 20 overview: https://www.asme.org/codes-standards/find-codes-standards/standard-for-verification-and-validation-in-computational-fluid-dynamics-and-heat-transfer
- HLPW overview: http://aiaa-hlpw.org/HLPW/

---
*Feature research for: v1.1 Fidelity*
*Researched: 2026-03-12*
