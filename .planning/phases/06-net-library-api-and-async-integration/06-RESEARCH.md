# Phase 6: .NET Library API and Async Integration - Research

**Researched:** 2026-03-12
**Domain:** Host-facing async .NET 10 facade over the current synchronous geometry -> meshing -> case -> numerics pipeline
**Confidence:** HIGH for single-case boundary, request layering, and cancellation seams; MEDIUM for the exact minimal sweep boundary

<user_constraints>
## User Constraints (from CONTEXT.md)

### Host API surface
- The primary host surface should be one reusable facade-style solver service rather than exposing geometry, meshing, and numerics orchestration directly.
- That facade should be the home for both single-case and future sweep-oriented async entrypoints.
- Exact naming is open, but the facade pattern is not.

### Request and result shape
- The primary async API should accept a high-level host request instead of forcing callers to build `SimulationCase` or `TurbulentRunRequest` directly.
- The primary result should be host-friendly and typed, while still allowing optional access to richer diagnostics, provenance, and advanced detail from the current numerics surface.
- `SingleRunOutcome` should not be the only public host result shape.

### Validation and failure contract
- Invalid geometry, rejected meshing, and rejected case preflight should return typed rejected results, not ordinary runtime exceptions.
- Exceptions remain for programmer misuse, broken invariants, or internal faults.
- Stalled, diverged, and iteration-limit outcomes stay typed runtime results, not exceptions.

### Cancellation and progress
- Use standard .NET cancellation semantics with `CancellationToken` and `OperationCanceledException`.
- Do not invent a normal typed canceled result for the primary path.
- Progress should stay milestone-level, not per-iteration streaming.
- Progress should map to the major pipeline stages clearly enough for host UI or logging.

### Phase boundary
- Phase 6 exposes the async host boundary.
- Phase 7 still owns robust sweep behavior: warm-start policy, restart reuse strategy, partial-failure preservation policy, path-dependence handling, and batch hardening.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| `API-01` | User can launch a single-case solve asynchronously from a .NET 10 application | Add a facade project that wraps the current synchronous pipeline inside a task-based host API without rewriting the kernel to `async`. |
| `API-02` | User can launch a polar sweep asynchronously from a .NET 10 application | Add a minimal sweep entrypoint on the same facade, but keep it a thin orchestrator over the single-case runner and defer warm-start and robust failure policy to Phase 7. |
| `API-03` | User can cancel an in-flight solve or sweep | Thread `CancellationToken` through stage boundaries and the steady/turbulent iteration loops; `Task.Run` alone is not enough. |
| `API-04` | User can consume typed in-memory results without managing external case directories or command-line tools | Keep the host result surface fully in-memory and stage-aware, reusing the existing typed geometry, mesh, case, and numerics contracts instead of shelling out or creating disk-backed workflow objects. |
</phase_requirements>

## Summary

The current codebase already has almost the entire host pipeline in typed synchronous pieces. Geometry import returns `GeometryImportResult` from `GeometryImporter.Import(...)`, meshing returns `MeshGenerationResult` from `SectionMesher.Generate(...)`, case preflight returns `SimulationCasePreflightResult` from `SimulationCase.TryCreate(...)`, and numerics returns `SingleRunOutcome` from `TurbulentFlowSolver.RunSingle(...)`. What does not exist yet is the one host-facing composition layer that owns request composition, async offloading, cancellation, progress, and typed rejected results across the whole pipeline.

The best Phase 6 boundary is therefore not "make numerics async." It is "add a new top-level facade project that composes the existing synchronous pipeline." Putting that facade into `CustomFoilSolver.Cases` or `CustomFoilSolver.Numerics` would force the wrong dependency direction and blur the line between domain contracts and host orchestration. A new host package such as `src/CustomFoilSolver` or `src/CustomFoilSolver.Api` should reference the existing four domain projects and own only orchestration, host DTO composition, progress reporting, and async wrappers.

The second planning-critical point is request layering. The codebase already has several good host-ready leaf contracts: `GeometryImportRequest`, `MeshGenerationPreset`, `MeshGenerationOverrides`, `MeshOperatingPointHint`, `WorkingMediumDefinition`, `FreestreamDefinition`, `TurbulenceModelKind`, `TurbulenceInitializationPolicy`, and `TurbulentFlowSolverOptions`. Phase 6 should compose those into high-level single-case and sweep requests instead of cloning them into a new mirror type system. The main host request needs to lift the orchestration boundary, not re-litigate every domain field.

The third planning-critical point is result layering. `SingleRunOutcome` is already a strong runtime numerics envelope, but it starts too late in the pipeline because it cannot represent geometry rejection, meshing rejection, or case-preflight rejection. Phase 6 should therefore add a stage-aware host result union above the existing contracts. Rejected branches should preserve the current stage-local result objects and diagnostics. The completed branch can expose a thin host-facing wrapper plus optional advanced access to the underlying `SingleRunOutcome`.

The fourth planning-critical point is cancellation. The current hot path is fully synchronous and CPU-bound. Wrapping it in `Task.Run` will make the host call awaitable, but it will not make mid-flight cancellation real unless `CancellationToken.ThrowIfCancellationRequested()` is added in the right places. The minimum honest seams are: before and after geometry import, between the major meshing stages, before and after control-volume topology conversion, inside `SteadyFlowSolver.RunCore(...)` because warm start is part of every turbulence run, and inside `TurbulentFlowSolver.RunCore(...)` on each iteration. Without those hooks, `API-03` is only cosmetic.

The final planning-critical point is the Phase 6 versus Phase 7 sweep boundary. The repo already contains an internal naive sweep loop in `ValidationBenchmarkHarness.RunCase(...)`, which rebuilds a case per angle and runs the single-case solver in sequence. That proves a minimal sweep orchestration shape is easy to expose. What should stay out of Phase 6 is the hard part: warm starts, restart reuse, partial-result preservation policy, resume/checkpoint behavior, path-dependence checks, and robust batch heuristics. If planning wants a strict boundary, the Phase 6 sweep should abort on the first rejected or non-success point and return a typed sweep-aborted result. Phase 7 can then add keep-going and per-angle retention policy explicitly.

**Primary recommendation:** plan Phase 6 around `(06-01) the new host facade project, public single-case contract family, and orchestration backbone`, `(06-02) honest cancellation seams plus frozen single-case progress and API conventions`, and `(06-03) the minimal sweep entrypoint that reuses prepared setup but still defers warm-start and robust batch policy to Phase 7`.

## Standard Stack

### Core
| Library / Component | Version | Purpose | Why Standard |
|---------------------|---------|---------|--------------|
| New top-level host project (`CustomFoilSolver` or `CustomFoilSolver.Api`) | new in Phase 6 | Public facade, host request/result DTOs, async wrappers, progress, cancellation orchestration | Keeps host orchestration above the domain libraries and avoids circular dependencies. |
| `System.Threading.Tasks.Task` | .NET 10 BCL | Task-based async host surface over the synchronous kernel | The pipeline is CPU-bound and synchronous today; task-based orchestration is the smallest honest host adaptation. |
| `CancellationToken` | .NET 10 BCL | Standard cooperative cancellation | Matches the locked Phase 6 cancellation decision and avoids custom cancel result semantics. |
| `IProgress<T>` | .NET 10 BCL | Milestone-level host progress reporting | Fits the locked "milestone progress, not per-iteration streaming" requirement. |
| `CustomFoilSolver.Geometry` | current repo | Geometry import and validation | Already exposes a typed accepted/rejected result surface. |
| `CustomFoilSolver.Meshing` | current repo | Mesh generation and diagnostics | Already exposes a typed accepted/rejected result surface. |
| `CustomFoilSolver.Cases` | current repo | Medium, freestream, case preflight, and turbulence-request leaf contracts | Already owns validated host-facing flow setup concepts. |
| `CustomFoilSolver.Numerics` | current repo | Synchronous trusted single-run execution and runtime outcomes | Already exposes the core synchronous solver boundary through `RunSingle(...)`. |

### Supporting
| Library / Asset | Version | Purpose | When to Use |
|-----------------|---------|---------|-------------|
| Existing xUnit test projects | current repo | Async facade tests, cancellation tests, progress-order tests, and sweep-boundary tests | Follow the same semantic, machine-readable verification style used in earlier phases. |
| `NumericsTestCaseFactory` | current repo | Example of full pipeline composition in tests | Use as a clue for the current orchestration order, not as public API. |
| `ValidationBenchmarkHarness` | current repo | Example of a minimal sequential sweep loop | Use as a scope guard for what Phase 6 can expose thinly and what Phase 7 must harden. |
| Existing docs under `docs/` | current repo | Frozen conventions for geometry, meshing, flow, and single-run outputs | Reuse these instead of redefining domain semantics in the new host layer. |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| New top-level host project | Put the facade into `CustomFoilSolver.Cases` or `CustomFoilSolver.Numerics` | Faster to type, but it pushes orchestration into the wrong layer and tightens coupling between host API and domain internals. |
| Task-based outer orchestration | Make geometry, meshing, and numerics methods deeply `async` | Much larger churn, no real gain for CPU-bound code, and higher risk in the hot solver path. |
| Reusing current leaf contracts inside host requests | Creating a new mirror DTO catalog for medium, preset, model, and diagnostics | Adds churn and mapping code without solving a real host problem. |
| Stage-aware result union above current contracts | Flatten every diagnostic and result into one giant host DTO | Simpler for one consumer, but it loses stage semantics and duplicates well-tested contracts. |
| Minimal strict sweep in Phase 6 | Pull forward warm-start and partial-failure retention now | Better end-user ergonomics, but it steals Phase 7's hardest policy work into the API phase. |

## Architecture Patterns

### Pattern 1: New Host Facade Above the Existing Synchronous Pipeline
**What:** Add one public solver facade in a new top-level project that composes the current synchronous pipeline in order:
`GeometryImporter.Import -> SectionMesher.Generate -> SimulationCase.TryCreate -> TurbulentFlowSolver.RunSingle`.

**When to use:** For all public Phase 6 host execution entrypoints.

**Why:** The codebase already has trustworthy synchronous building blocks. The missing piece is orchestration, not kernel capability.

**Example:**
```csharp
public interface ICustomFoilSolver
{
    Task<SingleCaseSolveResult> RunSingleAsync(
        SingleCaseSolveRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<PolarSweepRunResult> RunPolarAsync(
        PolarSweepRequest request,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
```

### Pattern 2: Compose Host Requests from Existing Leaf Contracts
**What:** Build new high-level host requests by composing the current host-ready leaf contracts rather than mirroring them.

**When to use:** In public `SingleCaseSolveRequest` and `PolarSweepRequest`.

**Why:** `GeometryImportRequest`, `WorkingMediumDefinition`, `FreestreamDefinition`, and the mesh/turbulence option types already encode the project's validated domain policy.

**Example:**
```csharp
public sealed record SingleCaseSolveRequest(
    GeometryImportRequest Geometry,
    MeshGenerationPreset MeshPreset,
    MeshGenerationOverrides? MeshOverrides,
    MeshOperatingPointHint? MeshOperatingPointHint,
    WorkingMediumDefinition Medium,
    FreestreamDefinition Freestream,
    TurbulenceModelKind ModelKind,
    TurbulenceInitializationPolicy? Initialization,
    TurbulentFlowSolverOptions? SolverOptions);
```

### Pattern 3: Stage-Aware Host Result Union Above Existing Contracts
**What:** Add a top-level host result that distinguishes geometry rejection, mesh rejection, case rejection, and completed runtime execution.

**When to use:** For all public Phase 6 results.

**Why:** `SingleRunOutcome` only covers the numerics part of the pipeline. The host API must represent earlier typed rejections honestly as well.

**Example:**
```csharp
public abstract record SingleCaseSolveResult
{
    public sealed record GeometryRejected(GeometryImportResult Import) : SingleCaseSolveResult;
    public sealed record MeshRejected(GeometryImportResult Import, MeshGenerationResult Mesh) : SingleCaseSolveResult;
    public sealed record CaseRejected(
        GeometryImportResult Import,
        MeshGenerationResult Mesh,
        SimulationCasePreflightResult Preflight) : SingleCaseSolveResult;
    public sealed record Completed(
        GeometryImportResult Import,
        MeshGenerationResult Mesh,
        SimulationCasePreflightResult Preflight,
        HostSingleRunResult Result) : SingleCaseSolveResult;
}
```

### Pattern 4: Internal Prepared-Artifacts Boundary Shared by Single and Sweep Paths
**What:** Add an internal preparation step that builds accepted geometry, accepted mesh, case preflight, and control-volume topology once, then hands those prepared artifacts to the runner.

**When to use:** In the new host project, below the public facade.

**Why:** This keeps the single-case and sweep paths on one orchestration backbone and gives Phase 6 a clean reuse seam without pulling forward warm-start policy.

**Example:**
```csharp
internal sealed record PreparedRunArtifacts(
    GeometryImportResult Import,
    MeshGenerationResult Mesh,
    SimulationCasePreflightResult Preflight,
    ControlVolumeMesh Topology);
```

### Pattern 5: Cooperative Cancellation at Stage Boundaries and Iteration Loops
**What:** Keep the kernels synchronous, but thread a `CancellationToken` through the orchestration layer and the hot loops that can run long enough to matter.

**When to use:** In `RunSingleAsync`, `RunPolarAsync`, `SteadyFlowSolver.RunCore(...)`, `TurbulentFlowSolver.RunCore(...)`, and the few large setup loops.

**Why:** `Task.Run` only makes the call awaitable. It does not stop already-running CPU-bound work.

**Example:**
```csharp
cancellationToken.ThrowIfCancellationRequested();
var import = importer.Import(request.Geometry);

cancellationToken.ThrowIfCancellationRequested();
var mesh = mesher.Generate(meshRequest, cancellationToken);

for (var iteration = 0; iteration < options.IterationCount; iteration++)
{
    cancellationToken.ThrowIfCancellationRequested();
    // existing synchronous solve work
}
```

### Pattern 6: Milestone Progress Shared Across Single-Case and Sweep Runs
**What:** Use one progress payload type that reports pipeline stage and, for sweeps, optional angle or item position metadata.

**When to use:** For the public host-facing progress channel.

**Why:** The user explicitly wants milestone progress, not iteration streaming. One shared payload keeps the host simple.

**Example:**
```csharp
public enum SolverProgressStage
{
    ImportGeometry,
    GenerateMesh,
    ValidateCase,
    Solve,
    AssembleResult,
    SweepPointStarted,
    SweepPointCompleted,
}

public sealed record SolverProgress(
    SolverProgressStage Stage,
    int? ItemIndex = null,
    int? ItemCount = null,
    double? AngleOfAttackDegrees = null,
    string? Message = null);
```

### Pattern 7: Minimal Sweep in Phase 6, Robust Sweep in Phase 7
**What:** Let Phase 6 expose a sweep-shaped async API, but keep it a thin sequential orchestrator over prepared setup and single-case execution.

**When to use:** In `RunPolarAsync(...)`.

**Why:** `API-02` needs a sweep entrypoint, but Phase 7 owns warm starts, batch hardening, and partial-failure policy.

**Example:**
```csharp
foreach (var angle in request.AnglesOfAttackDegrees)
{
    cancellationToken.ThrowIfCancellationRequested();
    progress?.Report(new SolverProgress(
        SolverProgressStage.SweepPointStarted,
        ItemIndex: completedCount + 1,
        ItemCount: request.AnglesOfAttackDegrees.Count,
        AngleOfAttackDegrees: angle));

    var pointResult = await RunPreparedAngleAsync(prepared, angle, progress, cancellationToken);
    if (!pointResult.IsSuccessfulForPhase6Sweep)
    {
        return PolarSweepRunResult.Aborted(angle, pointResult);
    }
}
```

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Public async model | Deep `async`/`await` inside the CFD kernel | Task-based outer orchestration over the existing synchronous kernel | The numerics path is CPU-bound and already deterministic. |
| Host request types | A mirror catalog of medium, preset, model, and option DTOs | New top-level requests composed from existing leaf contracts | Preserves current domain semantics and avoids churn. |
| Host result types | One giant flattened "everything" DTO | A stage-aware result union that wraps the current typed stage results | Keeps earlier accepted/rejected contracts intact and machine-readable. |
| Diagnostics | One cross-stage mega-diagnostic type in 06-01 | Preserve `GeometryDiagnostics`, `MeshGenerationDiagnostics`, and `CaseValidationDiagnostics` inside stage-specific results | The current diagnostics have different useful fields that should not be flattened away casually. |
| Progress transport | Custom callback buses or per-iteration event streams | `IProgress<SolverProgress>` with milestone-level payloads | Matches the locked Phase 6 progress policy and keeps host integration standard. |
| Cancellation | `Task.Run(..., cancellationToken)` with no internal checks | Explicit `ThrowIfCancellationRequested()` at stage seams and loop seams | Host cancellation must stop real work, not only cancel waiting. |
| Sweep optimization | Warm-start chaining, restart reuse, checkpointing, or failure recovery in Phase 6 | A thin sequential sweep that reuses only safe prepared setup | Warm-start and robust batch policy are Phase 7 work. |

## Common Pitfalls

### Pitfall 1: There is no current host package, only domain slices
The solution still contains only `Geometry`, `Meshing`, `Cases`, and `Numerics` plus tests. If Phase 6 puts the facade directly into `Cases` or `Numerics`, it will push host orchestration into the wrong layer and make later packaging harder.

### Pitfall 2: The current pipeline boundary is split across four typed stages
The repo already has typed accepted/rejected results for geometry, meshing, and case preflight, then a typed runtime outcome for numerics. Planning that treats only `SingleRunOutcome` as the API surface will miss the earlier rejection stages and force exceptions back into normal host control flow.

### Pitfall 3: `Task.Run` alone does not satisfy `API-03`
`TurbulentFlowSolver.Run(...)` performs warm-start setup and then a synchronous iteration loop. `SteadyFlowSolver.Run(...)` also has its own synchronous loop. Without token checks inside both, cancellation will wait until the whole run finishes.

### Pitfall 4: The meshing and topology setup path also has real cancellation hotspots
`SectionMesher.Generate(...)` is stage-oriented and easy to wrap with coarse cancellation, but `ApplyRefinement(...)` iterates the entire background grid, and `ControlVolumeMesh.FromSolverMesh(...)` walks every cell and face to rebuild compact topology. Large meshes will make those stages visible to host users.

### Pitfall 5: The existing internal sweep loop is a scope clue, not a public contract
`ValidationBenchmarkHarness.RunCase(...)` already loops through angles, creates cases, and runs the solver sequentially. That is useful evidence that a minimal sweep entrypoint can exist in Phase 6. It is not evidence that warm starts, partial-failure retention, or restart reuse belong in Phase 6.

### Pitfall 6: Flattening diagnostics will lose important detail
Geometry diagnostics carry element/source metadata. Mesh diagnostics carry element-pair context. Case diagnostics carry measured/threshold numeric context. A one-size-fits-all flattened DTO either loses that detail or grows into a worse version of the current contracts.

### Pitfall 7: `SingleRunOutcome` is already rich enough that over-wrapping it can become busywork
The planner should add a host-friendly result layer above it, but should not duplicate every field in `SingleRunOutcome` unless there is a real host need. The useful adaptation is stage awareness plus convenience, not a second parallel numerics result model.

### Pitfall 8: Phase 6 can accidentally steal Phase 7 if the sweep contract is too ambitious
If planning includes warm-start reuse, keep-going partial results, resumability, checkpointing, or path-dependence checks, the phase is no longer "API and async integration." It has become the Phase 7 batch-orchestration phase early.

## Planning Guidance

### Recommended project structure for this phase
```text
src/
|-- CustomFoilSolver/               # or CustomFoilSolver.Api
|   |-- Contracts/
|   |-- Pipeline/
|   |-- Progress/
|   `-- Services/
|-- CustomFoilSolver.Geometry/
|-- CustomFoilSolver.Meshing/
|-- CustomFoilSolver.Cases/
`-- CustomFoilSolver.Numerics/
tests/
`-- CustomFoilSolver.Api.Tests/     # or add to an existing host-facing test project
```

### Recommended `06-01` scope
- Create the new host-facing project and wire it into the solution.
- Add the public facade interface plus default implementation.
- Add `SingleCaseSolveRequest`, single-case progress payloads, and a stage-aware single-case result surface.
- Add an internal preparation service that composes geometry import, mesh generation, case preflight, and topology conversion.
- Implement `RunSingleAsync(...)` over the current synchronous pipeline.
- Add tests for:
  - accepted single-case async completion,
  - geometry rejection,
  - meshing rejection,
  - case-preflight rejection,
  - milestone progress ordering at the host facade level.

### Recommended `06-02` scope
- Thread cancellation through the new facade and add token checks in:
  - geometry stage boundaries,
  - meshing stage boundaries and at least the largest refinement loop,
  - control-volume topology conversion if mesh sizes make it material,
  - `SteadyFlowSolver.RunCore(...)`,
  - `TurbulentFlowSolver.RunCore(...)`.
- Freeze `docs/library-api-conventions.md` for the single-case host surface before sweep work adds more public types.
- Add tests for:
  - cancellation during warm-start or solve loop,
  - milestone progress ordering,
  - the rule that typed geometry, mesh, and case rejections remain normal result branches while cancellation surfaces `OperationCanceledException`.

### Recommended `06-03` scope
- Finalize the host-facing result layering and decide whether the completed branch always carries advanced numerics detail or exposes it through an opt-in detail object.
- Add `PolarSweepRequest` and `PolarSweepRunResult`.
- Implement `RunPolarAsync(...)` on the same facade using the shared preparation boundary from `06-01` and the cancellation semantics hardened in `06-02`.
- Reuse safe prepared setup across angles where it does not introduce Phase 7 policy:
  - accepted geometry,
  - accepted mesh,
  - control-volume topology.
- Explicitly defer from `06-03`:
  - warm-start chaining or restart reuse across angles,
  - partial-result retention guarantees after a failed angle,
  - checkpoint/resume,
  - path-dependence detection,
  - persistence or caching policy outside the lifetime of one call.
- Add tests for:
  - successful all-angle sweep completion,
  - sweep cancellation,
  - documented abort semantics when one point is rejected or terminates outside the accepted Phase 6 sweep policy,
  - progress ordering across sweep points and inner stages.

### Minimum useful verification for this phase
- One end-to-end async integration test that starts from raw SELIG text and reaches a typed completed result through the facade.
- One integration test for each rejected stage: geometry, mesh, and case preflight.
- One cancellation test that proves `OperationCanceledException` occurs during a real in-flight solve, not only before work begins.
- One progress test that freezes milestone ordering so future refactors do not regress UI-facing status semantics.
- One sweep test that locks the explicit Phase 6 boundary: either all-success completion or typed early abort, but not silent partial-result policy creep.

### Specific planning implications from the current codebase
- The natural synchronous single-run boundary already exists at `TurbulentFlowSolver.RunSingle(...)`; the host facade should wrap that rather than bypassing it.
- The current full-pipeline composition only exists implicitly in tests (`NumericsTestCaseFactory`), which is a sign that Phase 6 needs a real orchestration layer rather than more domain work.
- `ValidationBenchmarkHarness.RunCase(...)` proves a simple sweep loop is trivial to build. That makes it easy to accidentally over-scope Phase 6 unless the sweep policy is written down explicitly before planning.
- `SingleRunProvenance` already preserves mesh, medium, operating-condition, and turbulence context. The host layer should reuse that work rather than inventing a second provenance model.
- The domain projects are largely stateless per call today. Preserve that. Do not introduce shared mutable caches in Phase 6 just to speed up sweeps.

## Open Questions

1. **How strict should the Phase 6 sweep boundary be?**
   - Strict option: `RunPolarAsync(...)` aborts on the first rejected or non-success point and returns a typed aborted result with the failing angle only.
   - Looser option: `RunPolarAsync(...)` returns per-angle results immediately, which starts to pull `SWEP-03` forward.
   - Recommendation: choose the strict option if preserving the roadmap boundary matters more than convenience.

2. **Should the completed host result always include the raw `SingleRunOutcome`, or expose it as optional advanced detail?**
   - What we know: the host layer should stay simple, but advanced callers should keep access to Phase 5 provenance and evidence.
   - Recommendation: keep advanced detail available, but avoid making every host consumer pay to understand the whole numerics model first.

3. **What exact public project and type names should be frozen?**
   - What we know: the facade pattern is locked, but exact names are open.
   - Recommendation: decide this before `06-01` starts so the async tests and docs do not churn across all three subplans.

## Sources

### Project sources
- `D:/Agents/CustomFoilSolver/.planning/phases/06-net-library-api-and-async-integration/06-CONTEXT.md`
- `D:/Agents/CustomFoilSolver/.planning/REQUIREMENTS.md`
- `D:/Agents/CustomFoilSolver/.planning/STATE.md`
- `D:/Agents/CustomFoilSolver/.planning/ROADMAP.md`
- `D:/Agents/CustomFoilSolver/.planning/research/ARCHITECTURE.md`
- `D:/Agents/CustomFoilSolver/.planning/research/PITFALLS.md`
- `D:/Agents/CustomFoilSolver/.planning/research/STACK.md`
- `D:/Agents/CustomFoilSolver/docs/geometry-import-conventions.md`
- `D:/Agents/CustomFoilSolver/docs/meshing-conventions.md`
- `D:/Agents/CustomFoilSolver/docs/flow-input-conventions.md`
- `D:/Agents/CustomFoilSolver/docs/single-run-output-conventions.md`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Geometry/Import/GeometryImportContracts.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Geometry/Import/GeometryImporter.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Geometry/Sections/SectionGeometry.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Geometry/Diagnostics/GeometryDiagnostics.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Meshing/Contracts/MeshGenerationContracts.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Meshing/Generation/SectionMesher.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Meshing/Generation/MeshAcceptancePolicy.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Meshing/Domain/SolverMesh.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Cases/Contracts/SimulationCaseContracts.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Cases/Contracts/TurbulenceRunContracts.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Cases/Diagnostics/CaseValidationDiagnostics.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Mesh/ControlVolumeMesh.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Results/SingleRunOutcome.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Results/SingleRunResult.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Solvers/SteadyFlowSolver.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Solvers/TurbulentSolveState.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Solvers/TurbulentTerminationClassifier.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Surface/SurfacePressureExtractor.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/TestSupport/NumericsTestCaseFactory.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs`

## Metadata

**Confidence breakdown:**
- Best facade/service boundary: HIGH
- Typed request layering over current contracts: HIGH
- Typed result layering over current contracts: HIGH
- Cancellation and progress seams: HIGH
- Exact minimal public sweep behavior in Phase 6: MEDIUM

**Research date:** 2026-03-12
**Valid until:** 2026-06-12

**Note:** `D:/Agents/CustomFoilSolver/AGENTS.md` was requested as an input, but that file is not present in the workspace. This research used the session-provided AGENTS instructions instead.
