# Validation Benchmark Conventions

Phase 5 established benchmark trust in an offline validation lane. Phase 8 promotes the shipped benchmark catalog, gate-policy semantics, and review surface into a source-owned library contract while keeping the runtime `SingleRunOutcome` compact and deferring convergence evidence plus promotion proof to later phases.

- Wind-tunnel or other public experimental references are preferred whenever they exist for a benchmark lane.
- XFoil-style fallbacks are allowed only when experimental data is absent, and the chosen source kind must stay explicit in the manifest, reference fixture, and generated reports.
- Benchmark manifests are semantic. Each case declares its source pedigree, geometry fixture, mesh preset, turbulence model, angle list, tolerance bands, and the published operating conditions it is trying to represent.
- Benchmark manifests also own candidate tuning. Any benchmark-specific mesh overrides, operating-point hints, solver relaxation, warm-start budget, or termination criteria must live in the checked-in case definition instead of ad hoc scripts.
- Promotion target selection is source-owned in `benchmark-promotion-manifest.json`. Phase 10 keeps exactly one selected single-element lane and one selected multi-element lane in scope, even if a last-resort replacement is approved later.
- Each checked-in reference point records point-level provenance in Git: the public source identifier, citation, URL, the exact table/figure region that was transcribed, and extraction notes explaining any interpolation or coefficient-frame conversion.
- Public reference `Lift` and `Drag` values are coefficient-space `Cl`/`Cd` anchors. Raw runtime `SingleRunResult.Lift` and `.Drag` remain dimensional forces, so benchmark comparisons use the runtime coefficient fields rather than reinterpreting the single-run result contract.
- Published `Mach`, `Re`, and `alpha` inputs must be mapped explicitly into the runtime case surface. The manifest records the chosen speed-lock policy, runtime reference chord, and notes explaining which published quantity was preserved exactly.
- Benchmark cases reuse the existing test-side geometry import, meshing, and `SimulationCase` creation path. Phase 5 does not add a public sweep API.
- Every benchmark case declares a `gateMode` plus explicit gate rationale (`gateReasonCode` and `gateReason`). `Blocking` means the case is trusted enough to fail automation whenever the benchmark case result is false. `ReportOnly` means the case still emits the same comparison payload and artifacts, but it does not claim merge-blocking authority yet.
- Public-reference cases that currently drift outside the declared tolerance envelope must be marked `ReportOnly` until the project is willing to let them block merges. The suite must not keep them labeled as blocking gates while only asserting that drift was observed.
- The source-owned benchmark catalog and the lower-level validation bench must load the same checked-in manifest and reference fixtures. Phase 8 does not create a second benchmark corpus.
- `ValidationFarfield` is the default benchmark preset because coefficient trust is more sensitive to farfield and wake treatment than the short regression lanes used earlier in the roadmap.
- Numeric per-point summaries are the pass or fail oracle. Human-facing markdown, CSV, and plot artifacts must be derived from those same comparison metrics.
- Validation failures must distinguish runtime terminal-status problems from coefficient-drift problems. A case that misses its expected runtime terminal status is not the same failure mode as a case that reaches its expected runtime state but drifts outside the public tolerance band.
- Each public reference point may lock an expected runtime terminal status when the current trusted baseline is not `Converged`. This keeps status drift reviewable without flattening it into the coefficient error lane.
- Tolerances are metric-specific and case-specific. Drag and `Cx` gates stay tighter than lift and `Cy` gates because the public uncertainty bands and the current solver drift envelope are materially smaller in the streamwise metrics.
- When a public source is only available as a plotted curve, the fixture must say so explicitly and record whether a point was directly digitized or linearly interpolated from neighboring published anchors.
- Generated JSON, Markdown, CSV, and SVG artifacts must echo the same point-level `sourceReference`, expected versus actual runtime status, measured absolute error, declared tolerance, and remaining tolerance margin that the gate evaluated.
- Those artifacts must also echo the case gate mode so reviewers can distinguish blocking benchmark failures from report-only observations without cross-referencing the manifest.
- `BenchmarkCaseRunResult` is the canonical in-memory review payload, and `BenchmarkArtifactWriter` projects JSON/Markdown/CSV directly from that typed surface so contract semantics do not fork between automation and human review.
- Phase 8 defines the benchmark-promotion contract, not the proof that a case deserves promotion. Convergence evidence remains Phase 9 work, and solver-fidelity promotion remains Phase 10 work.
- Phase 9 adds a companion `benchmark-convergence-manifest.json` contract. Any future case that claims `Blocking` authority must have matching, current, `Ready` convergence evidence keyed to the benchmark case fingerprint and convergence-family fingerprint.
- Candidate tuning is shared by the shipped benchmark runner and the convergence-study runner. If that tuning changes, the benchmark case and convergence-family fingerprints must change with it so readiness evidence cannot silently go stale.
- Report-only cases may still carry tracked convergence evidence entries, but those entries do not by themselves change the gate mode.
- `AwaitingPaired` is the honest report-only reason for a lane that already has matching ready convergence evidence but is still held until the paired lane is also ready to promote.
- Phase 10's fidelity foundation allows benchmark candidates to delay premature `Stalled` classification through source-owned termination criteria. That makes later promotion work use the real shipped runtime path rather than a hidden benchmark-only solver mode.
- Semantic regression drift against repo fixtures and public-reference validation drift are related but distinct. The benchmark bench is for public-reference trust checks, not a replacement for lower-level semantic regression coverage.
- Benchmark artifacts live under test output directories and tooling outputs, not inside runtime DTOs.
- Each gating run emits four sibling artifacts from the same comparison payload: JSON summary, Markdown report, CSV table, and paired-polar SVG.
