# Roadmap: CustomFoilSolver

## Milestones

- [shipped] **v1.0 MVP** - Phases 1-7 shipped on 2026-03-12. Archive: `milestones/v1.0-ROADMAP.md`
- [in progress] **v1.1 Fidelity** - Phases 8-11 planned for benchmark-backed solver trust and blocking validation gates

## Overview

CustomFoilSolver shipped v1.0 with a stable host-facing API and reportable validation evidence. Milestone v1.1 turns that evidence into a small, credible blocking benchmark program by defining explicit promotion rules, requiring convergence support, improving solver fidelity on named reference cases, and hardening promoted gates against regression.

## Phases

**Phase Numbering:**
- Integer phases continue from the shipped milestone, so v1.1 starts at Phase 8
- Decimal phases remain available later for urgent insertions between planned phases

- [x] **Phase 8: Benchmark Promotion Contract** - Make benchmark conditions, status, and pass/fail policy explicit and reviewable.
- [x] **Phase 9: Convergence Evidence** - Require and expose convergence evidence before any candidate benchmark can become blocking.
- [x] **Phase 10: Promoted Case Fidelity** - Improve solver fidelity until one single-element and one multi-element reference case can credibly pass as blocking.
- [x] **Phase 11: Blocking Gate Stability** - Keep promoted blocking lanes stable under ongoing automated regression checks.

## Phase Details

### Phase 8: Benchmark Promotion Contract
**Goal**: Users can inspect and trust the benchmark-promotion contract for shipped reference cases.
**Depends on**: Phase 7
**Requirements**: BENC-01, BENC-02, BENC-03
**Success Criteria** (what must be TRUE):
  1. User can run a shipped benchmark case with the exact reference conditions and provenance defined by the validation corpus.
  2. User can see whether each benchmark case is `ReportOnly` or `Blocking` and why that status applies.
  3. User can review the metric-level tolerances and pass/fail results that determine a benchmark's current status.
**Plans**: 3 plans

Plans:
- [x] `08-01-PLAN.md` - Promote the benchmark catalog and gate-policy contracts out of numerics test internals
- [x] `08-02-PLAN.md` - Add benchmark execution and typed point-review results on the shipped library facade
- [x] `08-03-PLAN.md` - Harden benchmark review artifacts, docs, and regression semantics

### Phase 9: Convergence Evidence
**Goal**: Users can rely on explicit convergence evidence as a prerequisite for benchmark promotion.
**Depends on**: Phase 8
**Requirements**: CONV-01, CONV-02, CONV-03
**Success Criteria** (what must be TRUE):
  1. User can generate convergence evidence for benchmark quantities of interest across a defined grid family.
  2. User can review convergence or discretization-uncertainty diagnostics for a candidate blocking benchmark case.
  3. User cannot mark a benchmark case as `Blocking` when the required convergence evidence is missing or inconclusive.
**Plans**: 3 plans

Plans:
- [x] `09-01-PLAN.md` - Add the strict four-level benchmark convergence-study execution surface
- [x] `09-02-PLAN.md` - Add convergence verdicts, diagnostics, and synchronized review artifacts
- [x] `09-03-PLAN.md` - Enforce convergence evidence as a prerequisite for future `Blocking` benchmark promotion

### Phase 10: Promoted Case Fidelity
**Goal**: Users can trust promoted blocking benchmarks on both a single-element and a multi-element reference case.
**Depends on**: Phase 9
**Requirements**: FIDL-01, FIDL-02
**Success Criteria** (what must be TRUE):
  1. User can rely on at least one single-element public-reference benchmark case that passes as a `Blocking` automated gate.
  2. User can rely on at least one multi-element public-reference benchmark case that passes as a `Blocking` automated gate.
**Plans**: 5 plans

Plans:
- [x] `10-01-PLAN.md` - Add promotion-target governance and paired-hold gate semantics
- [x] `10-02-PLAN.md` - Add convergence-capable benchmark candidate tuning and honest runtime termination behavior before lane-level promotion
- [x] `10-03-PLAN.md` - Make the selected single-element lane genuinely promotion-ready or replace it honestly if evidence demands it
- [x] `10-04-PLAN.md` - Make the selected multi-element lane physically credible and promotion-ready, or replace it honestly if evidence demands it
- [x] `10-05-PLAN.md` - Promote both selected ready lanes to `Blocking` together and freeze the paired gate contract

### Phase 11: Blocking Gate Stability
**Goal**: Users can rely on promoted blocking lanes staying dependable as solver changes continue.
**Depends on**: Phase 10
**Requirements**: FIDL-03
**Success Criteria** (what must be TRUE):
  1. User can run automated regression checks and see promoted blocking benchmark lanes stay green when no fidelity regression is introduced.
  2. User can detect solver regressions through failing promoted blocking lanes before benchmark trust silently degrades.
**Plans**: 3 plans

Plans:
- [x] `11-01-PLAN.md` - Add the promoted-pair blocking stability runner with immediate-fail and typed failure classification
- [x] `11-02-PLAN.md` - Add full blocking-failure artifacts, benchmark plus convergence fingerprints, and latest-failure retention
- [x] `11-03-PLAN.md` - Freeze the blocking-gate stability contract in tests, docs, and phase-close verification

## Progress

| Phase | Milestone | Plans Complete | Status | Completed |
|-------|-----------|----------------|--------|-----------|
| 1-7 | v1.0 MVP | 30/30 | Complete | 2026-03-12 |
| 8. Benchmark Promotion Contract | v1.1 Fidelity | 3/3 | Complete | 2026-03-12 |
| 9. Convergence Evidence | v1.1 Fidelity | 3/3 | Complete | 2026-03-13 |
| 10. Promoted Case Fidelity | v1.1 Fidelity | 5/5 | Complete | 2026-03-13 |
| 11. Blocking Gate Stability | v1.1 Fidelity | 3/3 | Complete | 2026-03-13 |
