# Project Retrospective

*A living document updated after each milestone. Lessons feed forward into future planning.*

## Milestone: v1.0 - MVP

**Shipped:** 2026-03-12  
**Phases:** 7 | **Plans:** 30 | **Sessions:** 1

### What Was Built

- Canonical SELIG import, safe multi-element handling, and stable reference conventions for 2D section geometry
- Deterministic in-process cartesian meshing plus steady low-Mach RANS numerics with standard and SST `k-omega`
- Async `.NET 10` host APIs, explicit runtime evidence, retained-point sweeps, and derived polar assembly

### What Worked

- Wave-based phase execution with verification at each phase boundary kept defects local and recoverable.
- Manifest-driven regression fixtures provided stable semantic oracles across geometry, meshing, numerics, and validation.
- Gap-only replanning after verification failures corrected real issues without reopening already-finished phases unnecessarily.

### What Was Inefficient

- Planning metadata drift surfaced late: missing summary frontmatter and stale fixture helpers were only caught during milestone audit.
- Some auxiliary test projects lagged shared contract changes because the main closeout relied on the phase-local verification suites first.

### Patterns Established

- Typed result branches are preferred over exception-driven host behavior for normal domain failures.
- Runtime status/evidence surfaces should remain separate from aerodynamic leaf outputs.
- Batch policy must stay explicit in the host API so later robustness work can extend behavior without contract churn.

### Key Lessons

1. Treat planning metadata as production data. A missing `requirements-completed` field can block milestone audit even when the implementation is correct.
2. Re-run low-level contract tests whenever shared DTOs or fixture contracts change, not just the phase-local top-level suites.
3. Honest trust signaling is better than optimistic gating. `ReportOnly` benchmark cases kept the validation story credible while fidelity work remains unfinished.

### Cost Observations

- Model mix: quality-profile primary workflow with targeted subagent use for integration review
- Sessions: 1
- Notable: gap-only replanning kept the milestone shippable without large-scale rework

---

## Cross-Milestone Trends

### Process Evolution

| Milestone | Sessions | Phases | Key Change |
|-----------|----------|--------|------------|
| v1.0 | 1 | 7 | Established audit-first closeout, manifest-driven verification, and gap-only replanning |

### Cumulative Quality

| Milestone | Tests | Coverage | Zero-Dep Additions |
|-----------|-------|----------|-------------------|
| v1.0 | 138 passing targeted tests at final checkpoints | n/a | 0 |

### Top Lessons (Verified Across Milestones)

1. v1.0 establishes the baseline; future milestones should confirm which lessons generalize.
2. Milestone audits are the right place to catch documentation and traceability drift before archive.

---

## Milestone: v1.1 - Fidelity

**Shipped:** 2026-03-13  
**Phases:** 4 | **Plans:** 14 | **Sessions:** 1

### What Was Built

- Source-owned benchmark catalog, runner, review payloads, and benchmark artifacts on the shipped library surface
- Strict four-level convergence studies with typed readiness verdicts and fingerprinted readiness manifests
- Paired blocking public-reference benchmark gates for one single-element and one multi-element lane
- Dedicated blocking-gate stability runner with immediate-fail behavior and fingerprint-aware failure bundles

### What Worked

- Separating contract, convergence, fidelity, and stability into four phases kept trust work reviewable instead of collapsing it into one vague “improve benchmarks” bucket.
- Source-owned manifests plus typed result payloads made cross-phase verification much easier because the same promoted pair could be checked from multiple angles without translation glue.
- Honest replanning in Phase 10 prevented fake milestone progress when the real blocker was solver fidelity rather than contract plumbing.

### What Was Inefficient

- Parallel test runs on Windows still caused build-output lock contention around `testhost`, which repeatedly forced sequential reruns for heavy benchmark lanes.
- Some doc assertions were phrase-sensitive enough that a tiny wording mismatch caused a late verification rerun even though the implemented behavior was already correct.

### Patterns Established

- Benchmark promotion should be gated by explicit readiness evidence and then frozen by small authoritative blocking suites.
- Failure review is better when expected-versus-actual deltas and contract fingerprints appear before raw runtime detail.
- Trust-focused milestones benefit from keeping the blocking corpus intentionally small until each lane is earned honestly.

### Key Lessons

1. Treat promoted benchmark lanes as product features, not just validation fixtures. Once they block automation, they need their own execution, artifacts, and docs.
2. Readable deterministic fingerprints are worth the verbosity because they make promotion and stability audits possible directly from Git state.
3. On Windows, plan benchmark-heavy verification as serialized lanes unless you intentionally isolate build outputs.

### Cost Observations

- Model mix: quality-profile primary workflow with direct execution and limited fallback when specialized agents were unavailable
- Sessions: 1
- Notable: milestone stayed honest by replanning around real fidelity blockers instead of weakening the gate definition
