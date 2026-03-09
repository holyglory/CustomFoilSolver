# Stack Research

**Domain:** Greenfield 2D airfoil CFD mesher and solver library in C#/.NET 10
**Researched:** 2026-03-10
**Confidence:** MEDIUM

## Recommended Stack

### Core Technologies

| Technology | Version | Purpose | Why Recommended |
|------------|---------|---------|-----------------|
| .NET | 10.0 (LTS) | Runtime, packaging, async integration, SIMD/intrinsics access | Current LTS release with modern JIT, NativeAOT improvements, and first-class `Span<T>`/intrinsics support; the right base for an embeddable high-performance library. |
| C# | 14 | Implementation language | Keeps the whole solver stack in-process and .NET-native while still allowing low-level memory control, `ref struct` patterns, and explicit vectorization in hot loops. |
| Custom cell-centered finite-volume RANS core | In-house | Primary flow solver for steady external aerodynamics | Best fit for arbitrary 2D airfoils and multi-element sections, matches common unstructured-airfoil validation practice, and gives a cleaner future GPU path than a pressure-correction or FEM-first architecture. |
| Hybrid 2D mesher: advancing-layer quads plus constrained Delaunay triangles | In-house | Boundary-layer-capable mesh generation | For viscous airfoil work you need layered near-wall cells and flexible far-field fill. This hybrid approach is more robust for arbitrary SELIG geometry than trying to force everything into a structured C-grid or an all-triangle mesh. |
| Accelerator abstraction with optional ILGPU backend | ILGPU 1.5.3 (future path) | Future GPU execution without abandoning C# | ILGPU stays in C#, has no native dependencies in the core package, and offers CPU execution for kernel debugging before committing to device execution. |

### Supporting Libraries

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| NetTopologySuite | 2.6.0 | Geometry validation, noding, polygonization, point-in-region checks | Use for SELIG import cleanup, loop orientation, self-intersection repair, gap checks between multi-element surfaces, and far-field region construction. |
| MathNet.Numerics | 5.0.0 | Spline fitting, quadrature, interpolation, reference linear algebra | Use for preprocessing and verification utilities only. Do not route core sparse CFD kernels through it. |
| CsvHelper | 33.1.0 | Import/export of validation and sweep datasets | Use for UIUC geometry metadata, TMR comparison tables, regression baselines, and polar export. |
| HDF.PInvoke | 1.10.11 | Large field dumps and restart data | Add only when full-field archives and restart capability matter. Scalar outputs and early validation runs do not need it. |
| BenchmarkDotNet | 0.15.8 | Repeatable kernel and assembly microbenchmarks | Use from the first residual, gradient, and flux kernels onward to lock in data-layout and allocation decisions early. |

### Development Tools

| Tool | Purpose | Notes |
|------|---------|-------|
| ParaView | Mesh and field visualization | Write VTU/VTK XML exporters from the library; do not take ParaView as a runtime dependency. |
| `dotnet-counters` / `dotnet-trace` | Allocation and throughput profiling | Run on angle sweeps to catch GC pressure, hidden boxing, and poor task orchestration. |
| xUnit or NUnit with golden-case data | Deterministic regression harness | Separate numerical regression tests from pure unit tests; compare `Cl`, `Cd`, `Cp`, skin friction, and convergence history. |

### Numerical Kernel

- Use `double` precision everywhere in v1. Do not introduce generic `TFloat` abstractions or mixed precision before the CPU solver is validated.
- Store topology and fields in structure-of-arrays form: contiguous cell, face, node, and boundary-marker arrays; no object-per-cell graph.
- Keep mesh topology immutable after generation. Conservative variables, turbulence variables, gradients, residuals, and work buffers should be separate mutable arrays.
- Use `Span<T>`, `ReadOnlySpan<T>`, pooled buffers, and `System.Runtime.Intrinsics` in hot loops.
- Implement the solver operator around face loops and compact adjacency arrays, not a generic sparse-matrix API.

### Meshing Approach

- Parse SELIG coordinates into a cleaned closed contour, then resample by arc length and curvature so the trailing edge and leading edge are both explicitly controlled.
- Validate imported geometry with NetTopologySuite before meshing: duplicate-point removal, ring orientation, self-intersection detection, and multi-body region classification.
- Grow anisotropic quad boundary layers from every closed body with first-cell height sized for `y+ ~= 1` for SST and a conservative growth rate around `1.15-1.25`.
- Cap or merge advancing layers when inter-element gaps become too small; this matters immediately for slotted or multi-element sections.
- Fill the remaining domain with constrained Delaunay triangles, then run edge flips plus light smoothing. Add wake-oriented refinement behind the trailing edge instead of globally shrinking the far field.
- Prefer layered quads near the wall and triangles away from the wall. NASA Wind-US guidance for unstructured viscous problems recommends layered wall cells and explicitly warns against using simplex cells to pack the important boundary-layer region; in 2D, the direct analogue is quad layers instead of pure triangles.

### Solver Implementation Choices

- Governing equations: compressible RANS in conservative form with ideal-gas thermodynamics, Sutherland viscosity, and an all-speed low-Mach-capable upwind formulation.
- Turbulence models: implement the TMR-published standard forms of Wilcox2006 k-omega and standard Menter SST exactly. Do not improvise constants or "close enough" variants.
- Spatial discretization: second-order cell-centered finite volume on hybrid 2D meshes with weighted least-squares gradients and limited reconstruction.
- Flux strategy: start with a Roe-class unstructured upwind flux plus an ETAU-style dissipation/low-Mach treatment. This keeps one compressible formulation across low subsonic through transonic extension without a solver-family rewrite.
- Limiting: use a smooth limiter such as Venkatakrishnan or a Barth-Jespersen-family limiter for flow variables; keep turbulence transport more diffusive during startup if convergence is fragile.
- Viscous terms: implement full viscous terms, not a thin-layer shortcut. Separated airfoil cases will need the full operator.
- Nonlinear solve: pseudo-transient steady marching with implicit updates, CFL ramping, residual smoothing, and a line-implicit path for highly stretched wall-normal layers.
- Linear algebra: write a custom block sparse path for the hot solve. A restartable GMRES or LU-SGS / block Gauss-Seidel family is a better fit than depending on generic sparse abstractions.
- API orchestration: keep the CFD kernel synchronous and deterministic; use async at the outer case/sweep orchestration layer only.

### Validation and Data Tooling

- Geometry corpus: use the UIUC Airfoil Coordinates Database for SELIG-format ingestion regression and geometry edge cases.
- Core physics verification: use TMBWG/NASA TMR cases in this order:
  - `2D NACA 0012 Airfoil Validation Case` for baseline lift, drag, and pressure distributions.
  - `2D NACA 0012 Airfoil Validation for Turbulence Model Numerical Analysis` for grid and numerics behavior.
  - `2D NACA 4412 Airfoil Trailing Edge Separation` for separated-flow credibility.
- Multi-element follow-on validation: target the NASA High-Order Workshop 2D multi-element airfoil case after the single-element solver is stable.
- Output formats:
  - Scalars and polars: JSON or CSV.
  - Meshes and fields: VTU/VTK XML for inspection in ParaView.
  - Restarts and heavy archives: HDF5 via `HDF.PInvoke`.
- Regression metrics: store `Cl`, `Cd`, `Cx`, `Cy`, surface `Cp`, skin-friction trends, residual drop, iteration count, and any failed-convergence signatures.

### Future GPU Path

- Keep residual, gradient, limiter, and smoother kernels expressed as flat face/cell loops so they can be ported to ILGPU with minimal algorithmic churn.
- Avoid virtual dispatch, reference-heavy mesh objects, and hidden allocations in the numerical path; those choices hurt CPU cache behavior now and block GPU kernels later.
- Port in stages: residual assembly first, then gradients and limiters, then implicit smoothers. Do not move the entire solver to GPU in one step.
- Keep ILGPU optional and behind a backend boundary. If profiling later proves that NVIDIA-only native CUDA is worth it, the backend seam already exists.

## Installation

```bash
# Core project
dotnet new classlib -f net10.0

# Geometry and validation tooling
dotnet add package NetTopologySuite --version 2.6.0
dotnet add package MathNet.Numerics --version 5.0.0
dotnet add package CsvHelper --version 33.1.0

# Performance and diagnostics
dotnet add package BenchmarkDotNet --version 0.15.8

# Optional heavy-data support
dotnet add package HDF.PInvoke --version 1.10.11

# Future GPU branch only
dotnet add package ILGPU --version 1.5.3
```

## Alternatives Considered

| Recommended | Alternative | When to Use Alternative |
|-------------|-------------|-------------------------|
| Custom hybrid mesher (advancing-layer quads + CDT fill) | Gmsh as an offline mesh generator | Use Gmsh only as an oracle or benchmark generator during development, not as an embedded runtime dependency. |
| NetTopologySuite for geometry hygiene | Clipper2 | Use Clipper2 if polygon offsetting or constrained triangulation becomes a preprocessing bottleneck after geometry has already been discretized into robust polylines. |
| Cell-centered compressible FVM with all-speed treatment | Coupled pressure-based FVM | Use a pressure-based route only if the scope hard-locks to low-speed incompressible flow and gives up a clean path to transonic extension. |
| Custom block sparse iterative solver path | MathNet sparse solvers | Use MathNet only for reference solves, tiny systems, or verification tooling. |
| ILGPU as the first GPU backend | Direct CUDA interop | Use direct CUDA only if the product later becomes NVIDIA-only and profiling proves the backend abstraction is the limiting factor. |

## What NOT to Use

| Avoid | Why | Use Instead |
|-------|-----|-------------|
| OpenFOAM as a runtime dependency | It brings back the heavyweight case-file/process model this project is explicitly trying to avoid, and it weakens in-process .NET embedding. | A native in-proc .NET solver with explicit import/export bridges for validation. |
| Gmsh as an embedded production dependency | The full tool is larger than needed for a fixed 2D airfoil mesher, and the official site states that integrating Gmsh into closed-source software requires a commercial license. | An in-house 2D mesher; keep Gmsh offline only for comparison and debugging. |
| MathNet.Numerics as the core CFD sparse backend | It is useful and stable, but it is not the right abstraction for face-based residual kernels, block preconditioning, or line-implicit CFD updates. | Custom face-based/block-sparse kernels, with MathNet limited to utilities and verification. |
| Pure all-triangle near-wall meshes | They make `y+` control and boundary-layer resolution much harder than layered cells, especially for SST on airfoils and slats/flaps. | Quad boundary layers with triangular far-field fill. |
| XFoil-style panel/boundary-layer architecture as the main solver | It cannot satisfy the project requirement for k-omega and SST RANS with low-Mach compressible capability and robust multi-element handling. | Compressible RANS finite volume. |
| GPU-first or CUDA-only architecture in v1 | It delays solver validation, makes debugging harder, and locks the roadmap to one vendor before the physics are trustworthy. | CPU-first validation with a clean accelerator backend seam. |

## Stack Patterns by Variant

**If the first milestone prioritizes convergence robustness over peak speed:**
- Use first-order startup for turbulence transport, then switch to limited second-order after the residual drops.
- Because this reduces early nonlinear fragility on stretched boundary-layer meshes.

**If the roadmap needs transonic capability later:**
- Keep the energy equation and the all-speed compressible flux path from day one.
- Because replacing a low-speed-only solver family later is a rewrite, not an upgrade.

**If the library must remain easy to ship inside a commercial closed-source host:**
- Keep the mesher and solver fully in-house and treat Gmsh as a development-only oracle.
- Because the official Gmsh licensing guidance explicitly restricts closed-source integration.

**If validation workflows start needing full fields and restarts, not just coefficients:**
- Add HDF5 restarts and VTU snapshots, but keep the public API focused on typed result objects.
- Because CSV and JSON are enough for scalar outputs but not for large field archives.

## Version Compatibility

| Package A | Compatible With | Notes |
|-----------|-----------------|-------|
| `.NET 10.0` | `NetTopologySuite 2.6.0` | Official NuGet package targets `netstandard2.0`; NuGet computes compatibility with `net10.0`. |
| `.NET 10.0` | `MathNet.Numerics 5.0.0` | Stable package is compatible with `net10.0`; note that a newer 6.0 line is still prerelease as of 2026-03-10. |
| `.NET 10.0` | `CsvHelper 33.1.0` | Official package targets `.NET 8.0` / `netstandard2.0` and is compatible with `net10.0`. |
| `.NET 10.0` | `BenchmarkDotNet 0.15.8` | Official package targets `.NET 6.0` / `netstandard2.0` and is compatible with `net10.0`. |
| `.NET 10.0` | `ILGPU 1.5.3` | Optional backend only; official package targets `.NET 5.0` / `netstandard2.1` and is compatible with `net10.0`. |
| `.NET 10.0` | `HDF.PInvoke 1.10.11` | Managed package is easy to reference, but deployment must also ship matching native HDF5 binaries. |

## Sources

- [Microsoft Learn: What's new in .NET 10](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10/overview) - verified .NET 10 LTS status, runtime/library focus areas, and C# 14.
- [.NET official support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) - verified support-window posture for .NET 10.
- [NuGet: NetTopologySuite 2.6.0](https://www.nuget.org/packages/NetTopologySuite/) - verified current stable version and `net10.0` compatibility.
- [NetTopologySuite docs](https://nettopologysuite.github.io/NetTopologySuite/) - verified scope as a 2D geometry/topology library.
- [NuGet: MathNet.Numerics 5.0.0](https://www.nuget.org/packages/MathNet.Numerics/) - verified current stable version, target frameworks, and that 6.0 remains prerelease.
- [NuGet: CsvHelper 33.1.0](https://www.nuget.org/packages/CsvHelper/) - verified current stable version and compatibility.
- [NuGet: HDF.PInvoke 1.10.11](https://www.nuget.org/packages/HDF.PInvoke/) - verified current version and that it wraps the HDF5 1.10 C API.
- [NuGet: BenchmarkDotNet 0.15.8](https://www.nuget.org/packages/BenchmarkDotNet/) - verified current stable version and compatibility.
- [NuGet: ILGPU 1.5.3](https://www.nuget.org/packages/ILGPU/) - verified current package version.
- [ILGPU GitHub README](https://github.com/m4rs-mt/ILGPU) - verified C#-only implementation, CPU accelerator, and no native dependencies in the core library.
- [TMBWG Turbulence Modeling Resource](https://tmbwg.github.io/turbmodels/index.html) - verified current authoritative turbulence-model and validation resource.
- [TMR Wilcox k-omega page](https://tmbwg.github.io/turbmodels/wilcox.html) - verified that Wilcox2006 is the latest standard form and captured the exact reference implementation.
- [TMR SST page](https://tmbwg.github.io/turbmodels/sst.html) - verified the standard SST formulation and implementation references.
- [TMR 2D NACA 0012 numerical-analysis case](https://tmbwg.github.io/turbmodels/naca0012numerics_val.html) - verified numerics-focused airfoil regression case.
- [TMR 2D NACA 0012 validation case](https://tmbwg.github.io/turbmodels/naca0012_val.html) - verified baseline validation conditions for low-speed compressible airfoil comparison.
- [TMR 2D NACA 4412 trailing-edge separation case](https://tmbwg.github.io/turbmodels/naca4412sep_val.html) - verified separated-flow validation target.
- [UIUC Airfoil Data Site](https://m-selig.ae.illinois.edu/ads.html) - verified availability of a large SELIG-style coordinate database for ingestion tests.
- [NASA Wind-US unstructured-solver tips](https://www.grc.nasa.gov/www/winddocs/user/tips_unstructured.html) - verified near-wall layered-cell guidance and SST recommendation on unstructured viscous problems.
- [NASA ETAU unstructured all-speed FV paper](https://ntrs.nasa.gov/api/citations/20070030207/downloads/20070030207.pdf) - verified a practical unstructured upwind finite-volume path from very low Mach to high Mach.
- [Triangle paper by Shewchuk](https://www.cs.cmu.edu/~quake/tripaper/triangle0.html) - verified constrained Delaunay/refinement foundations for a 2D quality mesher.
- [Gmsh official site](https://gmsh.info/) - verified current 4.15.1 release, scope, and GPL/commercial licensing constraints for integration.

---
*Stack research for: 2D airfoil CFD mesher and solver library in C#/.NET 10*
*Researched: 2026-03-10*
