# Phase 3: Core Flow Setup and Low-Mach Numerics - Research

**Researched:** 2026-03-10
**Domain:** In-memory case definition, finite-volume storage, and steady low-Mach baseline numerics for a .NET airfoil solver
**Confidence:** MEDIUM-HIGH

<user_constraints>
## User Constraints (from CONTEXT.md)

### Medium Definition
- Phase 3 should support both built-in working-medium presets and a custom explicit-properties path.
- The minimum explicit custom-medium property set is density plus viscosity.
- Preset media should use fixed documented default properties in Phase 3; temperature-driven preset tuning is deferred.
- Incomplete or unsupported custom-medium definitions should be rejected early with structured diagnostics before solve state is created.

### Freestream Conventions
- Freestream speed should enter the Phase 3 case definition as a scalar in meters per second.
- Angle of attack should be stored as an explicit scalar, and Phase 3 should derive the freestream direction internally from that value.
- The mesh should remain fixed while the freestream orientation changes, so the same generated mesh can be reused across incidence changes.
- Positive angle of attack should remain equivalent to the existing positive nose-up aerodynamic convention.
- Invalid freestream inputs should be rejected early instead of clamped or accepted raw.

### Baseline Solve Surface
- A successful Phase 3 baseline solve should return typed in-memory solver state, field data, and raw iteration history.
- Phase 3 should not expose provisional aerodynamic coefficients; production result extraction remains a later phase.
- Restartable case state should be exposed as an in-memory typed handle rather than a serialized payload in this phase.

### Operating Envelope
- The initial low-Mach envelope should be defined primarily by a documented Mach limit plus basic positive-property sanity checks.
- Cases outside the documented low-Mach envelope may still run with warnings rather than being hard-rejected by default.
- Envelope warnings should be explicit and machine-readable so later trust/convergence phases can build on them.

### Claude's Discretion
- The exact built-in medium preset catalog and naming.
- The exact field set and iteration-history shape returned by the Phase 3 baseline solve state.
- The exact warning-code taxonomy and threshold wording for out-of-envelope cases, as long as behavior matches the decisions above.
- The exact typed shape of the in-memory restart handle.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| FLOW-01 | User can define the working medium either from a preset or explicit fluid properties | Plan an immutable case-definition layer that supports built-in media presets plus a custom density/viscosity path, with early validation diagnostics. |
| FLOW-02 | User can set freestream speed for a case | Freeze a typed freestream contract with scalar SI speed and explicit validation at case-build time. |
| FLOW-03 | User can set angle of attack for a case | Keep AoA as a first-class scalar in the case model and derive freestream direction internally so mesh reuse stays explicit. |
| FLOW-04 | User can run low-Mach compressible cases within the documented v1 operating envelope | Build a steady baseline solve path on the generated mesh, with SoA field storage, deterministic operators, raw iteration history, and machine-readable in-envelope versus warning-only envelope assessment. |
</phase_requirements>

## Summary

Phase 3 should be planned as three linked deliverables rather than one broad "solver" blob:

1. An immutable case-definition slice that locks medium, freestream, and envelope semantics in a host-friendly contract.
2. A numerics slice that converts Phase 2 `SolverMesh` output into a solver-ready topology store plus structure-of-arrays field storage and reusable finite-volume operators.
3. A steady baseline solve slice that proves the in-process mesh can run through a deterministic low-Mach-capable iteration loop and return typed state, restart handle, and raw history without leaking Phase 4 turbulence or Phase 6 async concerns into the core.

The strongest planning implication is architectural separation: case definitions and preflight diagnostics should not live inside the hot numerical kernels, and the hot numerical kernels should not consume the object-rich Phase 2 `SolverMesh` directly. Phase 3 should introduce a dedicated `CustomFoilSolver.Cases` project for immutable validated case inputs and a `CustomFoilSolver.Numerics` project for topology, fields, operators, and steady solve control.

The second planning implication is scope control around low-Mach numerics. Project-level research already favors a conservative-form compressible finite-volume path with all-speed treatment, but the roadmap still separates Phase 3 from turbulence and from production result trust. That means Phase 3 should lock the data layout, boundary-condition plumbing, and baseline low-Mach-capable flow model now, while leaving turbulence equations, final coefficient extraction, and terminal-state credibility classification to later phases.

**Primary recommendation:** Plan Phase 3 around `CustomFoilSolver.Cases` plus `CustomFoilSolver.Numerics`, with the execution milestone defined as: "a validated immutable case can consume a Phase 2 mesh, initialize deterministic flow state, advance a steady baseline low-Mach solve, emit raw iteration history and restart state, and explicitly record any out-of-envelope warnings."

## Standard Stack

### Core
| Library / Component | Version | Purpose | Why Standard |
|---------------------|---------|---------|--------------|
| `CustomFoilSolver.Cases` | new in Phase 3 | Immutable case definitions, medium contracts, freestream conventions, envelope assessment | Matches the architecture guidance that case definitions should stay independent from hot loops and later async orchestration. |
| `CustomFoilSolver.Numerics` | new in Phase 3 | Mesh topology store, field storage, finite-volume operators, steady baseline solver | Keeps solver-ready topology and mutable state separate from geometry and meshing contracts. |
| `CustomFoilSolver.Meshing` | current repo | Input `SolverMesh` and mesh recipe provenance | Phase 2 already froze the in-memory mesh and diagnostics contract that Phase 3 should consume directly. |
| Custom SoA double-precision numerics | in-house | Hot field buffers, operator loops, residual history, restart handles | Project-level stack research already recommends double precision, face-loop operators, and structure-of-arrays storage over generic sparse abstractions. |

### Supporting
| Library / Asset | Version | Purpose | When to Use |
|-----------------|---------|---------|-------------|
| xUnit test projects | current repo | Contract and operator regression tests | Reuse the current project pattern with dedicated test projects per new library slice. |
| `System.Numerics` / BCL | .NET 10 | Vectors, spans, pooled buffers, deterministic numeric helpers | Enough for the initial field-storage and operator slice; do not add heavyweight runtime numerics dependencies yet. |
| `MathNet.Numerics` | 5.0.0 (project research recommendation) | Verification utilities only | Acceptable for reference calculations or helper checks if needed later, but not for the hot sparse CFD kernels in Phase 3. |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| Separate `Cases` and `Numerics` projects | One broad `Flow` project | Simpler at first, but blends immutable host contracts with hot solver state and increases API churn risk in later phases. |
| In-process custom SoA storage | Generic sparse/linear-algebra packages as the main runtime path | Faster prototype, but conflicts with the project-level architecture guidance and adds indirection to the hot loops too early. |
| In-memory restart handles only | Serialized restart payloads in Phase 3 | More feature-rich, but drags disk format and compatibility concerns into a phase that should establish core numerics first. |

## Architecture Patterns

### Pattern 1: Immutable Case, Mutable Solve State
**What:** Freeze user input, mesh reference, medium, freestream, and envelope assessment in immutable records. Keep flow variables, residuals, and work buffers in separate mutable arrays.
**When to use:** For every Phase 3 solve request and restart path.
**Example:**
```csharp
var flowCase = SimulationCase.Create(mesh, medium, freestream, options);
var state = FlowFieldState.CreateInitialized(controlVolumeMesh, flowCase);
var solve = steadySolver.Run(flowCase, state);
```

### Pattern 2: Mesh Adapter Between Meshing and Numerics
**What:** Translate `SolverMesh` into a solver-ready topology store with explicit cell-face adjacency, boundary-zone catalogs, geometric metrics, and stable indexing.
**When to use:** Once per accepted mesh before field allocation and operator loops.
**Example:**
```csharp
var controlVolumeMesh = ControlVolumeMeshBuilder.FromSolverMesh(result.Mesh!);
var fields = FlowFieldState.Allocate(controlVolumeMesh.CellCount, controlVolumeMesh.FaceCount);
```

### Pattern 3: Raw History Before Final Result Objects
**What:** Phase 3 should return raw iteration history, convergence signals, and restart state rather than premature coefficient objects or final credibility statuses.
**When to use:** For the baseline steady solve path in this phase.
**Example:**
```csharp
public sealed record SteadySolveState(
    FlowFieldState Fields,
    IReadOnlyList<IterationSample> IterationHistory,
    RestartHandle Restart);
```

### Pattern 4: Envelope Assessment as Preflight Metadata
**What:** Envelope handling belongs in typed preflight diagnostics tied to the case definition, not as a scattered runtime string message.
**When to use:** Every case build, before the solver loop starts.
**Example:**
```csharp
var envelope = OperatingEnvelope.Assess(medium, freestream);
if (!envelope.AcceptedInputs)
{
    return SimulationCaseResult.Rejected(envelope.Diagnostics);
}
```

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Hot-loop storage | Object-per-cell graphs or mutable records for every field | Flat SoA arrays with stable indices | Project research already identified SoA as the correct basis for residual assembly and future GPU portability. |
| Case validation | Solver-internal ad hoc checks for speed, AoA, or medium validity | A dedicated case-validation diagnostics contract in `CustomFoilSolver.Cases` | Keeps invalid host inputs from leaking into solver crashes and preserves the project’s structured-diagnostics pattern. |
| Restart persistence | File formats or versioned on-disk restart snapshots | In-memory typed restart handles only | Disk persistence is explicitly deferred and would distract from the baseline solve loop. |
| Early output layer | Lift/drag/Cp result types in this phase | Raw solve state and iteration history | Production outputs are Phase 4 work; forcing them now would couple numerics to incomplete post-processing assumptions. |
| Turbulence plumbing | Placeholder `k-omega` and `SST` transports in the baseline solver | Extension points only | Phase 4 owns turbulence and should build on a stable baseline operator set rather than on speculative stubs. |

**Key insight:** Own the case and numerics contracts now, but keep Phase 3 sharply focused on deterministic low-level foundations rather than on public async orchestration or finished CFD outputs.

## Common Pitfalls

### Pitfall 1: Letting freestream conventions drift between geometry, meshing, and flow setup
**What goes wrong:** AoA sign or freestream direction gets reinterpreted later, which breaks mesh reuse and invalidates later force conventions.
**How to avoid:** Lock scalar speed plus scalar AoA in the case contract, derive direction in one place, and document the convention in a short flow-input note.

### Pitfall 2: Consuming `SolverMesh` directly in the hot loops
**What goes wrong:** The solver inherits a rich object graph and pays for it in cache misses, unstable indexing, and harder operator testing.
**How to avoid:** Add a dedicated topology-store adapter in Phase 3 and keep the operator layer on compact adjacency arrays only.

### Pitfall 3: Pulling Phase 4 outputs into the baseline solve
**What goes wrong:** Coefficient extraction, turbulence hooks, and result DTOs creep into the numerics slice before the residual plumbing is stable.
**How to avoid:** Phase 3 returns typed state, restart handle, and raw iteration history only. Coefficients and turbulence remain out of scope.

### Pitfall 4: Treating low-Mach support as "just run the compressible equations"
**What goes wrong:** Baseline cases become stiff, overly dissipative, or fragile at the low-Mach end of the intended envelope.
**How to avoid:** Reserve an explicit low-Mach flow-model component and verify it first on a baseline steady path with documented envelope warnings.

### Pitfall 5: Turning envelope handling into hard rejection too early
**What goes wrong:** The case builder blocks useful exploratory runs that later validation phases may still want to inspect.
**How to avoid:** Keep invalid positive-property and malformed inputs as hard rejects, but represent out-of-envelope Mach cases as warning-bearing accepted cases, per the locked Phase 3 decision.

## Planning Guidance

### Recommended Project Structure for This Phase
```text
src/
|-- CustomFoilSolver.Cases/
|   |-- Contracts/
|   `-- Diagnostics/
`-- CustomFoilSolver.Numerics/
    |-- Mesh/
    |-- Fields/
    |-- Operators/
    |-- BoundaryConditions/
    |-- Physics/
    `-- Solvers/
tests/
|-- CustomFoilSolver.Cases.Tests/
`-- CustomFoilSolver.Numerics.Tests/
```

### Wave Breakdown Recommendation
- `03-01`: create `Cases` and freeze immutable medium, freestream, and envelope contracts first.
- `03-02`: build `Numerics` mesh topology, field storage, and baseline finite-volume operators second.
- `03-03`: add steady solve control, in-memory restart handle, documented low-Mach model assumptions, and regression coverage last.

### Minimum Useful Verification in Phase 3
- Contract tests for medium presets, custom-property validation, scalar speed/AoA semantics, and envelope warning behavior.
- Deterministic topology/field tests proving stable indexing, uniform-state invariants, and boundary-zone preservation from `SolverMesh`.
- Baseline solve tests proving an accepted mesh can initialize, advance, preserve finite values, and emit raw iteration history plus restart state for in-envelope and warning-only out-of-envelope cases.

## Open Questions

1. **What exact built-in medium preset catalog should Phase 3 ship?**
   - What we know: presets plus custom density/viscosity are locked.
   - What's unclear: whether v1 starts with only `Air` and `Water` or a slightly broader catalog.
   - Recommendation: keep the preset set minimal and documented; do not overfit the first case contract.

2. **What exact Mach limit should define the default warning boundary?**
   - What we know: envelope logic is Mach-first and warning-bearing, not hard rejection.
   - What's unclear: the exact numeric ceiling to document in the first flow-model note.
   - Recommendation: choose one conservative v1 value in planning and freeze it in tests and docs rather than leaving it implicit.

3. **How much of the low-Mach formulation should be fully implemented in Phase 3 versus staged for later tuning?**
   - What we know: data layout and all-speed hooks belong now.
   - What's unclear: how much robustness tuning is realistic before turbulence work begins.
   - Recommendation: require a documented v1 baseline formulation and deterministic solve path now, but reserve heavier robustness tuning for later solver-validation work.

## Sources

### Primary project sources
- `D:/Agents/CustomFoilSolver/.planning/phases/03-core-flow-setup-and-low-mach-numerics/03-CONTEXT.md`
- `D:/Agents/CustomFoilSolver/.planning/ROADMAP.md`
- `D:/Agents/CustomFoilSolver/.planning/REQUIREMENTS.md`
- `D:/Agents/CustomFoilSolver/.planning/STATE.md`
- `D:/Agents/CustomFoilSolver/docs/meshing-conventions.md`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Meshing/Contracts/MeshGenerationContracts.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Meshing/Domain/SolverMesh.cs`

### Project-level research sources reused for this phase
- `D:/Agents/CustomFoilSolver/.planning/research/SUMMARY.md`
- `D:/Agents/CustomFoilSolver/.planning/research/STACK.md`
- `D:/Agents/CustomFoilSolver/.planning/research/ARCHITECTURE.md`
- `D:/Agents/CustomFoilSolver/.planning/research/PITFALLS.md`
- SU2 physical-definition and low-Mach notes referenced in project research:
  - https://su2code.github.io/docs_v7/Physical-Definition/
  - https://su2code.github.io/documents/AIAA-2018-3111.pdf
- NASA unstructured all-speed finite-volume reference already captured in project stack research:
  - https://ntrs.nasa.gov/api/citations/20070030207/downloads/20070030207.pdf

## Metadata

**Confidence breakdown:**
- Case-definition and boundary-of-scope guidance: HIGH
- Numerics project split and field-storage guidance: HIGH
- Exact low-Mach threshold and final formulation tuning: MEDIUM

**Research date:** 2026-03-10
**Valid until:** 2026-06-10
