# Phase 7: Polar Sweeps and Robust Batch Execution - Research

**Researched:** 2026-03-12
**Domain:** Reliable host-facing angle sweeps with warm-start reuse, preserved failed points, and derived polar output on top of the Phase 6 async facade
**Confidence:** HIGH for contract evolution, batch orchestration, and reuse boundaries; MEDIUM for the exact shape-preserving interpolation and selective path-dependence check policy

<user_constraints>
## User Constraints (from CONTEXT.md)

### Batch behavior
- Point-level failures should not abort the entire sweep.
- Geometry rejection, mesh rejection, caller cancellation, and internal faults remain sweep-level hard stops.
- Completed points must stay preserved and visible even when later points fail.

### Warm-start and ordering
- The sweep request should expose explicit order or sort control, with automatic sorting enabled by default.
- Returned point results must remain in the original requested angle order even when execution order differs.
- Warm starts should reuse only the last converged point; failed points must never seed later runs.

### Result shape
- The final sweep surface should be one mixed-result envelope instead of the current `Completed` versus `Aborted` split.
- Each point should carry richer in-memory detail than the thin Phase 6 contract, but not full mesh or field snapshots.
- The returned polar should interpolate failed angles and expose which points truly converged versus which were interpolated.
- Default interpolation should be shape-preserving, not plain linear unless the implementation needs a documented fallback.

### Scope boundary
- Full per-point solution snapshot export is deferred and must not be pulled into Phase 7.
- The phase must improve throughput through reuse without hiding path dependence or weak convergence.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| `SWEP-01` | User can run an angle-of-attack sweep at a fixed speed and working medium | Evolve the Phase 6 sweep request into an explicit batch policy surface, keep one prepared setup per sweep, and add a robust point-execution runner that can continue through point failures. |
| `SWEP-02` | User can receive a polar containing per-angle aerodynamic coefficients and solve status | Add a mixed-result sweep envelope with ordered point records plus a derived polar layer that distinguishes converged values from interpolated values. |
| `SWEP-03` | User can keep completed sweep points even when one or more angles fail to converge | Replace the current first-failure abort contract with persisted per-point results, explicit point statuses, and batch-level hard-stop rules only for setup, cancellation, or internal faults. |
</phase_requirements>

## Summary

Phase 6 deliberately stopped at a thin sweep boundary. `CustomFoilSolverFacade.RunPolarAsync(...)` currently prepares geometry, mesh, and topology once, then rebuilds a `SimulationCase` and `TurbulentRunRequest` per angle and aborts on the first rejected or non-success point. That means the public host surface still cannot satisfy any of the actual Phase 7 requirements, because it discards successful earlier points, exposes no batch policy, and returns no derived polar object.

The codebase already provides the right reuse boundary for a real sweep runner: `PreparedRunArtifacts` holds accepted geometry, accepted mesh, and the compact `ControlVolumeMesh`, so those upstream artifacts can stay fixed across the batch. The missing piece is runtime-state reuse across angles. `TurbulentFlowSolver` has a real `Restart(...)` path and exposes `TurbulentRestartHandle`, but that handle is tied to the original `TurbulentRunRequest` and therefore to the original freestream angle. A true Phase 7 warm-start policy needs a new seed abstraction, or an expanded solver entrypoint, that can carry fields and turbulence state across a changed-angle request on the same topology without pretending it is the same run being resumed.

That gap is the key planning constraint. Warm-start reuse in Phase 7 should be built on the existing restart-state infrastructure, not by inventing a second informal solver cache in the host facade. The host layer should decide which prior converged point seeds the next angle. The numerics layer should own how a new `SimulationCase` plus a previous converged state are reconciled into a legitimate new run.

The second major finding is contract evolution. `PolarSweepRequest` already composes the right leaf contracts, but it has no policy fields for execution order, retry mode, or path-dependence checks. `PolarSweepRunResult` is still the Phase 6 abort-only shape. Phase 7 therefore needs contract work first, not just orchestration work: a sweep request with explicit batch-policy knobs, a per-point status record that can preserve successful, rejected, and failed runtime points uniformly, and one top-level batch result that can carry both ordered point data and the derived polar.

The third major finding is interpolation. There is no existing interpolation or spline utility anywhere in `src/`. That means the shape-preserving spline requirement should be planned as a small in-repo utility rather than as a hidden dependency decision during implementation. The safest default is a monotone or shape-preserving cubic interpolant over converged anchors, with documented fallback behavior when there are too few anchors for a cubic segment. The recommended fallback is: use shape-preserving spline when three or more converged anchors are available, fall back to linear interpolation when exactly two converged anchors bound the requested angle, and never extrapolate outside the outermost converged anchors. Any point that cannot be filled under those rules stays explicitly non-converged and non-interpolated in the derived polar. The important planning point is not the exact formula name; it is that interpolated values must be explicitly marked and must not silently replace point-level failures in the ordered batch record.

The fourth major finding is path dependence. The user explicitly does not want throughput improvements to hide weak convergence or order sensitivity. The current code already exposes enough evidence to build lightweight checks: per-point `SingleRunOutcome` carries termination evidence, residual history, force history, and provenance, and the batch runner will know actual execution order versus requested order. What does not exist yet is a policy for verifying that warm-start reuse did not materially distort a result. Planning should therefore freeze a selective replay strategy instead of leaving it subjective. The recommended default is to cold-replay three categories of converged points after the main sweep: the first point that actually used a warm-start seed, the last converged point in execution order, and any converged point executed immediately after a failed point. A path-dependence warning should trigger when the replay changes terminal status or when `max(abs(delta Cx), abs(delta Cy)) > 0.005`.

**Primary recommendation:** split Phase 7 into two sequential plans. `07-01` should establish the new sweep request and result contracts, add the warm-start-capable batch runner, and persist ordered per-angle results even when failures occur. `07-02` should then layer on the derived polar object, shape-preserving interpolation, and selective path-dependence diagnostics once the persisted point record is stable.

## Existing Assets

### Reusable
| Asset | Current role | Planning implication |
|-------|--------------|---------------------|
| `PreparedRunArtifacts` | Freezes accepted geometry, mesh, and topology reuse | This remains the correct safe batch setup boundary. |
| `CustomFoilSolverFacade.RunPolarAsync(...)` | Current thin sequential sweep loop | Good starting point for the new batch runner, but its abort-on-first-failure contract must be replaced. |
| `TurbulentRestartHandle` and `TurbulentFlowSolver.Restart(...)` | Restart same-request turbulent runs | Strong foundation for cross-angle warm starts, but the handle is currently too request-specific. |
| `SingleRunOutcome` | Carries point status, evidence, provenance, warnings, and outputs when converged | Best advanced-detail payload for per-angle sweep points. |
| `SolverProgress` | Shared milestone progress shape with optional sweep point metadata | Already supports point metadata, so planning should extend rather than replace it. |

### Missing
| Missing piece | Why it matters |
|--------------|----------------|
| Cross-angle warm-start seed abstraction | Required to reuse a converged point on a new angle without abusing `Restart(...)`. |
| Mixed-result batch envelope | Required to preserve successful points and failed points together. |
| Derived polar DTO and interpolation utility | Required for `SWEP-02` because ordered point records alone are not the returned polar. |
| Path-dependence status surface | Required to make reuse transparent rather than opaque. |

## Architecture Patterns

### Pattern 1: Mixed-result sweep envelope above ordered per-angle records
**What:** Replace the Phase 6 `Completed` versus `Aborted` union with one batch result that always contains ordered point records, a batch terminal summary, and, after 07-02, a derived polar.

**Why:** The phase requirements are about preserving completed points and returning a polar even when some angles fail. That is impossible with the Phase 6 contract shape.

### Pattern 2: Request-order presentation, execution-order provenance
**What:** Keep per-angle results in the caller's original requested order, but carry execution index, execution order policy, and warm-start source metadata on each point or in a related execution record.

**Why:** This is the cleanest way to satisfy both user constraints: host-facing stability and visible path dependence.

### Pattern 3: Warm-start from last converged point only
**What:** The batch runner should track the most recent converged point and pass a numerics seed from that point into the next eligible angle. Failed or rejected points break the immediate reuse chain but do not wipe out the last converged seed.

**Why:** This matches the locked Phase 7 context and avoids poisoning later runs with unstable states.

### Pattern 4: Shape-preserving derived polar layered above point truth
**What:** Treat ordered per-angle point results as the source of truth. Build a separate derived polar from that data, using converged anchors and explicit interpolated flags.

**Why:** Failed points must stay visible as failed. Interpolation is a convenience layer, not a rewrite of run history.

### Pattern 5: Selective path-dependence replay
**What:** Add a documented replay or comparison policy for selected converged points so the batch can report whether warm-started results appear materially order-sensitive.

**Why:** Full duplicate replay of every angle is expensive and unnecessary. No replay at all hides path dependence.

## Don't Hand-Roll

| Problem | Don't build | Use instead | Why |
|---------|-------------|-------------|-----|
| Cross-angle reuse | Ad hoc host-side caches of fields or mutable solver internals | A numerics-owned warm-start seed or replay handle derived from `TurbulentSolveState` | Keeps state compatibility rules in the solver layer. |
| Final polar surface | Only an ordered list of point results | Ordered point truth plus a derived polar object | The user explicitly wants both point status and a polar. |
| Failure preservation | A second "failed points" side list | One ordered per-angle record surface | Request-order completeness matters. |
| Interpolation | Silent filling inside the point record itself | Explicit derived interpolation layer with flags | Failed versus interpolated values must remain distinguishable. |
| Path checks | Full rerun of every angle by default | Selective replay policy with surfaced provenance | Keeps cost bounded while still exposing order sensitivity. |

## Common Pitfalls

### Pitfall 1: `TurbulentRestartHandle` is not yet a cross-angle warm-start API
It carries the original `TurbulentRunRequest`, so using it directly for a different angle would blur "resume the same run" and "seed a new run." Planning must account for a new seed abstraction or an adapted solver entrypoint.

### Pitfall 2: The current host tests lock abort-only semantics
`PolarSweepAsyncTests` and `ResultContractTests` currently assert `Completed` or `Aborted`. Phase 7 implementation will need deliberate contract rewrites and test replacement, not just additive behavior.

### Pitfall 3: There is no interpolation utility in the repo
If planning leaves interpolation unspecified, the executor will be forced to make a math and dependency decision inside implementation. That should be frozen up front.

### Pitfall 4: Request order and execution order can diverge invisibly
If the sweep sorts angles by default but the result loses execution provenance, the batch will hide the very path dependence the user wants surfaced.

### Pitfall 5: Retry mode can accidentally mask weak convergence
Retrying a failed point is allowed by context, but only as explicit caller policy. Hidden cold retries would make runtime status harder to interpret.

## Planning Guidance

### Recommended `07-01` scope
- Expand `PolarSweepRequest` with explicit execution-order or sort control and explicit retry policy.
- Replace the abort-only `PolarSweepRunResult` with a persisted per-angle result surface and batch-level terminal metadata.
- Add the minimum numerics seed abstraction needed to warm-start a changed-angle run on the same topology from a prior converged point.
- Implement the batch runner so it:
  - prepares geometry, mesh, and topology once,
  - executes angles by the chosen execution policy,
  - keeps returned points in requested order,
  - continues after point-level failure,
  - seeds only from the last converged point,
  - records execution provenance and retry provenance.
- Freeze these semantics with host tests and any numerics tests needed for the new seed abstraction.

### Recommended `07-02` scope
- Add the derived polar DTO and shape-preserving interpolation utility.
- Define documented fallback behavior when there are too few anchors for spline interpolation: shape-preserving spline with three or more anchors, linear with exactly two anchors, and no extrapolation outside the converged envelope.
- Add explicit converged-versus-interpolated marking for the returned polar.
- Add selective path-dependence diagnostics using a fixed replay set: the first warm-started converged point, the last converged point, and any converged point immediately after a failed point.
- Use terminal-status mismatch or `max(abs(delta Cx), abs(delta Cy)) > 0.005` as the default path-dependence warning threshold.
- Update docs and tests so the final Phase 7 surface is locked: mixed-status point records, derived polar, interpolation flags, and path-dependence reporting.

### Minimum useful verification
- A host integration test proving completed points are retained when a middle point fails.
- A host integration test proving the returned point order matches the requested angle order even when execution order is sorted differently.
- A warm-start test proving later points can seed from the last converged point and that failed points do not become seeds.
- A batch-boundary test proving geometry rejection, mesh rejection, cancellation, and injected internal faults remain sweep-fatal instead of being stored as ordinary retained points.
- A derived polar test proving interpolated values are marked, sparse-anchor fallback is explicit, and no extrapolation occurs outside the converged envelope.
- A path-dependence test proving the documented replay set and `Cx` or `Cy` delta threshold can surface a warning or metadata change when replay detects materially different results.

## Sources

- `D:/Agents/CustomFoilSolver/.planning/phases/07-polar-sweeps-and-robust-batch-execution/07-CONTEXT.md`
- `D:/Agents/CustomFoilSolver/.planning/ROADMAP.md`
- `D:/Agents/CustomFoilSolver/.planning/REQUIREMENTS.md`
- `D:/Agents/CustomFoilSolver/.planning/STATE.md`
- `D:/Agents/CustomFoilSolver/docs/library-api-conventions.md`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Contracts/PolarSweepRequest.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Contracts/PolarSweepRunResult.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Contracts/SingleCaseSolveResult.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Pipeline/PreparedRunArtifacts.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Progress/SolverProgress.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Cases/Contracts/TurbulenceRunContracts.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Solvers/TurbulentSolveState.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Tests/PolarSweepAsyncTests.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Tests/Progress/SolverProgressTests.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Tests/ResultContractTests.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs`

## Metadata

**Confidence breakdown:**
- Mixed-result batch contract: HIGH
- Warm-start architecture boundary: HIGH
- Request-order versus execution-order provenance: HIGH
- Shape-preserving interpolation utility: MEDIUM
- Selective path-dependence replay policy: MEDIUM

**Research date:** 2026-03-12
**Valid until:** 2026-06-12
