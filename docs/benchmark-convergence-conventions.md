# Benchmark Convergence Conventions

Phase 9 adds source-owned convergence evidence on top of the shipped benchmark catalog. A convergence study is no longer just a bag of four meshes and twelve solves; it is a typed review surface with an explicit verdict, structured reasons, per-angle diagnostics, per-metric summaries, and synchronized artifacts.

## Study Shape

- One convergence study maps to one shipped benchmark case.
- The study always uses the case's full declared angle list.
- The grid family is strict: exactly four ordered levels, one preset family fingerprint, and one mesh fingerprint per executed level.
- Each level prepares geometry and mesh once, then reuses that prepared topology across the full angle list.

## Verdict Semantics

`BenchmarkConvergenceVerdict` is explicit:

- `Ready` means the study is a candidate for later benchmark promotion review.
- `Inconclusive` means the study stayed valid enough to inspect, but it does not yet support promotion confidence.
- `Failed` means the study does not provide trustworthy convergence evidence for promotion review.

`Ready` in Phase 9 is not the same thing as `Blocking`. Promotion remains a later decision and still depends on the benchmark gate policy plus matching source-owned readiness metadata.

## What Blocks Readiness

- Any level setup failure.
- Missing point data at any declared angle.
- Runtime terminal-status drift across the four-level family for any tracked angle.
- Any tracked metric that is not evaluable across all four levels.

These conditions produce `Failed`, not a soft warning.

## What Produces Inconclusive

- Runtime status is stable across all four levels, but the stable status is not `Converged`.
- The fine-to-extra-fine change is still too large relative to the case tolerance envelope.
- A tracked metric reverses trend late in the family and that fine-to-extra-fine change is still too large relative to the case tolerance envelope.

Late-level non-monotonicity is still exposed in the typed diagnostics and artifacts, but it is not by itself a readiness blocker if the fine-to-extra-fine change already sits inside the declared tolerance envelope.

These conditions keep the evidence reviewable, but they do not justify promotion readiness.

## Typed Review Surface

`BenchmarkConvergenceStudyResult` is the canonical in-memory review payload. It now carries:

- `Verdict`
- `Reasons`
- `Angles`
- `Metrics`
- the raw `Levels` execution payload from the four-level runner

`Angles` expose per-angle runtime-status stability plus one diagnostic entry each for `Lift`, `Drag`, `Cx`, and `Cy`.

`Metrics` expose one cross-angle summary each for `Lift`, `Drag`, `Cx`, and `Cy`.

## Artifact Projection

`BenchmarkConvergenceArtifactWriter` is the only artifact projection path for source-owned convergence review outputs. It writes:

- JSON summary
- Markdown report
- CSV diagnostics table
- four SVG trend plots, one for each tracked metric

Those artifacts are projections of the typed convergence-study result. They do not recompute a second verdict path.

## Review Expectations

- Reviewers should read the compact case verdict first.
- Then inspect the per-angle runtime-status table.
- Then inspect the metric trend summaries and the SVG plot suite.

This preserves one truth source for automation, docs, and future promotion checks.
