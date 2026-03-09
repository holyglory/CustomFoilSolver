# Architecture Research

**Domain:** 2D external-aerodynamics CFD mesher and solver library for airfoil sections and multi-element geometries
**Researched:** 2026-03-10
**Confidence:** MEDIUM

## Standard Architecture

This recommendation is an inference from current .NET 10 platform capabilities, established RANS solver structure in SU2, boundary-layer meshing practices documented by Gmsh, and NASA Turbulence Modeling Resource verification and validation cases for 2D airfoils and multi-element sections. It is intentionally optimized for 2D external aerodynamics, not for a future general-purpose 3D CFD platform.

### System Overview

```text
+----------------------------------------------------------------------------------+
| Host Integration Layer                                                           |
| [Public API]  [Sweep Orchestrator]  [Cancellation/Progress]  [Result Streaming]  |
+-----------------------------------------+----------------------------------------+
                                          |
                                          v
+----------------------------------------------------------------------------------+
| Workflow Layer                                                                   |
| [Case Builder] -> [Geometry Prep] -> [Meshing Pipeline] -> [Solve Pipeline]      |
|                                         |                    |                    |
|                                         v                    v                    |
|                                   [Mesh Quality]      [Restart/Monitors]         |
+-----------------------------------------+----------------------------------------+
                                          |
                                          v
+----------------------------------------------------------------------------------+
| Numerical Core                                                                   |
| [Mesh Topology Store] [Gradient/Reconstruction] [Fluxes + BCs] [Linear Solvers]  |
| [Steady Nonlinear Control] [Multigrid/Agglomeration] [Field Storage]             |
+-----------------------------------------+----------------------------------------+
                                          |
                                          v
+----------------------------------------------------------------------------------+
| Physics Layer                                                                     |
| [Laminar] [Standard k-omega] [SST k-omega] [Low-Mach Thermodynamics]             |
+-----------------------------------------+----------------------------------------+
                                          |
                                          v
+----------------------------------------------------------------------------------+
| Data and Validation Layer                                                        |
| [SELIG IO] [CGNS/Restart IO] [NASA TMR Benchmarks] [Regression Baselines]        |
+----------------------------------------------------------------------------------+
```

### Component Responsibilities

| Component | Responsibility | Typical Implementation |
|-----------|----------------|------------------------|
| Public API | Expose `RunAsync` and sweep-style entry points for the host app | Thin facade returning `Task<SolveResult>` and `IAsyncEnumerable<PolarPoint>` |
| Case Builder | Convert API DTOs into validated, immutable simulation definitions | `record`-based case model with validation and defaults |
| Geometry Prep | Parse SELIG sections, normalize point ordering, tag surfaces, detect trailing-edge and gap topology | Airfoil-specific spline/polyline normalization pipeline |
| Meshing Pipeline | Create a 2D external-flow mesh with near-wall layers, wake refinement, and multi-body support | Hybrid mesher: structured boundary-layer collars plus unstructured outer field |
| Mesh Topology Store | Hold cells, faces, adjacency, zones, metrics, and boundary markers in solver-ready form | Structure-of-arrays buffers with explicit face/cell indices |
| Numerical Core | Assemble residuals, gradients, fluxes, and sparse linear systems for steady finite-volume solves | Cell-centered finite-volume operators over shared mesh/field storage |
| Physics Layer | Supply viscosity, source terms, wall treatment, and extra transport equations | Narrow model interfaces for laminar, standard k-omega, and SST k-omega |
| Solve Pipeline | Manage initialization, CFL schedules, nonlinear iterations, convergence, restart, and failure handling | Deterministic step controller with monitor hooks and restart snapshots |
| Post-Processing | Integrate forces and moments, build polar outputs, extract Cp/Cf curves, and summarize convergence | Read-only reducers over converged state and surface zones |
| Validation Layer | Encode benchmark cases and acceptance checks for single-element and multi-element airfoils | Golden-data harness using NASA TMR cases and internal regression baselines |

## Recommended Project Structure

```text
src/
|-- CustomFoilSolver.Api/                # Public async facade, DTOs, progress, streaming results
|   |-- Requests/                        # Solve and sweep requests
|   `-- Results/                         # Coefficients, polars, convergence reports
|-- CustomFoilSolver.Cases/              # Immutable case definitions and validation
|-- CustomFoilSolver.Geometry/           # SELIG parsing, spline prep, topology tagging
|   |-- Selig/
|   |-- Resampling/
|   `-- SectionTopology/
|-- CustomFoilSolver.Meshing/            # 2D external-flow meshing
|   |-- SurfaceDiscretization/
|   |-- BoundaryLayer/
|   |-- WakeRefinement/
|   `-- Topology/
|-- CustomFoilSolver.Numerics/           # Shared finite-volume core
|   |-- Mesh/
|   |-- Fields/
|   |-- Gradients/
|   |-- Fluxes/
|   |-- LinearSolvers/
|   `-- Multigrid/
|-- CustomFoilSolver.Physics/            # Flow models and turbulence equations
|   |-- Laminar/
|   |-- StandardKOmega/
|   `-- SstKOmega/
|-- CustomFoilSolver.Execution/          # Solver control, sweeps, restarts, cancellation
|-- CustomFoilSolver.PostProcessing/     # Forces, Cp/Cf extraction, polars, diagnostics
|-- CustomFoilSolver.IO/                 # Optional interoperability packages
|   |-- Cgns/
|   `-- Restart/
|-- CustomFoilSolver.Validation/         # Benchmark definitions and regression rules
tests/
|-- CustomFoilSolver.UnitTests/
|-- CustomFoilSolver.IntegrationTests/
`-- CustomFoilSolver.ValidationTests/
```

### Structure Rationale

- **CustomFoilSolver.Api/:** Keeps host-facing async concerns, streaming, and DTO compatibility away from hot numerical loops.
- **CustomFoilSolver.Cases/:** Centralizes immutable simulation definitions so geometry, meshing, and solving all depend on the same validated inputs.
- **CustomFoilSolver.Geometry/:** Airfoil-specific geometry cleanup is a first-class subsystem because raw SELIG inputs are not solver-ready.
- **CustomFoilSolver.Meshing/:** Meshing must stay independent from turbulence models so multi-element topology and wake refinement can evolve without rewriting the solver.
- **CustomFoilSolver.Numerics/:** Shared field storage and discrete operators must not depend on SELIG, polars, or any specific turbulence model.
- **CustomFoilSolver.Physics/:** Turbulence and thermodynamics stay pluggable, but only through coarse-grained interfaces that avoid per-cell virtual-call overhead.
- **CustomFoilSolver.Execution/:** Sweep orchestration, cancellation, restart, and robustness logic belong outside the numerical kernels.
- **CustomFoilSolver.Validation/:** Airfoil CFD needs a permanent benchmark lane from day one, especially for NACA 0012 and multi-element verification cases.

## Architectural Patterns

### Pattern 1: Immutable Case, Mutable State

**What:** Represent geometry, flow conditions, mesh controls, and solver controls as immutable case objects, while solver fields remain mutable arrays.
**When to use:** Everywhere a workflow stage hands data to the next stage.
**Trade-offs:** Slightly more mapping code up front, but much lower risk of hidden cross-stage mutation and much easier async retry behavior.

**Example:**
```csharp
public sealed record SimulationCase(
    GeometrySet Geometry,
    FlowConditions Flow,
    MeshControls Mesh,
    SolverControls Solver,
    TurbulenceModelKind TurbulenceModel);

public sealed class FlowState
{
    public double[] Density { get; }
    public double[] MomentumX { get; }
    public double[] MomentumY { get; }
    public double[] Energy { get; }

    public FlowState(int cellCount)
    {
        Density = new double[cellCount];
        MomentumX = new double[cellCount];
        MomentumY = new double[cellCount];
        Energy = new double[cellCount];
    }
}
```

### Pattern 2: Structure-of-Arrays for Mesh and Field Storage

**What:** Store coordinates, face normals, cell volumes, adjacency, conservative variables, and turbulence variables in flat contiguous arrays instead of object graphs.
**When to use:** In every hot loop over cells and faces, especially residual assembly and post-processing integrations.
**Trade-offs:** Less object-oriented elegance, but much better cache locality, fewer allocations, and a cleaner path to SIMD, intrinsics, and later GPU backends.

**Example:**
```csharp
public sealed class CellFields
{
    public double[] Rho;
    public double[] RhoU;
    public double[] RhoV;
    public double[] RhoE;
    public double[] K;
    public double[] Omega;

    public CellFields(int n)
    {
        Rho = new double[n];
        RhoU = new double[n];
        RhoV = new double[n];
        RhoE = new double[n];
        K = new double[n];
        Omega = new double[n];
    }
}

public static void AddResidualForFace(
    int faceIndex,
    MeshTopology mesh,
    CellFields fields,
    Span<double> residualRho)
{
    int left = mesh.FaceLeftCell[faceIndex];
    int right = mesh.FaceRightCell[faceIndex];
    double flux = ComputeMassFlux(faceIndex, mesh, fields);
    residualRho[left] -= flux;
    if (right >= 0) residualRho[right] += flux;
}
```

### Pattern 3: Physics Plugins over a Shared Residual Pipeline

**What:** Keep one residual assembly pipeline and let turbulence or thermodynamic models contribute coefficients, source terms, and boundary behavior through narrow interfaces.
**When to use:** For adding standard k-omega first, then SST, and later other RANS or transition models.
**Trade-offs:** If the interface is too fine-grained, performance suffers. Keep the plugin boundary at equation-set level, not at individual scalar operations.

**Example:**
```csharp
public interface ITransportModel
{
    int ExtraEquationCount { get; }
    void Initialize(MeshTopology mesh, CellFields fields, in FlowConditions flow);
    void AssembleSources(MeshTopology mesh, CellFields fields, ResidualBuffers residuals);
    void ApplyWallBoundary(int boundaryFace, MeshTopology mesh, CellFields fields);
}

public sealed class SstKOmegaModel : ITransportModel
{
    public int ExtraEquationCount => 2;

    public void Initialize(MeshTopology mesh, CellFields fields, in FlowConditions flow) { }
    public void AssembleSources(MeshTopology mesh, CellFields fields, ResidualBuffers residuals) { }
    public void ApplyWallBoundary(int boundaryFace, MeshTopology mesh, CellFields fields) { }
}
```

### Pattern 4: Async Orchestration Outside Deterministic Kernels

**What:** Keep meshing and solver kernels synchronous and deterministic, while the orchestration layer handles `Task`, `IAsyncEnumerable`, cancellation, batching, and progress events.
**When to use:** Public API execution, multi-angle sweeps, and host application integration.
**Trade-offs:** Adds an orchestration layer, but avoids infecting hot numerical code with async state machines and makes failure recovery much cleaner.

**Example:**
```csharp
public async IAsyncEnumerable<PolarPoint> RunPolarAsync(
    PolarSweepRequest request,
    [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
{
    foreach (double alpha in request.AnglesOfAttackDeg)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SolveResult result = await _runner.RunSingleCaseAsync(
            request.WithAngle(alpha),
            cancellationToken);

        yield return PolarPoint.FromSolveResult(alpha, result);
    }
}
```

## Data Flow

### Request Flow

```text
[Host .NET application]
    |
    v
[SolverApi.RunAsync / RunPolarAsync]
    |
    v
[Case validation + geometry normalization]
    |
    v
[Hybrid 2D mesh generation]
    |
    v
[State initialization + turbulence initialization]
    |
    v
[Steady finite-volume solve loop]
    |
    v
[Force integration + polar reduction + diagnostics]
    |
    v
[SolveResult / streamed PolarPoint values]
```

### State Management

```text
[SimulationCase]
    |
    v
[PreparedGeometry] ---> [MeshQualityReport]
    |
    v
[MeshTopology + Metrics]
    |
    v
[FlowState SoA buffers] <--> [Restart Snapshot]
    |
    +--> [Residual Assembly] -> [Linear Solve] -> [State Update]
    |
    +--> [Convergence Monitor]
    |
    `--> [Post-Processing Reducers]
```

### Key Data Flows

1. **Geometry canonicalization:** SELIG input becomes a `PreparedGeometry` artifact with consistent orientation, trailing-edge handling, element IDs, wall zones, and wake-anchor hints. This is mandatory for multi-element sections because each body must stay separately taggable for meshing and force accumulation.
2. **Hybrid mesh generation:** `PreparedGeometry` feeds a meshing pipeline that first discretizes each element surface, then grows near-wall layer collars around each body, then stitches those collars into an outer farfield mesh with explicit wake refinement downstream of trailing edges.
3. **Steady RANS solve:** The mesher emits `MeshTopology + Metrics`; the solver then initializes fields, assembles residuals on faces, solves sparse linear systems for updates, applies turbulence-model sources, and iterates until coefficient and residual monitors stabilize.
4. **Polar sweep reuse:** For multi-angle sweeps at one speed, geometry and mesh should be reused where possible; each angle creates a new immutable `SimulationCase`, while neighboring-angle restart states may seed the next solve to reduce convergence cost.

## Build-Order Dependencies

The roadmap should build the library in the same dependency order that the runtime pipeline requires. For this domain, the major risk is trying to implement turbulence models or polar automation before geometry, mesh topology, and baseline residual assembly are trustworthy.

```text
Benchmark case definitions
    -> geometry normalization
    -> surface discretization and topology tagging
    -> hybrid mesh generation and quality metrics
    -> mesh topology store and finite-volume operators
    -> laminar / baseline Navier-Stokes solve
    -> standard k-omega
    -> SST k-omega
    -> low-Mach compressible refinements
    -> sweep orchestration, restarts, and validation automation
```

| Build Step | Depends On | Why It Must Come In This Order |
|------------|------------|--------------------------------|
| Benchmark definitions and acceptance baselines | None | NACA 0012 and multielement verification cases should shape geometry assumptions, wall spacing targets, farfield extent, and acceptance thresholds before code hardens around the wrong setup |
| Geometry normalization | Benchmark definitions | Raw SELIG data and hand-built spline sections are not mesh-ready; trailing-edge closure, orientation, and element tagging must be solved before meshing |
| Surface discretization and zone tagging | Geometry normalization | Force integration, wake refinement, and wall boundary conditions all depend on stable surface indexing |
| Hybrid meshing and quality metrics | Surface discretization and zone tagging | Solver robustness depends more on mesh quality than on API polish; this must be validated before turbulence work |
| Mesh topology store and shared finite-volume operators | Meshing | Residual assembly, gradients, and sparse solves are impossible to stabilize until mesh connectivity and metrics are fixed |
| Baseline laminar or turbulence-disabled steady solve | Numerics core | A no-frills steady solver is the cheapest way to validate residual signs, boundary conditions, coefficient integration, and convergence monitors |
| Standard k-omega | Baseline steady solve | Adds the first production turbulence path without the added blending complexity of SST |
| SST k-omega | Standard k-omega | Reuses transport-equation plumbing, wall treatment, and validation harness; only then is the extra blending complexity justified |
| Low-Mach compressible refinements | Stable turbulence-capable solver | The storage and equation-set layout should be ready earlier, but serious low-Mach robustness tuning belongs after the steady RANS path is already converging on benchmark meshes |
| Polar sweeps, restart reuse, and streaming API | Stable single-case solver | Sweep automation multiplies failure modes; it should build on a trustworthy single-case engine, not be used to discover basic residual bugs |
| CGNS interop and optional packaging optimizations | Stable runtime pipeline | Interoperability and deployment work are valuable, but they should not drive the core architecture before the math and mesh stack are validated |

## Scaling Considerations

| Scale | Architecture Adjustments |
|-------|--------------------------|
| Single interactive case, up to roughly 200k cells | One process, in-memory mesh and fields, CPU-only loops, direct API calls are enough |
| Sweep workloads, 10-100 cases on shared geometry | Reuse geometry and mesh artifacts, limit per-case threading, parallelize across cases at the orchestration layer |
| Regression farm or large internal batch validation | Add persistent benchmark runners, restart caching, result baselines, and optional CGNS export for failed-case inspection |

### Scaling Priorities

1. **First bottleneck:** Residual assembly and linear solves. Fix with structure-of-arrays storage, bounded allocations, aggressive profiling, and multigrid-ready data structures before chasing exotic optimization.
2. **Second bottleneck:** Meshing for narrow gaps and wakes in multi-element sections. Fix with explicit per-body collar generation, wake-block controls, and early mesh-quality rejection instead of trying to let the solver survive bad cells.

## Anti-Patterns

### Anti-Pattern 1: Treating Raw SELIG Data as Solver-Ready Geometry

**What people do:** Feed imported points directly into meshing and force integration.
**Why it's wrong:** Airfoil point sets often contain duplicated trailing-edge points, inconsistent orientation, uneven spacing, or slight non-closure; those issues are amplified in multi-element cases and produce unstable meshes and bad coefficient integration.
**Do this instead:** Always canonicalize geometry into a `PreparedGeometry` artifact with explicit wall loops, orientation, spacing rules, trailing-edge policy, and per-element tags.

### Anti-Pattern 2: Object-Per-Cell or Object-Per-Face Mesh Graphs

**What people do:** Model every cell, face, node, and boundary as rich reference objects with deep links.
**Why it's wrong:** The result is GC pressure, poor cache locality, hard-to-vectorize loops, and an unnecessary ceiling on future GPU or native acceleration.
**Do this instead:** Use flat arrays for connectivity, metrics, fields, and zone IDs, with thin read-only views where ergonomics are needed.

### Anti-Pattern 3: Building a General CFD Platform Before a Good 2D Airfoil Solver

**What people do:** Start with abstractions for 3D, arbitrary CAD, every turbulence model, and every equation set.
**Why it's wrong:** The project's actual value is robust 2D section analysis. Generalizing too early dilutes the mesher, slows validation, and delays the hard parts that matter for airfoils and high-lift sections.
**Do this instead:** Make 2D external aerodynamics the architectural center, and only generalize where it directly preserves future extensibility.

## Integration Points

### External Services

| Service | Integration Pattern | Notes |
|---------|---------------------|-------|
| SELIG geometry files | Parse into `GeometrySet` via dedicated adapter | First runtime contract; preserve source points for debugging and validation |
| NASA TMR datasets | Validation-only dataset adapters | Use NACA 0012, NACA 4412 separation, and 2D multi-element cases as permanent regression anchors |
| CGNS/HDF5 | Optional import/export package | Useful for benchmark exchange and failed-case inspection, but should stay outside the hot solver path |
| Gmsh | Development oracle, not production dependency | Useful for prototyping mesh ideas and comparing boundary-layer behavior; v1 runtime should own its actual mesh generation logic |

### Internal Boundaries

| Boundary | Communication | Notes |
|----------|---------------|-------|
| Api <-> Cases | Direct method calls and DTO mapping | API should never manipulate raw solver arrays |
| Cases <-> Geometry | Immutable `SimulationCase` input | Geometry prep may enrich, but not mutate, the original case definition |
| Geometry <-> Meshing | `PreparedGeometry` artifact | Mesher owns discretization and farfield construction decisions |
| Meshing <-> Numerics | `MeshTopology + Metrics` artifact | Numerics must not depend on splines, SELIG parsers, or geometry-editing logic |
| Numerics <-> Physics | Coarse-grained interfaces for equation-set contributions | Keep performance-sensitive loops in the numerics layer |
| Execution <-> PostProcessing | Read-only converged snapshots | Post-processing must not alter solver state |
| Validation <-> Runtime pipeline | Scenario definitions plus acceptance rules | Benchmarking should call the same public runtime path that production uses |

## Sources

- [What's new in .NET 10](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10/overview)
- [What's new in .NET 10 runtime](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10/runtime)
- [Channels in .NET](https://learn.microsoft.com/en-us/dotnet/core/extensions/channels)
- [Generate and consume async streams](https://learn.microsoft.com/en-us/dotnet/csharp/asynchronous-programming/generate-consume-asynchronous-stream)
- [Native AOT deployment overview](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)
- [Governing Equations in SU2](https://su2code.github.io/docs_v7/Theory/)
- [Convective Schemes in SU2](https://su2code.github.io/docs_v7/Convective-Schemes/)
- [Gmsh reference manual](https://gmsh.info/doc/texinfo/)
- [CGNS overview](https://cgns.org/general/overview.html)
- [CGNS SIDS](https://cgns.org/cgns-archives/CGNS_docs_current/sids/index.html)
- [NASA Turbulence Modeling Resource](https://turbmodels.larc.nasa.gov/)
- [NASA TMR: NACA 0012 validation case](https://turbmodels.larc.nasa.gov/naca0012_val.html)
- [NASA TMR: NACA 0012 grids](https://turbmodels.larc.nasa.gov/naca0012_grids.html)
- [NASA TMR: Multielement airfoil verification case](https://turbmodels.larc.nasa.gov/multielementverif.html)
- [NASA TMR: Wilcox k-omega model](https://turbmodels.larc.nasa.gov/wilcox.html)
- [NASA TMR: Menter SST model](https://turbmodels.larc.nasa.gov/sst.html)

---
*Architecture research for: 2D external-aerodynamics CFD library in C#/.NET 10*
*Researched: 2026-03-10*
