# Project Research Summary

**Project:** CustomFoilSolver
**Domain:** CFD solver fidelity and benchmark promotion for a shipped .NET airfoil-analysis library
**Researched:** 2026-03-12
**Confidence:** HIGH

## Executive Summary

The recommended v1.1 direction is a tight fidelity milestone, not a broad physics expansion. The strongest primary-source guidance came from NASA TMR, NASA's CFD verification and validation tutorial, ASME V&V 20, and the HLPW ecosystem. Together they point to the same conclusion: a benchmark should only become blocking when the case definition is explicit, the comparison variables are explicit, and discretization uncertainty is examined rather than assumed away.

For this codebase, that means v1.1 should focus on four linked outcomes: formal benchmark-promotion criteria, matched-condition benchmark fixtures, convergence evidence for promoted quantities of interest, and solver improvements targeted at the failing benchmark lanes. The main risk is false confidence: promoting cases by loosening tolerances, by relying on single-grid agreement, or by chasing workshop CFD scatter instead of open reference data.

## Key Findings

### Recommended Stack

No runtime stack change is recommended for a tight fidelity milestone. The shipped `.NET 10` architecture, existing validation harness, and current artifact pipeline are already the right place to do this work. The additions should be methodological and data-contract oriented rather than infrastructural.

**Core technologies:**
- Current `.NET 10` solution: preserve the shipped host/runtime architecture
- Checked-in benchmark corpus: store reference data, conditions, promotion metadata, and provenance in Git
- Existing validation artifact pipeline: emit promotion evidence and drift/convergence margins from one comparison payload

### Expected Features

The table stakes are explicit promotion criteria, matched reference conditions, grid-convergence evidence, and multi-metric comparison for promoted cases. The recommended milestone is not "make everything more accurate"; it is "make a small benchmark subset defensibly blocking."

**Must have (table stakes):**
- Explicit promotion policy for benchmark cases
- Grid-convergence or equivalent discretization evidence for promoted cases
- Matched-condition comparison for Reynolds number, Mach, turbulence assumptions, and relevant experimental notes
- Multi-metric comparison that goes beyond force coefficients alone

**Should have (competitive):**
- Promotion-ready benchmark dossiers that explain why a case is now blocking
- Trust tiers that remain honest while the rest of the corpus stays `ReportOnly`

**Defer (v2+):**
- New physics models as a headline milestone goal
- GPU and major performance architecture changes
- Broad export/interoperability expansion

### Architecture Approach

Architecturally, the milestone should add a promotion contract on top of the existing validation harness, plus convergence evidence and a solver-fix loop tied to named quantities of interest on named benchmark cases. The production numerics path should absorb the actual fidelity gains, while the validation layer owns proof that those gains are credible.

**Major components:**
1. Benchmark corpus and promotion metadata - own sources, conditions, tolerances, and trust tier
2. Convergence assessment flow - quantify discretization confidence before promotion
3. Solver fidelity work lane - improve the real numerics path where promoted cases still drift
4. Artifact writer - package promotion evidence for CI and human review

### Critical Pitfalls

1. **Promotion without convergence evidence** - require nested-grid or equivalent proof before a case becomes blocking
2. **Mismatched reference conditions** - keep Reynolds, Mach, tripping, and farfield assumptions explicit in fixtures
3. **Solver overfitting to one benchmark lane** - keep non-promoted sentinel cases alive during fidelity work
4. **Treating workshop CFD results as truth** - use HLPW/TMR for open ecosystems and guidance, not as replacement ground truth
5. **Host API churn during fidelity work** - keep the shipped facade stable unless a new trust signal is truly necessary

## Implications for Roadmap

Based on research, suggested phase structure:

### Phase 8: Benchmark Promotion Contract
**Rationale:** Trust cannot improve until the promotion rule set, reference conditions, and sources are explicit.
**Delivers:** promoted-case metadata, condition normalization, and trust-tier policy
**Addresses:** benchmark promotion criteria and matched-condition comparison
**Avoids:** mismatched-reference and workshop-truth pitfalls

### Phase 9: Convergence and Promotion Evidence
**Rationale:** NASA and ASME guidance both make discretization evidence part of credibility, not an afterthought.
**Delivers:** nested-grid or equivalent convergence evidence, promotion dossiers, and artifact hardening
**Uses:** current validation harness and artifact writers
**Implements:** convergence assessor and promotion evidence flow

### Phase 10: Solver Fidelity Improvements
**Rationale:** Once the gate contract is explicit, the actual production solver must improve against named benchmark failures.
**Delivers:** targeted numerics/model fixes tied to promoted benchmark QoIs
**Uses:** current production numerics path
**Implements:** solver-fix loop anchored to benchmark metrics

### Phase 11: Promotion Hardening and Host Stability
**Rationale:** The final step should turn credible candidates into stable blocking automation without destabilizing the shipped public API.
**Delivers:** promoted blocking subset, regression hardening, and host-surface stability checks
**Uses:** validation harness, host tests, and milestone artifact set

### Phase Ordering Rationale

- Promotion rules come before solver changes so the milestone knows what "good enough" means.
- Convergence evidence comes before final promotion so blocking status is not based on one-grid luck.
- Solver-fidelity work comes after the gate contract is explicit, which prevents diffuse or unbounded tuning work.
- Host-stability checks come last because v1.1 should improve trust on the existing API, not redefine it.

### Research Flags

Phases likely needing deeper research during planning:
- **Phase 10:** exact solver-fidelity levers may require targeted follow-up research once failing QoIs are chosen

Phases with standard patterns (skip research-phase):
- **Phase 8:** promotion contract and source policy are already well supported by NASA/ASME guidance
- **Phase 9:** convergence-evidence work follows established CFD V&V patterns
- **Phase 11:** regression hardening and host stability use familiar existing project patterns

## Confidence Assessment

| Area | Confidence | Notes |
|------|------------|-------|
| Stack | HIGH | Primary sources support methodology changes over runtime-stack changes |
| Features | HIGH | NASA/ASME/HLPW sources strongly align on what makes a credible validation program |
| Architecture | HIGH | The existing codebase already has the right seams for validation, numerics, and host-stability layering |
| Pitfalls | HIGH | The main failure modes are directly reflected in the source guidance and the current codebase context |

**Overall confidence:** HIGH

### Gaps to Address

- Exact promoted-case shortlist still needs milestone scoping and should be finalized during requirements definition.
- Solver-fidelity tactics should stay benchmark-QoI-specific rather than guessed broadly during roadmap creation.

## Sources

### Primary (HIGH confidence)
- NASA TMR NACA 0012 validation case: https://tmbwg.github.io/turbmodels/naca0012_val.html
- NASA TMR NACA 0012 numerical-analysis case: https://tmbwg.github.io/turbmodels/naca0012numerics_val.html
- NASA CFD V&V tutorial: https://www.grc.nasa.gov/www/wind/valid/tutorial/tutorial.html
- NASA spatial convergence guidance: https://www.grc.nasa.gov/www/wind/valid/tutorial/spatconv.html
- ASME V&V 20 overview: https://www.asme.org/codes-standards/find-codes-standards/standard-for-verification-and-validation-in-computational-fluid-dynamics-and-heat-transfer
- HLPW overview: http://aiaa-hlpw.org/HLPW/

### Secondary (MEDIUM confidence)
- None used; the research stayed on primary sources

### Tertiary (LOW confidence)
- None used

---
*Research completed: 2026-03-12*
*Ready for roadmap: yes*
