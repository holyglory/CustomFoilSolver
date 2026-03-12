# Milestones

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
