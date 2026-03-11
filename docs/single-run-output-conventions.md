# Single-Run Output Conventions

Phase 5 replaces the finite-only host surface with an explicit runtime outcome envelope.

- `TurbulentFlowSolver.RunSingle(...)` returns `SingleRunOutcome`.
- `SingleRunOutcome.Status` is always explicit: `Converged`, `Stalled`, `Diverged`, or `IterationLimitReached`.
- `TurbulentFlowSolverOptions.IterationCount` is a maximum iteration cap, not a promise that every run executes exactly that many iterations.
- `SingleRunOutcome.Outputs` carries the existing finite `SingleRunResult` leaf only when the run is classified as `Converged`. The runtime contract rejects any attempt to attach outputs to `Stalled`, `Diverged`, or `IterationLimitReached`, and it also rejects `Converged` outcomes that omit outputs.
- `SingleRunOutcome.Evidence.ResidualHistory` preserves the per-iteration residual samples used for classification.
- `SingleRunOutcome.Evidence.ForceHistory` preserves the per-iteration integrated force totals derived from `SurfaceForceIntegrator`, not a second force-definition path.
- `SingleRunOutcome.Evidence.Termination` records the machine-readable reason code, evaluation-window settings, trigger iteration, recent residual-improvement ratio, recent force-stabilization delta, and runaway-growth ratio when applicable.
- `Converged` requires both residual improvement and force stabilization over the classifier window.
- `Diverged` covers invalid-state detection and sustained runaway residual growth before invalid aerodynamic outputs are constructed.
- The invalid-state divergence boundary sits inside the live turbulence loop: non-finite flow fields, turbulence fields, residuals, boundary fluxes, or integrated force evidence now map to `SolveTerminalStatus.Diverged` before iteration samples or host outputs can throw.
- `Stalled` means the run stayed finite but plateaued materially before the iteration cap.
- `IterationLimitReached` is distinct from `Stalled`; hitting the cap alone does not imply a plateau.
- `SingleRunOutcome.Provenance` echoes the executed turbulence model, medium properties, freestream speed and angle of attack, derived Mach and chord Reynolds context, mesh preset and wall-spacing assumptions, and the frozen chord-source, axis, unit-span, and reference-area conventions propagated from upstream geometry metadata.
- `SingleRunResult.Metadata` still echoes `ModelKind` and `ModelId` for the finite aerodynamic output leaf.
- `Lift`, `Drag`, `Cx`, and `Cy` continue to be integrated from wall-face pressure plus shear and resolved in freestream axes.
- `ReferenceArea` still follows the frozen section convention: `reference chord x unit span`, with `unit span = 1.0`.
- `CpByBody` remains grouped by body identity in canonical body order, using explicit wall-surface traversal from the compact topology rather than raw face-id order.
