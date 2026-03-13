# Phase 11: Blocking Gate Stability - Context

**Gathered:** 2026-03-13
**Status:** Ready for planning

<domain>
## Phase Boundary

Keep the promoted blocking benchmark pair dependable as solver changes continue. This phase is about regression stability policy around the already-promoted blocking lanes, not about adding new benchmark lanes, new physics, or changing the host API. The benchmark pair from Phase 10 is already promoted; Phase 11 defines how future development is checked and how failures are surfaced and reviewed.

</domain>

<decisions>
## Implementation Decisions

### Failure Handling
- A single failed run of a promoted blocking benchmark should fail automation immediately.
- Phase 11 should not require a confirmation rerun before treating a promoted benchmark miss as blocking.
- Any declared miss counts as a real regression for the blocking pair: runtime-status mismatch and metric-tolerance miss are both blocking failures.
- Obvious infrastructure faults should still fail the gate, but they should be labeled separately from aerodynamic or benchmark-drift failures.

### Failure Evidence
- A failed blocking benchmark should always emit the full artifact bundle, not a summary-only output.
- The default retention rule should keep the latest failure evidence only; Phase 11 should not grow a long local artifact archive policy by default.
- Failure reports should lead with expected-versus-actual differences rather than raw logs first.
- Failure evidence should always include the current benchmark fingerprint and convergence-family fingerprint so reviewers can tell whether the miss came from runtime drift or a changed checked-in contract.

### Claude's Discretion
- The exact split between host-level and numerics-level stability checks, as long as the promoted pair remains the authoritative blocking surface.
- The exact artifact naming and file layout for failed blocking runs, as long as the required bundle and fingerprint evidence are preserved.
- The exact machine-readable classification for infrastructure failure versus benchmark drift, as long as both still fail automation and remain distinguishable.
- Whether Phase 11 should finalize suite trigger timing during planning rather than in this context pass.

</decisions>

<specifics>
## Specific Ideas

- The user wants these checks for future development, not for normal runtime operation. The purpose is to catch regressions in solver behavior, meshing, force integration, or benchmark contract data before benchmark trust silently erodes.
- The promoted pair is already small and explicit, so Phase 11 should keep the stability surface focused on those two lanes rather than widening scope.
- When a blocking lane fails, the first review question should be "what changed relative to the declared benchmark contract?" not "what did the raw solver dump look like?"

</specifics>

<code_context>
## Existing Code Insights

### Reusable Assets
- `BenchmarkRunTests` and `ValidationBenchmarkBenchTests` already enforce that the promoted pair passes as blocking gates.
- `BenchmarkArtifactWriter` already emits synchronized JSON, Markdown, and CSV review artifacts from the typed benchmark result payload.
- `ValidationBenchmarkPlotWriter` already emits the paired-polar SVG used in validation review output.
- `BenchmarkConvergenceArtifactWriter` already emits convergence-side JSON, Markdown, CSV, and SVG plots, which can supply the fingerprint-aware evidence pattern Phase 11 wants.
- `BenchmarkCatalog` already ties blocking eligibility to current case and family fingerprints through the checked-in convergence manifest.

### Established Patterns
- Benchmark governance is source-owned and machine-readable: gate mode, gate reason, benchmark fingerprints, and convergence readiness are all checked-in contract surfaces.
- The codebase already distinguishes benchmark policy from runtime numerics; Phase 11 can harden gate behavior without reopening solver-fidelity work.
- Human-readable reports are projections of typed result objects rather than a second policy path.
- The promoted blocking surface is intentionally small: one single-element lane and one multi-element lane.

### Integration Points
- Phase 11 should build directly on the promoted pair `naca0012-tmr-wt` and `high-lift-public` rather than introducing new candidate cases.
- Stability checks should stay aligned with the existing benchmark and convergence manifests so drift, stale contract changes, and infrastructure faults can be classified consistently.
- Any new failure-output path should reuse the existing benchmark artifact and convergence-artifact patterns instead of creating an unrelated reporting format.

</code_context>

<deferred>
## Deferred Ideas

- Changing the promoted benchmark pair or widening the blocking program beyond the two shipped lanes.
- Adding new field-visualization artifacts such as pressure or velocity contour images.
- New solver physics, turbulence models, or host-surface redesign work.
- Long-term historical archival of every failed gate run.
- Exact trigger timing for when the promoted suite runs; that can be finalized during planning if needed.

</deferred>

---

*Phase: 11-blocking-gate-stability*
*Context gathered: 2026-03-13*
