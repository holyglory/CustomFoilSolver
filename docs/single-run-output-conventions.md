# Single-Run Output Conventions

Phase 4 Wave 3 adds the first host-facing aerodynamic result surface on top of the completed turbulent solve state.

- `TurbulentFlowSolver.RunSingle(...)` returns one `SingleRunResult` shape for both `StandardKOmega` and `SstKOmega`.
- `SingleRunResult.Metadata` echoes the executed turbulence model through both `ModelKind` and `ModelId`; the library does not infer or hide model selection.
- `Lift` and `Drag` are integrated from wall-face pressure plus shear only and resolved in freestream axes.
- `Cx` and `Cy` are the corresponding freestream-axis force coefficients, using the same drag-axis and lift-axis convention as `Lift` and `Drag`.
- `ReferenceArea` reuses the frozen section convention from earlier phases: `reference chord x unit span`, with `unit span = 1.0`.
- Completed runs that carry warnings, including wall-resolution warnings, still return aerodynamic totals and grouped `Cp` output.
- `CpByBody` is grouped by body identity in canonical body order, and each body series uses explicit wall-surface traversal from the compact topology rather than raw face-id order.

Phase 4 still does not classify terminal convergence credibility or declare benchmark trust. Those semantics arrive in Phase 5.
