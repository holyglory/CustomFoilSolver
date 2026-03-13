# Phase 10: Promoted Case Fidelity - Context

**Gathered:** 2026-03-13
**Status:** Ready for planning

<domain>
## Phase Boundary

Promote exactly one single-element public-reference benchmark case and one multi-element public-reference benchmark case to credible `Blocking` automation gates. This phase is about solver-fidelity improvement and honest promotion decisions on top of the benchmark and convergence contracts already shipped in Phases 8 and 9. It does not expand the host API, it does not widen the blocking program beyond one single-element and one multi-element lane, and it does not take over long-term regression-stability work from Phase 11.

</domain>

<decisions>
## Implementation Decisions

### Promotion Targets
- Phase 10 should prefer the current shipped benchmark pair first: `naca0012-tmr-wt` for the single-element lane and `high-lift-public` for the multi-element lane.
- Target replacement is allowed only as a last resort. A lane may be swapped only if the current shipped case clearly cannot become a credible blocking candidate within this phase.
- Any replacement target must stay in the same role class: one single-element public-reference lane and one multi-element public-reference lane.
- Any replacement target must use public experimental or wind-tunnel pedigree. Phase 10 should not promote an XFoil-only or non-experimental fallback lane as the credible blocking case.

### Blocking Meaning
- A promoted blocking benchmark case should remain a full case-level gate, not a reduced promoted subset.
- A case only becomes `Blocking` when every declared angle in that case passes together under the shipped tolerance contract.
- Phase 10 should not redefine promoted lanes as per-angle blocking gates.

### Promotion Timing
- The milestone should hold both promotions until both the single-element and multi-element candidates are ready.
- Even if one lane becomes ready earlier, Phase 10 should not flip it to `Blocking` until the paired lane is also credible.
- Phase 10 success remains one promoted single-element case plus one promoted multi-element case, not "whichever one gets there first."

### Claude's Discretion
- Whether the current shipped pair can stay intact, or whether one side needs a last-resort replacement after honest evidence review.
- The exact fidelity-improvement path, as long as it does not hide behind narrowed benchmark scope or non-experimental target substitution.
- The exact proof package for "credible" promotion, as long as it respects the already-shipped benchmark and convergence contracts.
- The exact intermediate diagnostics and review artifacts used during tuning, as long as final promotion stays case-level and honest.

</decisions>

<specifics>
## Specific Ideas

- The user wants flexibility only at the target-selection level, not at the trust threshold. That means a lane can be swapped only if the current shipped case is not a credible Phase 10 target, not just because another case is easier.
- Blocking promotion should stay hard to earn: the whole declared case passes, not a cherry-picked subset of angles.
- Holding both promotions together keeps the v1.1 blocking program small and consistent rather than shipping one promoted lane and one still-report-only lane.

</specifics>

<code_context>
## Existing Code Insights

### Reusable Assets
- `BenchmarkCatalog`: already owns the shipped benchmark corpus, source pedigree, and target-case identity, and now also enforces convergence-readiness prerequisites for any future `Blocking` lane.
- `BenchmarkPromotionEligibility`: already defines the machine-readable rule that a blocking candidate must have matching current `Ready` convergence evidence.
- `BenchmarkConvergenceStudyResult` and `BenchmarkConvergenceAssessment`: already expose the typed readiness evidence, reasons, per-angle diagnostics, and per-metric summaries that Phase 10 must rely on rather than bypass.
- `BenchmarkRunner` and `BenchmarkConvergenceRunner`: already execute the shipped benchmark and convergence lanes through the real library pipeline.
- The benchmark and convergence artifact writers: already establish the pattern that human-readable promotion evidence should be a projection of typed in-memory results.

### Established Patterns
- Trust policy is explicit and source-owned: `ReportOnly` versus `Blocking`, gate rationale, convergence readiness, and promotion eligibility are machine-readable contracts.
- The codebase favors case-level benchmark semantics over one-off ad hoc tuning lanes.
- Promotion prerequisites are already enforced at catalog load time, so Phase 10 cannot "just flip the manifest" without satisfying the evidence contract.
- Review artifacts are expected to stay synchronized with typed result payloads rather than recomputing policy in a second reporting path.

### Integration Points
- Any fidelity promotion work should build on the current benchmark pair first, because those are already embedded resources with benchmark and convergence metadata.
- If a replacement target is truly required, it must fit cleanly into the existing benchmark catalog, convergence manifest, and promotion-eligibility path without creating a parallel corpus.
- Phase 10 planning should treat convergence evidence as an input gate that must remain current while fidelity work changes the benchmark case or family fingerprints.

</code_context>

<deferred>
## Deferred Ideas

- Promoting more than one single-element case or more than one multi-element case in this milestone.
- Splitting one benchmark case into per-angle blocking lanes.
- Relaxing the source pedigree to allow non-experimental replacement targets.
- Partial promotion where one lane becomes blocking while the paired lane remains report-only.
- Long-term regression hardening for promoted lanes; that remains Phase 11.

</deferred>

---

*Phase: 10-promoted-case-fidelity*
*Context gathered: 2026-03-13*
