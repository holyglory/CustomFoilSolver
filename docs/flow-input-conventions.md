# Flow Input Conventions

Phase 3 freezes the host-facing flow-input contract around immutable in-memory case definitions:

- `SimulationCase` consumes the accepted `SolverMesh` directly and keeps the mesh fixed while freestream orientation changes.
- `FreestreamDefinition.SpeedMetersPerSecond` is a positive scalar in SI units.
- `FreestreamDefinition.AngleOfAttackDegrees` is a scalar in degrees, where positive angle of attack means the freestream rotates nose-up relative to the fixed mesh and geometry axes.
- Freestream direction is derived internally from the scalar angle, so later phases do not rotate or regenerate the mesh to change incidence.

Working-medium behavior stays explicit:

- Built-in presets are intentionally small in Phase 3 and currently include `Air` and `Water`.
- Preset media carry documented density, dynamic-viscosity, and reference speed-of-sound values directly in the contract.
- Custom media remain library-native and in-memory: callers supply explicit density and dynamic viscosity, plus the reference speed of sound needed for Mach-based envelope screening.

Operating-envelope handling is preflight metadata, not a solver-time surprise:

- Invalid properties and invalid freestream scalars reject early with stable `FLOW_*` diagnostics.
- Mach screening uses the working medium reference speed of sound and a conservative Phase 3 guidance limit of Mach 0.30.
- Cases above that limit remain accepted with structured warning diagnostics so later numerics and trust phases can decide whether to continue.
