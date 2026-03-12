# Phase 9: Convergence Evidence - Context

**Gathered:** 2026-03-13
**Status:** Ready for planning

<domain>
## Phase Boundary

Generate and review explicit convergence evidence for shipped benchmark cases across a documented grid family, and use that evidence as a prerequisite gate for later benchmark promotion. This phase defines what a valid convergence study looks like, what verdict it returns, and how the user reviews it. It does not itself promote any case to `Blocking`, and it does not pull solver-fidelity tuning forward from Phase 10.

</domain>

<decisions>
## Implementation Decisions

### Study Shape
- The default convergence study should use 4 mesh levels.
- One study should cover one whole benchmark case across that case's declared angle list, not one angle at a time by default.
- Every study must track force metrics plus runtime terminal-status behavior.
- The 4 levels must belong to one strict documented grid family; loosely comparable accepted meshes do not count as promotion-grade evidence.

### Promotion Verdict
- The verdict should be strict across the whole study: every tracked angle and every tracked quantity must clear the convergence rule before the case is considered ready.
- Any runtime terminal-status drift across the grid family should block a ready verdict.
- The top-level study verdict should be `Ready`, `Inconclusive`, or `Failed`.
- A Phase 9 `Ready` verdict only marks a benchmark case as a candidate for later promotion. It must not flip the case to `Blocking` in this phase.

### Review Surface
- The default review surface should lead with a compact case-level verdict and the small set of reasons behind it.
- Phase 9 should include a full plot suite rather than a table-only report.
- The default evidence view should include a case summary plus a per-angle table.
- Convergence evidence should be available as both a typed in-memory result and optional review artifacts.

### Claude's Discretion
- The exact refinement-ratio targets and mesh-family parameterization, as long as the family stays strict and documented.
- The exact convergence rule formulation for each tracked quantity, as long as the verdict semantics above stay intact.
- The exact plot inventory and artifact filenames within the required full-plot review surface.
- The exact fingerprint or invalidation details for when saved convergence evidence becomes stale after later solver or benchmark changes.

</decisions>

<specifics>
## Specific Ideas

- The study unit should match the shipped benchmark surface: one benchmark case and its declared angle list, not an ad hoc subset by default.
- The user wants convergence evidence to be a real prerequisite, so `Ready` is allowed to authorize only "candidate for later promotion," not immediate `Blocking`.
- The evidence view should stay readable: verdict first, then per-angle detail and plots.

</specifics>

<code_context>
## Existing Code Insights

### Reusable Assets
- `BenchmarkCatalog`: already owns shipped benchmark case identity, provenance, and condition mapping for the cases Phase 9 should study.
- `BenchmarkRunner`: already executes a whole benchmark case through one prepared geometry and mesh setup and returns point-level comparison results.
- `BenchmarkCaseRunResult` and `BenchmarkPointReview`: already provide per-angle metric review and runtime-status comparison surfaces that Phase 9 can build on.
- `BenchmarkArtifactWriter`: already projects typed benchmark review payloads into JSON, Markdown, and CSV artifacts.
- Phase 2 meshing presets and overrides: already define the mesh-generation seam that a grid-family study must refine rather than bypass.

### Established Patterns
- The codebase favors immutable typed request/result contracts over loose dictionaries or file-only workflows.
- Benchmark policy stays explicit and machine-readable (`ReportOnly` vs `Blocking`, gate rationale, per-metric review).
- Human-readable artifacts are expected to be projections of the same typed payload used by automation.
- Case-level summary plus per-angle detail is now the established benchmark review pattern.

### Integration Points
- Phase 9 should layer on top of the Phase 8 benchmark catalog and runner rather than inventing a separate benchmark-definition path.
- New convergence DTOs should remain compatible with the existing benchmark review payload so later Phase 10 promotion work can consume them directly.
- Any convergence artifact path should align with the existing benchmark artifact conventions rather than creating a second reporting system.

</code_context>

<deferred>
## Deferred Ideas

- Immediate promotion of any case to `Blocking` based only on Phase 9 evidence.
- Solver-fidelity improvements needed to make current public-reference lanes actually pass.
- Final stability policy for keeping promoted blocking lanes green over time; that belongs to Phase 11.

</deferred>

---

*Phase: 09-convergence-evidence*
*Context gathered: 2026-03-13*
