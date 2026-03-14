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

---

## Milestone: v1.2 - Visualization

**Shipped:** 2026-03-14  
**Phases:** 3 | **Plans:** 9 | **Sessions:** 1

### What Was Built

- Canonical field and surface export snapshots plus stable `VTK`/`CSV` writers on top of the shipped converged solve state
- Explicit async host export and solve-plus-visualization APIs that keep the default single-case solve result lean
- Shared sampled-grid visualization payloads and deterministic ordinary-case and benchmark review bundles

### What Worked

- Building visualization on top of the Phase 12 export snapshot kept field values single-source and made ordinary and benchmark flows reuse the same core cleanly.
- Keeping export and visualization explicitly opt-in preserved the host API discipline established in earlier milestones.
- Honest API and documentation language around review-grade heatmaps avoided overclaiming visualization fidelity while still shipping useful artifact surfaces.

### What Was Inefficient

- The completion tooling still drifted on milestone scoping and counts, so milestone closeout required manual correction of archive content, state, and milestone entry details.
- Missing `requirements-completed` summary frontmatter and absent Nyquist validation files created avoidable manual audit work even though the implementation and verification were sound.

### Patterns Established

- `FieldExportSnapshot -> FieldGridSampler -> VisualizationArtifactWriter` is now the stable layering for future visualization work.
- Quality controls should surface realized output honestly, including artifact-style limits, instead of pretending the renderer is more mature than it is.
- Benchmark review surfaces should share ordinary-case infrastructure and differ only in grouping, metadata, and packaging.

### Key Lessons

1. The first visualization milestone should optimize for truthful contracts and reuse rather than pretty images; fidelity improvements can build on that foundation later.
2. Tooling-generated milestone metadata still needs human verification whenever repo layout or planning conventions evolve.
3. If output quality is intentionally limited, encode that limit directly into API and documentation metadata, not just release notes.

### Cost Observations

- Model mix: quality-profile primary workflow with direct execution and one reused subagent for integration audit
- Sessions: 1
- Notable: shared-core reuse kept Phase 13 and Phase 14 additive instead of splitting ordinary and benchmark visualization into parallel systems

---

## Cross-Milestone Trends

### Process Evolution

| Milestone | Sessions | Phases | Key Change |
|-----------|----------|--------|------------|
| v1.0 | 1 | 7 | Established audit-first closeout, manifest-driven verification, and gap-only replanning |
| v1.1 | 1 | 4 | Locked benchmark trust behind convergence evidence, paired promotion, and a dedicated blocking stability suite |
| v1.2 | 1 | 3 | Established export-to-visualization layering while keeping new host surfaces opt-in and benchmark-aligned |

### Cumulative Quality

| Milestone | Tests | Coverage | Zero-Dep Additions |
|-----------|-------|----------|-------------------|
| v1.0 | 138 passing targeted tests at final checkpoints | n/a | 0 |
| v1.1 | 129 passing targeted tests at final checkpoints | n/a | 0 |
| v1.2 | 61 passing targeted tests at final checkpoints | n/a | 0 |

### Top Lessons (Verified Across Milestones)

1. Planning and audit metadata is production data. Missing frontmatter or stale traceability creates real closeout friction even when the code is correct.
2. Add new capability on explicit typed surfaces first; keep the default host result lean until a stronger reason exists to widen it.
3. Honest evidence and honest output-quality claims age better than optimistic gating or overstated visualization fidelity.
