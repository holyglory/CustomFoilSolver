# Pitfalls Research

**Domain:** CFD solver fidelity and benchmark-gate promotion
**Researched:** 2026-03-12
**Confidence:** HIGH

## Critical Pitfalls

### Pitfall 1: Promoting a benchmark without discretization evidence

**What goes wrong:**
A case becomes "blocking" while the apparent agreement is still dominated by one chosen grid.

**Why it happens:**
Teams want fast credibility wins and skip the cost of nested-grid or convergence work.

**How to avoid:**
Make convergence evidence part of the promotion contract for every candidate blocking case.

**Warning signs:**
One-grid comparisons only, unexplained sensitivity to mesh recipe changes, or tolerance debates without grid-family evidence.

**Phase to address:**
Early validation-contract phase.

---

### Pitfall 2: Comparing against mismatched experimental conditions

**What goes wrong:**
The solver looks inaccurate or accurate for the wrong reason because Mach, Reynolds number, turbulence assumptions, farfield treatment, or tripping do not match the reference.

**Why it happens:**
Benchmark metadata often gets simplified too aggressively inside fixtures.

**How to avoid:**
Carry explicit condition-normalization metadata in the benchmark corpus and reject or downgrade mismatched comparisons.

**Warning signs:**
Drag discrepancies explained away vaguely, missing inflow-condition reporting, or benchmark fixtures that omit tripping and farfield notes.

**Phase to address:**
Benchmark corpus and promotion-policy phase.

---

### Pitfall 3: Overfitting the solver to one benchmark lane

**What goes wrong:**
A change improves a favored case but degrades other cases or the broader runtime behavior.

**Why it happens:**
Fidelity work becomes case-specific tuning instead of model or numerics improvement with cross-case checks.

**How to avoid:**
Use a small but diverse promotion subset and keep non-promoted reference lanes alive as regression sentinels.

**Warning signs:**
One benchmark improves dramatically while neighboring angles, other metrics, or other geometries regress.

**Phase to address:**
Solver-fidelity improvement phase.

---

### Pitfall 4: Treating workshop CFD submissions as truth

**What goes wrong:**
The milestone chases agreement with community CFD scatter rather than validated reference data.

**Why it happens:**
Workshop data are abundant and easy to compare against.

**How to avoid:**
Use workshop ecosystems for open cases and modeling guidance, but keep gate truth anchored to open experimental references and explicit conditions.

**Warning signs:**
Promotion arguments cite participant medians or favored codes more than the official case definition and experimental basis.

**Phase to address:**
Benchmark-corpus phase.

---

### Pitfall 5: Letting fidelity work leak into host API churn

**What goes wrong:**
The milestone turns into an API redesign instead of trust improvement.

**Why it happens:**
New evidence and trust semantics tempt broad public contract changes.

**How to avoid:**
Keep the shipped facade stable unless a new trust signal is truly necessary for users.

**Warning signs:**
Requirements discussions revolve around DTO redesign more than benchmark promotion.

**Phase to address:**
Roadmap scoping and host-stability phase.

## Technical Debt Patterns

| Shortcut | Immediate Benefit | Long-term Cost | When Acceptable |
|----------|-------------------|----------------|-----------------|
| Promote on force metrics only | Faster gates | Hides pressure-distribution and separation errors | Only as a temporary candidate screen, never as the final promotion rule |
| Relax tolerances to fit current solver drift | Quick green CI | Destroys trust in benchmark gates | Never |
| Use a single benchmark family for all fidelity decisions | Lower test cost | Encourages solver overfitting | Acceptable only for the first exploratory pass, not the final milestone |

## Integration Gotchas

| Integration | Common Mistake | Correct Approach |
|-------------|----------------|------------------|
| Benchmark corpus -> solver cases | Dropping key reference-condition metadata during translation | Preserve and assert Reynolds, Mach, turbulence, and geometry conventions explicitly |
| Solver outputs -> artifacts | Recomputing metrics differently per writer | Emit all artifacts from one comparison payload |
| Validation -> CI gate | Mixing exploratory and blocking cases in one indistinct pass/fail bucket | Keep `ReportOnly` and blocking semantics explicit and machine-readable |

## Performance Traps

| Trap | Symptoms | Prevention | When It Breaks |
|------|----------|------------|----------------|
| Too many expensive nested-grid promotions at once | Long validation runs, skipped CI use | Start with a very small trusted subset | Breaks as soon as every benchmark needs multiple fine-grid reruns |
| Full polar promotion before per-point stability is understood | Inconsistent pass/fail behavior across angles | Promote point families or narrow angle windows first | Breaks in separated or near-stall regions |

## Security Mistakes

This milestone has no distinct domain-specific security research beyond normal repository and CI hygiene.

## UX Pitfalls

| Pitfall | User Impact | Better Approach |
|---------|-------------|-----------------|
| Binary "trusted/untrusted" with no explanation | Users cannot tell what improved or why a gate is blocked | Keep artifact-level evidence and promotion rationale visible |
| Silent benchmark-policy changes | Trust in reported accuracy erodes | Version the promotion policy and document every promoted case clearly |

## "Looks Done But Isn't" Checklist

- [ ] **Blocking benchmark:** Often missing convergence evidence - verify nested-grid or equivalent justification exists
- [ ] **Benchmark comparison:** Often missing condition normalization - verify Reynolds, Mach, tripping, and farfield assumptions are explicit
- [ ] **Solver improvement:** Often missing cross-case regression checks - verify non-promoted sentinels still run
- [ ] **Promotion artifact:** Often missing rationale - verify the case explains why it is blocking now

## Recovery Strategies

| Pitfall | Recovery Cost | Recovery Steps |
|---------|---------------|----------------|
| Premature promotion | MEDIUM | Demote the case, restore report-only status, add missing evidence, and rerun the family |
| Overfit solver change | HIGH | Revert or isolate the change, add broader sentinels, and re-target the QoI |
| Mismatched reference conditions | LOW | Fix the corpus metadata, invalidate previous comparisons, and regenerate artifacts |

## Pitfall-to-Phase Mapping

| Pitfall | Prevention Phase | Verification |
|---------|------------------|--------------|
| Promotion without convergence evidence | Phase 8 | Blocking cases require explicit convergence proof |
| Mismatched experimental conditions | Phase 8 | Corpus fixtures assert case-condition metadata |
| Overfitting to one lane | Phase 10 | Solver changes are checked against promoted and sentinel cases |
| Workshop results treated as truth | Phase 8 | Sources distinguish experiment data from participant CFD |
| Host API churn | Phase 11 | Host tests confirm stability while fidelity work lands underneath |

## Sources

- NASA TMR NACA 0012 validation and numerics pages
- NASA CFD V&V tutorial and spatial convergence guidance
- ASME V&V 20 overview
- HLPW overview and public-data guidance

---
*Pitfalls research for: v1.1 Fidelity*
*Researched: 2026-03-12*
