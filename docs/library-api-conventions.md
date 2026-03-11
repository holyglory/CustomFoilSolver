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

## Cancellation Semantics

Cancellation uses standard .NET `CancellationToken` behavior. When cancellation is requested during setup or solve work, the API propagates `OperationCanceledException` rather than manufacturing a canceled result DTO.

Phase 6 routes one shared token through:

- geometry-to-mesh setup in the host facade
- mesh refinement in `SectionMesher`
- topology conversion in `ControlVolumeMesh`
- steady warm-start iterations
- turbulence iterations

## Advanced Detail

`SingleRunOutcome` remains advanced detail on the host surface. The primary host contract is `SingleCaseSolveResult`, not raw numerics DTOs.
