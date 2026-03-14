# Library API Conventions

## Phase 6 Single-Case Surface

`ICustomFoilSolver.RunSingleAsync(...)` is the primary host-facing entrypoint for .NET callers. It accepts one high-level `SingleCaseSolveRequest`, optional milestone progress through `IProgress<SolverProgress>`, and a standard `CancellationToken`.

The public single-case result is stage-aware:

- `SingleCaseSolveResult.GeometryRejected` returns the full geometry import result and diagnostics.
- `SingleCaseSolveResult.MeshRejected` returns the accepted geometry plus the mesh rejection result.
- `SingleCaseSolveResult.CaseRejected` returns the accepted geometry, accepted mesh, and case-preflight diagnostics.
- `SingleCaseSolveResult.Completed` returns runtime status, optional converged outputs, merged warnings, and optional advanced `SingleRunOutcome` detail.

Normal domain failures use typed result branches. Exceptions are reserved for programmer misuse, internal faults, and cancellation.

## Progress Semantics

Single-case execution is milestone-based rather than per-iteration. Phase 6 freezes this stage order:

1. `ImportingGeometry`
2. `GeneratingMesh`
3. `ValidatingCase`
4. `Solving`
5. `AssemblingResult`

`CompletedMilestones` advances as `1..5` and `TotalMilestones` stays `5` for the entire single-case run.

For `RunPolarAsync(...)`, the same stage model is reused. Geometry import and mesh generation report without point metadata, then each angle reports `ValidatingCase`, `Solving`, and `AssemblingResult` with `SweepPointIndex`, `SweepPointCount`, and `AngleOfAttackDegrees`.

## Cancellation Semantics

Cancellation uses standard .NET `CancellationToken` behavior. When cancellation is requested during setup or solve work, the API propagates `OperationCanceledException` rather than manufacturing a canceled result DTO.

Phase 6 routes one shared token through:

- geometry-to-mesh setup in the host facade
- mesh refinement in `SectionMesher`
- topology conversion in `ControlVolumeMesh`
- steady warm-start iterations
- turbulence iterations

`RunPolarAsync(...)` reuses the same token path for every angle in the sweep.

## Advanced Detail

`SingleRunOutcome` remains advanced detail on the host surface. The primary host contract is `SingleCaseSolveResult`, not raw numerics DTOs.

## Phase 7 Sweep Surface

`ICustomFoilSolver.RunPolarAsync(...)` now exposes the final Phase 7 mixed-result sweep surface:

- one accepted geometry, one accepted mesh, and one compact topology are prepared per sweep
- each angle still gets its own `SimulationCase` and `TurbulentRunRequest`
- `PolarSweepRequest` carries explicit execution-order, warm-start, and retry policy controls
- returned `PolarSweepRunResult.Points` are always stored in original request order, even when execution order is sorted for warm starts
- point records preserve the final typed single-case result plus execution provenance such as execution index, attempt count, warm-start source metadata, and optional path-dependence replay diagnostics

The default Phase 7 sweep policy is:

- sort by angle of attack before execution
- reuse only the most recent converged point as a warm-start seed
- never seed from a failed point
- retry only warm-started runtime failures, using one cold rerun before the point is finalized

Sweep-fatal boundaries remain explicit:

- geometry rejection returns `PolarSweepRunResult` with `SetupFailure = GeometryRejected`
- mesh rejection returns `PolarSweepRunResult` with `SetupFailure = MeshRejected`
- caller cancellation still throws `OperationCanceledException`
- internal solver faults still propagate as exceptions

## Derived Polar

`PolarSweepRunResult.Polar` is layered above the retained point truth rather than replacing it. Each returned polar point is aligned to the original requested angle list and is marked as one of:

- `Converged` when the point itself solved successfully
- `Interpolated` when the point failed but can be reconstructed from converged anchors
- `Unavailable` when interpolation is not justified

Interpolation is bounded and explicit:

- three or more converged anchors use the project-local shape-preserving spline
- exactly two converged anchors use linear interpolation
- no extrapolation is performed beyond the outermost converged anchors

## Path Dependence

Warm-start throughput improvements remain visible rather than hidden. The sweep performs selective cold replays after the main retained-point run:

- the first warm-started converged point
- the last converged point
- any converged point immediately after a failed point

The replay result is attached to the point record as `PathDependence`. A warning is raised when the replay terminal status differs from the retained point or when `max(abs(delta Cx), abs(delta Cy)) > 0.005`.

## Phase 8 Benchmark Surface

`ICustomFoilSolver.RunBenchmarkCaseAsync(...)` is an additive host entrypoint for shipped benchmark cases. Callers pass only the checked-in benchmark `caseId`; the library loads the exact reference pedigree, published-condition mapping, geometry fixture, mesh preset, turbulence model, and iteration cap from the shipped benchmark catalog.

The benchmark surface reuses the same geometry import, meshing, case-preflight, and turbulence-solve pipeline as ordinary solves. It does not create a benchmark-only solver mode.

`BenchmarkCaseRunResult` keeps the review contract explicit:

- `BenchmarkCase` carries source pedigree, gate mode, gate rationale, and declared tolerances
- `ReferenceData` keeps the checked-in point-level public-source traceability
- `Conditions` echoes published Mach/Reynolds inputs, the resolved runtime speed, achieved runtime Mach/Reynolds values, and the explicit reference chord
- `Points` provide one typed `BenchmarkPointReview` per declared alpha with expected runtime status, actual observed status, in-memory runtime detail, comparison outputs, and per-metric tolerance review

Current shipped public-reference cases remain `ReportOnly`. A point can still return `Passed` or `ToleranceExceeded`, but Phase 8 does not claim promotion to `Blocking`.

`BenchmarkArtifactWriter` is the optional projection layer for benchmark review artifacts. JSON, Markdown, and CSV outputs are derived from the same `BenchmarkCaseRunResult` payload rather than recomputing gate semantics in a second reporting path.

## Phase 14 Ordinary Visualization Surface

`ICustomFoilSolver.RunSingleVisualizationAsync(...)` is the explicit ordinary-case solve-plus-visualization workflow.

- It accepts one `SingleCaseVisualizationRequest`.
- The request wraps the existing `SingleCaseSolveRequest` rather than widening `RunSingleAsync(...)`.
- Visualization quality is controlled through `VisualizationRequestOptions`, which exposes a small preset family plus optional grid overrides.
- Successful runs return typed sampled visualization data, written artifact paths, realized quality metadata, aerodynamic outputs, warnings, and advanced solve detail.
- Non-converged runs return a typed `NotConverged` branch with explicit status, warnings, advanced detail, and the realized requested quality contract.

Phase 14 keeps visualization explicitly opt-in. The default `RunSingleAsync(...)` contract remains the lean solve surface.

## Phase 14 Benchmark Visualization Surface

`ICustomFoilSolver.ExportBenchmarkVisualizationAsync(...)` remains the promoted benchmark visualization path, but it now accepts the same quality contract as the ordinary visualization surface:

- `caseId`
- `outputRoot`
- optional `VisualizationRequestOptions`
- optional `IProgress<SolverProgress>`
- `CancellationToken`

Benchmark packaging still differs only in grouping and metadata. It should continue to use the same underlying visualization core as ordinary solved cases.

## Phase 9 Convergence Surface

`ICustomFoilSolver.RunBenchmarkConvergenceAsync(...)` is the additive host entrypoint for benchmark convergence evidence. Callers still pass only the shipped benchmark `caseId`; the library derives the strict four-level family from the source-owned benchmark catalog and returns one `BenchmarkConvergenceStudyResult`.

The convergence result keeps both raw and reviewed evidence visible:

- `Levels` preserve the level-by-level execution payload, mesh fingerprint, cell count, and point reviews.
- `Verdict` and `Reasons` provide the compact case-level readiness decision.
- `Angles` expose per-angle runtime-status stability and metric diagnostics.
- `Metrics` expose one cross-angle summary each for `Lift`, `Drag`, `Cx`, and `Cy`.

Phase 9 readiness stays intentionally narrow:

- `Ready` means candidate for later promotion review only.
- `Inconclusive` means the study is reviewable but not promotion-grade.
- `Failed` means the study does not provide trustworthy convergence evidence.

`Ready` does not automatically promote any benchmark case to `Blocking`.

`BenchmarkConvergenceArtifactWriter` is the optional projection layer for convergence review outputs. JSON, Markdown, CSV, and SVG plots are derived from the same `BenchmarkConvergenceStudyResult` payload rather than recalculating verdict semantics in a second reporting path.

## Progress Semantics

Progress remains milestone-based. Sweep point updates carry both request-order metadata (`SweepPointIndex`, `SweepPointCount`, `AngleOfAttackDegrees`) and execution-order metadata (`SweepExecutionIndex`, `SweepAttemptNumber`) so sorted execution, retries, and warm-start path dependence are visible during long-running sweeps.
