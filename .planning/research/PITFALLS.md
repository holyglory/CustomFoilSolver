# Pitfalls Research

**Domain:** Greenfield 2D airfoil CFD mesher and solver library for .NET
**Researched:** 2026-03-10
**Confidence:** MEDIUM

## Critical Pitfalls

### Pitfall 1: Geometry normalization that changes the aerodynamics

**What goes wrong:**
SELIG or spline-defined shapes with duplicate points, inconsistent winding, open or blunt trailing edges, or missing multi-element topology create bad wall tags, wrong outward normals, broken wall-distance fields, and incorrect reference chord/area when coefficients are reported.

**Why it happens:**
Airfoil coordinate files look deceptively simple, so greenfield teams often skip a real geometry-normalization layer and pass raw point lists directly into meshing and force integration.

**How to avoid:**
Build a dedicated geometry-ingestion stage before meshing. Canonicalize point order, remove degeneracies, preserve separate closed loops per element, define one trailing-edge policy, compute reference quantities once, and reject self-intersections or near-touching gaps before a case is allowed to run.

**Warning signs:**
The same airfoil changes coefficients after import/export, lift sign flips when point order changes, pressure spikes appear at the leading or trailing edge, or a multi-element case silently loses one element during import.

**Phase to address:**
Roadmap Phase 1 - Geometry ingestion, normalization, boundary tagging, and coefficient conventions.

---

### Pitfall 2: Treating a mesh that is merely valid as a mesh that is aerodynamically credible

**What goes wrong:**
The mesh passes basic validity checks but under-resolves the leading edge, trailing edge, wake, and inter-element gaps. Lift may look plausible while drag, Cp, and separation location are wrong or unstable.

**Why it happens:**
Generic unstructured meshing heuristics optimize for cell validity, not for the external-aerodynamics error drivers that dominate airfoil accuracy. Trailing-edge spacing, wake refinement, and farfield placement are underestimated.

**How to avoid:**
Define CFD-specific mesh rules up front: reproducible nested grid families, leading-edge and trailing-edge clustering, wake refinement, multielement gap and cove refinement, farfield-distance rules, layer-growth limits, and quality metrics tied to solution accuracy rather than only skewness.

**Warning signs:**
CL looks stable while CD moves materially with refinement, Cp oscillates near the leading or trailing edge, moving the farfield changes results, or multielement cases need manual mesh repair to converge.

**Phase to address:**
Roadmap Phase 2 - Mesh generation and quality controls, then Phase 5 - Grid convergence verification.

---

### Pitfall 3: False convergence from residuals alone

**What goes wrong:**
The solver reports success after residuals drop, but lift and drag are still drifting, oscillating, or sitting on the wrong branch. Near separation onset, a numerically tidy steady result can still be physically misleading.

**Why it happens:**
Residual-only stopping is easy to implement early, and teams delay force monitors, mass-balance checks, and convergence-state classification until later.

**How to avoid:**
Make convergence a contract, not a scalar. Require residual reduction plus coefficient-based Cauchy checks, conservation checks, positivity checks, and explicit terminal states such as converged, stalled, oscillatory, diverged, or iteration-limit reached. Persist histories for every run and every angle in a sweep.

**Warning signs:**
Residuals flatten while CL/CD keep moving, different initial conditions produce different "steady" answers, warm-start sweeps look much smoother than isolated single-angle runs, or limiter activity spikes when forces appear settled.

**Phase to address:**
Roadmap Phase 3 - Core solver numerics and convergence logic, then Phase 8 - Sweep robustness and recovery rules.

---

### Pitfall 4: Low-Mach compressible capability that becomes stiff or inaccurate in the intended regime

**What goes wrong:**
The full compressible formulation works on paper but becomes slow, overly dissipative, or fragile in the low-Mach regime where many section analyses actually live. Pressure coefficients and drag start reflecting numerics more than physics.

**Why it happens:**
A single compressible solver seems architecturally cleaner, but low-speed density-based numerics degrade without appropriate preconditioning or a deliberate low-Mach formulation.

**How to avoid:**
Decide early whether v1 should use a low-Mach formulation, a preconditioned compressible formulation, or both. Verify that choice on low-Mach canonical cases before adding airfoil complexity, and measure sensitivity to convective scheme and artificial dissipation explicitly.

**Warning signs:**
Convergence degrades sharply as Mach drops, small relaxation changes flip cases from converged to unstable, Cp becomes noisy on an otherwise good mesh, or drag shifts significantly with numerical dissipation settings.

**Phase to address:**
Roadmap Phase 3 - Core low-Mach/compressible flow formulation and numerics.

---

### Pitfall 5: Underestimating wall-distance, y+, and near-wall treatment sensitivity

**What goes wrong:**
The turbulence model is nominally implemented, but wrong wall distance, bad first-cell placement, or inconsistent wall-function logic distorts skin friction, separation, and wake growth. Airfoils are especially sensitive near sharp trailing edges and tight multielement gaps.

**Why it happens:**
Teams focus on the turbulence transport equations and treat wall distance and near-wall resolution as a mesh afterthought.

**How to avoid:**
Implement an exact or high-fidelity wall-distance method that handles sharp convex corners and multiple bodies correctly. Decide explicitly whether each mesh family is wall-resolved or wall-function-based, report y+ distributions, and validate on flat-plate and airfoil near-wake cases before trusting drag.

**Warning signs:**
Different wall-distance implementations change drag, y+ spans orders of magnitude on the same surface, multielement gap regions show nonphysical eddy-viscosity suppression, or skin friction is much less grid-converged than lift.

**Phase to address:**
Roadmap Phase 4 - Turbulence models, wall distance, and near-wall treatment.

---

### Pitfall 6: Overpromising what steady k-omega and SST can predict

**What goes wrong:**
The library appears to "support airfoils," and users infer that it can reliably predict laminar buckets, transition onset, deep stall, and massively separated post-stall flow. The API then returns precise numbers outside the model's validated envelope.

**Why it happens:**
Standard k-omega and SST are credible engineering models, so teams blur the line between "implemented" and "validated for this aerodynamic regime."

**How to avoid:**
Define a public validity envelope for v1. Benchmark only within cases that match fully turbulent steady-RANS assumptions, clearly distinguish tripped and transition-sensitive cases, and emit warnings when requested conditions are likely outside steady-RANS credibility.

**Warning signs:**
Agreement is good on one tripped benchmark but poor on smooth low-Re drag, stall angle shifts with sweep direction, post-stall solutions oscillate or depend strongly on initialization, or users must add ad hoc trip assumptions to match literature.

**Phase to address:**
Roadmap Phase 4 - Turbulence-model scope, and Phase 6 - Validation envelope and user-facing limits.

---

### Pitfall 7: Validation by cherry-picked polar matching instead of a verification-and-validation ladder

**What goes wrong:**
The solver matches one reference airfoil after tuning, but hidden bugs in fluxes, coefficient integration, turbulence sources, or wall-distance logic survive. Every new airfoil then needs more tuning.

**Why it happens:**
Greenfield teams jump straight to "Does this look like XFoil or experiment?" before they have conservation tests, verification cases, grid-convergence studies, and independent benchmark comparisons.

**How to avoid:**
Build a ladder: conservation and unit checks, simple laminar and turbulent verification cases, mesh-family studies, airfoil near-wake and multielement verification cases, then validation against experimental airfoil data with documented trip conditions and uncertainty. Require monotonic or at least explainable grid trends before any benchmark is considered passed.

**Warning signs:**
Only one benchmark is ever shown, drag agreement depends on one mesh recipe, no uncertainty or grid-sensitivity numbers are reported, or regressions are detected only after a full polar comparison.

**Phase to address:**
Roadmap Phase 5 - Verification harness and regression suite, then Phase 6 - Validation datasets and acceptance criteria.

---

### Pitfall 8: Coefficient conventions and API contracts that make results impossible to trust

**What goes wrong:**
The library returns scalars named lift, drag, Cx, and Cy, but axis conventions, angle-of-attack definition, reference area, per-unit-span assumptions, convergence status, and warnings are implicit. Consumers compare incompatible results without realizing it.

**Why it happens:**
API design is treated as a thin wrapper after solver work, so numerical provenance and aerodynamic conventions never become first-class objects.

**How to avoid:**
Design result types around provenance. Return the axis system, AoA definition, reference geometry, freestream state, mesh statistics, convergence classification, warning list, and resolved solver settings with every result. Make marginal or invalid runs explicit in the type system.

**Warning signs:**
Benchmark comparisons require sign flips or manual scaling, two clients interpret Cx/Cy differently, failed angles in a sweep disappear instead of returning diagnostics, or support requests cannot reproduce a run from the returned data.

**Phase to address:**
Roadmap Phase 1 - Domain conventions, and Phase 7 - Public API, diagnostics, and async execution.

---

### Pitfall 9: Warm-started polar sweeps that create path-dependent results

**What goes wrong:**
Sequential AoA sweeps look fast and smooth, but the polar depends on sweep direction, angle increment, or the last converged state. Near stall or with multi-element sections, the library can hide bifurcations behind a clean async API.

**Why it happens:**
Warm starts are an easy performance win, so they are added before the solver can detect branch changes, hysteresis, or weak convergence.

**How to avoid:**
Treat a sweep as an orchestration problem, not just a loop over single-angle solves. Persist per-angle histories, rerun suspect points from cold starts, compare isolated and swept solutions near regime changes, and surface path dependence in returned diagnostics.

**Warning signs:**
Up-sweeps and down-sweeps disagree, stall angle changes with angle increment, isolated single-angle runs disagree with sweep results, or the sweep becomes much more "stable" when diagnostics are suppressed.

**Phase to address:**
Roadmap Phase 8 - Polar sweep orchestration, warm-start policy, and branch detection.

## Technical Debt Patterns

Shortcuts that seem reasonable but create long-term problems.

| Shortcut | Immediate Benefit | Long-term Cost | When Acceptable |
|----------|-------------------|----------------|-----------------|
| One mesh recipe for every airfoil, Reynolds number, and angle range | Fastest way to get a demo running | Hidden mesh bias, unreliable drag, and repeated benchmark churn | Only for Phase 2 smoke tests, never for validation |
| Residual-only stop criteria | Very easy solver completion logic | False convergence, path-dependent sweeps, and hard-to-debug failures | Internal prototypes only |
| Returning only final coefficients from the public API | Minimal integration surface for the host app | No provenance, no trust, and no practical support path | Never for the production API |
| Tuning the solver until one reference polar matches | Quick visible progress | Overfit numerics and fragile behavior on the next geometry | Only as exploratory diagnosis, never as acceptance evidence |
| Treating multi-element support as "single airfoil plus extra loops" | Avoids early topology work | Broken tagging, wrong gap meshing, and bad wall distances | Never |

## Integration Gotchas

Common mistakes when connecting to external inputs, host code, and dependencies.

| Integration | Common Mistake | Correct Approach |
|-------------|----------------|------------------|
| SELIG and spline geometry import | Assume one closed loop and infer topology from point order alone | Use a topology-aware importer with explicit element separation, winding checks, and geometry normalization |
| Experimental and literature benchmark data | Compare against polars without storing trip state, Reynolds number, Mach number, reference axis, and uncertainty | Treat benchmark datasets as versioned assets with full test-condition metadata |
| .NET async host integration | Hide a long-running opaque solver behind `Task<Result>` with no cancellation, no progress, and shared mutable state | Use immutable case inputs, bounded concurrency, cancellation tokens, progress/diagnostic channels, and per-run isolation |
| Native linear algebra or meshing backends | Load DLLs from ambient search paths or let memory ownership leak across managed/native boundaries | Pin versions, use explicit absolute load paths, keep a narrow interop boundary, and make ownership deterministic |

## Performance Traps

Patterns that work at small scale but fail as usage grows.

| Trap | Symptoms | Prevention | When It Breaks |
|------|----------|------------|----------------|
| Rebuilding geometry search, wall distance, and boundary metadata for every angle in a sweep | Sweeps scale almost linearly with setup cost instead of solve cost | Cache normalized geometry artifacts and invalidate only when geometry actually changes | Usually noticeable above 20 angles or multiple concurrent sweeps |
| Reallocating sparse structures and large buffers every nonlinear iteration in managed code | GC pressure, long pauses, and solver time dominated by allocation rather than linear algebra | Reuse sparsity patterns, pool buffers, and separate assembly from topology construction | Usually severe above roughly 200k to 500k cells |
| Using uniformly fine meshes to compensate for poor refinement strategy | Runtime and memory explode while drag still refuses to converge | Use targeted clustering at LE/TE, wake, and multielement gaps plus nested grid families | Breaks quickly on multi-element cases or long sweeps |
| Serial all-or-nothing sweep execution | One bad angle discards all completed work and throughput collapses | Make sweeps resumable, checkpoint per-angle results, and isolate failures | Usually painful above 30 to 50 angles or batch study workflows |

## Security Mistakes

Domain-specific security issues beyond general application security.

| Mistake | Risk | Prevention |
|---------|------|------------|
| Accepting arbitrary geometry files and numeric settings without bounds | Pathological inputs can trigger mesher blowups, excessive memory use, or denial-of-service in the host application | Add strict preflight validation for point counts, tolerances, geometric degeneracy, and physical ranges |
| Loading native solver or meshing components from ambient `PATH` or temp locations | DLL hijacking or accidental execution of the wrong binary/library | Use explicit deployment locations, signature or checksum validation, and version pinning |
| Deserializing cached meshes or results with unsafe serializers | Code execution or corrupted engineering data entering trusted workflows | Use safe serializers, schema versioning, integrity checks, and provenance metadata |

## UX Pitfalls

Common user experience mistakes in this domain.

| Pitfall | User Impact | Better Approach |
|---------|-------------|-----------------|
| Returning clean coefficients even when the run stalled or oscillated | Users make engineering decisions from numerically untrustworthy output | Return status, warnings, and convergence evidence with every result |
| Hiding important defaults such as turbulence inflow assumptions, wall treatment, or reference quantities | Users cannot reproduce, compare, or trust results across runs | Echo the resolved case setup and domain conventions in the result object |
| Collapsing all failures into "did not converge" | Users cannot tell bad geometry from bad mesh from model limits | Use a failure taxonomy with targeted diagnostics and suggested next action |
| Making a sweep succeed only if every angle succeeds | One bad point destroys the usefulness of the whole study | Return per-angle outcomes and keep partial progress |

## "Looks Done But Isn't" Checklist

Things that appear complete but are missing critical pieces.

- [ ] **Geometry import:** Often missing multi-element topology, winding validation, and one explicit trailing-edge policy - verify the same shape imports identically across fixtures and preserves reference quantities.
- [ ] **Mesh generator:** Often missing nested grid families and y+/wake quality reporting - verify at least three related meshes can be generated automatically for the same case.
- [ ] **Core solver:** Often missing coefficient-based convergence, conservation checks, and terminal-state classification - verify a run cannot be marked successful on residuals alone.
- [ ] **Turbulence support:** Often missing exact wall distance and near-wall validation - verify flat-plate plus airfoil near-wake checks before trusting drag.
- [ ] **Validation:** Often missing trip-condition metadata, uncertainty, and separated-flow benchmarks - verify results are compared against documented test conditions, not generic literature screenshots.
- [ ] **Public API:** Often missing provenance, warnings, and partial-sweep recovery - verify a returned result is enough to reproduce and diagnose the run later.

## Recovery Strategies

When pitfalls occur despite prevention, how to recover.

| Pitfall | Recovery Cost | Recovery Steps |
|---------|---------------|----------------|
| Geometry normalization bug | MEDIUM | Freeze the failing geometry as a fixture, dump canonicalized geometry and tags, fix normalization, and add a non-regression import test |
| Non-credible mesh family | HIGH | Define a proper nested grid family, rerun grid studies, and recalibrate refinement rules around LE/TE, wake, and gaps |
| False convergence | MEDIUM | Reclassify the run, store histories, tighten convergence rules, and rerun suspect angles from cold starts |
| Low-Mach stiffness or dissipation | HIGH | Reduce scope to canonical low-Mach verification, change formulation or preconditioning, then return to airfoil cases only after stability is demonstrated |
| Wall-distance or y+ defect | HIGH | Visualize distance and y+ fields, compare against trusted verification cases, and audit sharp-corner and multi-body handling |
| Overfit validation | HIGH | Remove benchmark-specific tuning, rerun the full benchmark matrix, and publish grid sensitivity and uncertainty alongside results |
| Untrustworthy API output | MEDIUM | Version the result schema, add provenance and warnings, deprecate scalar-only endpoints, and keep backward compatibility only temporarily |

## Pitfall-to-Phase Mapping

How roadmap phases should address these pitfalls.

| Pitfall | Prevention Phase | Verification |
|---------|------------------|--------------|
| Geometry normalization that changes the aerodynamics | Phase 1 - Geometry ingestion and conventions | Canonical fixtures preserve loops, orientation, chord, area, and trailing-edge policy across import/export |
| Mesh validity mistaken for aerodynamic credibility | Phase 2 - Mesh generation and quality controls | Nested meshes show stable Cp, CL, and CD trends without hand-editing |
| False convergence from residuals alone | Phase 3 - Core solver numerics and convergence logic | Residual, force, and conservation checks agree on canonical steady cases |
| Low-Mach formulation instability or excess dissipation | Phase 3 - Low-Mach/compressible numerics | Low-Mach verification cases converge with acceptable scheme sensitivity |
| Wall-distance, y+, and near-wall treatment sensitivity | Phase 4 - Turbulence and wall treatment | Flat-plate, near-wake, and sharp-corner checks pass with consistent wall-distance behavior |
| Overpromising steady k-omega and SST | Phase 6 - Validation envelope and limits | Public docs and runtime warnings clearly bound the credible operating regime |
| Missing verification-and-validation ladder | Phase 5 and Phase 6 - Verification plus validation | Regression suite covers verification cases, validation cases, and grid-sensitivity reporting |
| Untrustworthy coefficient conventions and API contracts | Phase 7 - Public API and diagnostics | Every result carries enough metadata to reproduce and correctly interpret the run |
| Warm-started sweeps causing path dependence | Phase 8 - Sweep orchestration and robustness | Up-sweep, down-sweep, and cold-start spot checks stay within defined tolerances or raise warnings |

## Sources

- Project context: `D:/Agents/CustomFoilSolver/.planning/PROJECT.md`
- NASA / TMBWG Turbulence Modeling Resource home and verification philosophy: https://tmbwg.github.io/turbmodels/index.html
- TMR 2D NACA 0012 validation case: https://tmbwg.github.io/turbmodels/naca0012_val.html
- TMR 2D NACA 0012 numerical-analysis case: https://tmbwg.github.io/turbmodels/naca0012numerics_val.html
- TMR 2D NACA 4412 trailing-edge separation case: https://tmbwg.github.io/turbmodels/naca4412sep_val.html
- TMR 2D multielement airfoil verification case: https://tmbwg.github.io/turbmodels/multielementverif.html
- TMR Spalart-Allmaras implementation notes on exact wall distance and sharp convex corners: https://tmbwg.github.io/turbmodels/spalart.html
- NASA NPARC tutorial on CFD verification and validation: https://www.grc.nasa.gov/www/wind/valid/tutorial/tutorial.html
- SU2 solver setup and convergence criteria: https://su2code.github.io/docs_v7/Solver-Setup/
- SU2 physical definition and low-Mach formulation notes: https://su2code.github.io/docs_v7/Physical-Definition/
- SU2 convective-scheme guidance and low-Re drag sensitivity: https://su2code.github.io/docs_v7/Convective-Schemes/
- SU2 low-Mach solver paper: https://su2code.github.io/documents/AIAA-2018-3111.pdf
- OpenFOAM wall-function documentation: https://doc.openfoam.com/2212/tools/processing/models/turbulence/ras/wall-functions/
- OpenFOAM kOmegaSST documentation and near-wall notes: https://www.openfoam.com/documentation/guides/latest/api/classFoam_1_1RASModels_1_1kOmegaSST.html
- OpenFOAM turbulent flat-plate verification note on y+ sensitivity: https://doc.openfoam.com/2312/examples/verification-validation/turbulent/flat-plate-zpg/

---
*Pitfalls research for: Greenfield 2D airfoil CFD mesher and solver library*
*Researched: 2026-03-10*
