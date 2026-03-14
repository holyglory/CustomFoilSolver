# Milestones

## v1.2 Visualization (Shipped: 2026-03-14)

**Phases completed:** 3 phases, 9 plans, 18 tasks  
**Git range:** `v1.1..27ce551`  
**Codebase at ship:** ~22.6k C# LOC across 191 `.cs` files

**Delivered:** A shipped visualization milestone that adds canonical field export, stable `VTK`/`CSV` artifacts, ordinary and benchmark visualization bundles, and an explicit opt-in solve-plus-visualization API.

**Key accomplishments:**
- Projected converged solver state into canonical field and surface export snapshots with `u`, `v`, speed magnitude, pressure, `k`, and `omega`.
- Added stable `VTK` and `CSV` field export writers plus the async `ExportSingleCaseAsync(...)` host API without widening `RunSingleAsync(...)`.
- Built a shared sampled-grid visualization core and deterministic ordinary-case review bundles for pressure, speed, `Cp`, and wall-shear-style inspection.
- Added promoted benchmark visualization packaging on the same shared export-to-visualization pipeline used by ordinary solved cases.
- Hardened the host surface with `RunSingleVisualizationAsync(...)`, quality presets and overrides, realized-quality reporting, and regression coverage that keeps visualization explicitly opt-in.

**Archives:**
- `milestones/v1.2-ROADMAP.md`
- `milestones/v1.2-REQUIREMENTS.md`
- `milestones/v1.2-MILESTONE-AUDIT.md`

---

## v1.1 Fidelity (Shipped: 2026-03-13)

**Phases completed:** 4 phases, 14 plans, 28 tasks  
**Git range:** `v1.0..a8051d6`  
**Codebase at ship:** ~19.8k C# LOC across 162 `.cs` files

**Delivered:** A shipped benchmark-trust milestone that turns validation from report-only review into a small blocking benchmark program with convergence evidence, promoted public-reference lanes, and stability gating.

**Key accomplishments:**
- Promoted the benchmark catalog, runner, and review artifacts onto the shipped library surface with explicit gate mode, rationale, provenance, and metric-level evidence.
- Added strict four-level convergence studies, typed readiness verdicts, and a companion readiness manifest that blocks dishonest `Blocking` promotion.
- Improved solver fidelity until one single-element lane (`naca0012-tmr-wt`) and one multi-element lane (`high-lift-public`) both passed as paired `Blocking` gates.
- Added dedicated blocking-suite execution with immediate-fail semantics, typed drift-vs-infrastructure classification, and full latest-failure evidence bundles.
- Kept the benchmark trust path coherent across manifests, host APIs, docs, and regression suites.

**Archives:**
- `milestones/v1.1-ROADMAP.md`
- `milestones/v1.1-REQUIREMENTS.md`
- `v1.1-MILESTONE-AUDIT.md`

---

## v1.0 MVP (Shipped: 2026-03-12)

**Phases completed:** 7 phases, 30 plans, 58 tasks  
**Git range:** `845267b..300ed22`  
**Codebase at ship:** ~14.3k C# LOC across 128 `.cs` files

**Delivered:** A shipped `.NET 10` airfoil CFD library with SELIG geometry import, in-process airfoil-aware meshing, steady low-Mach RANS with standard and SST `k-omega`, typed result evidence, and retained-point polar sweeps.

**Key accomplishments:**
- Imported and normalized single- and multi-element SELIG geometry with stable reference conventions and structured rejection diagnostics.
- Generated deterministic in-process 2D cartesian meshes with wall-layer treatment, wake/gap refinement, and mesh-quality gating.
- Built the steady low-Mach numerics core plus standard `k-omega` and SST `k-omega` turbulence execution on a shared solver surface.
- Added trustworthy single-run outputs with explicit terminal status, residual and force evidence, and public-reference validation artifacts.
- Exposed async host APIs for single-case and polar-sweep execution inside a `.NET 10` application without external runtime tooling.
- Delivered retained-point sweep execution, warm-start policy, and derived polar assembly with path-dependence checks.

**Archives:**
- `milestones/v1.0-ROADMAP.md`
- `milestones/v1.0-REQUIREMENTS.md`
- `milestones/v1.0-MILESTONE-AUDIT.md`

---
