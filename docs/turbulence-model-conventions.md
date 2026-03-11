# Turbulence Model Conventions

Phase 4 adds the first wall-resolved turbulence path on top of the Phase 3 low-Mach baseline.

- Library callers must select the turbulence model explicitly through `TurbulentRunRequest`; Phase 4 does not hide a default model.
- `TurbulenceInitializationPolicy` may be supplied explicitly, or omitted to use the documented default policy of `1%` turbulence intensity and a length scale of `0.07 * reference chord`.
- `TurbulentFlowSolver` reuses the verified Phase 3 warm-start path first, then advances turbulence fields on a shared steady RANS surface that preserves warnings, raw iteration history, and an in-memory restart handle.
- `StandardKOmegaModel` targets a Wilcox-style standard `k-omega` variant with explicit positivity floors and a wall-resolved near-wall omega limiter instead of silent wall functions.
- `SstKOmegaModel` targets an SST-style `k-omega` variant with documented blending and an eddy-viscosity limiter. The shared raw solve state shape is identical across `StandardKOmega` and `SstKOmega`; the selected model is echoed by both `ModelKind` and `ModelId`.
- Marginal wall-resolution inputs return `SOLV_WALL_RESOLUTION_WARNING`; completed runs may still proceed with warnings attached.
- Phase 4 Wave 1 still exposes only the raw turbulent solve surface. Aerodynamic outputs, `Cp`, and host-facing single-run result objects arrive in later Phase 4 waves.

The documented Phase 4 model ids are:

- `wilcox-2006-standard-k-omega`
- `menter-2003-sst-k-omega`
