# Low-Mach Flow Conventions

Phase 3 freezes the first steady baseline flow path around a documented low-Mach model and explicit warning semantics:

- `SteadyFlowSolver` runs synchronously in-process on a validated `SimulationCase` and accepted `SolverMesh`.
- `LowMachFlowModel` derives freestream velocity from scalar speed plus scalar angle of attack; positive angle of attack remains nose-up and therefore produces positive `VelocityY`.
- The v1 baseline model reuses the case medium density, dynamic viscosity, and reference speed of sound directly, and initializes freestream static pressure from `p = rho a^2 / gamma` with `gamma = 1.4`.
- The steady iteration path seeds a small deterministic perturbation and relaxes back toward the freestream state so raw iteration history and in-memory restart snapshots stay repeatable on the same mesh.
- Phase 3 continues to treat Mach `0.30` as a conservative guidance limit. Cases above that limit may still run, but they carry `FLOW_MACH_LIMIT_EXCEEDED_WARNING`.

Boundary behavior stays intentionally narrow in this phase:

- Farfield faces use the freestream state derived from scalar speed and angle of attack.
- Wall and symmetry faces force zero boundary mass flux in the baseline path.
- The returned solve surface exposes raw iteration history, typed mutable field state, explicit warning codes, and an in-memory restart handle only.

Phase 3 explicitly does not introduce aerodynamic coefficient extraction, turbulence transport, asynchronous execution wrappers, or disk-backed restart serialization.
