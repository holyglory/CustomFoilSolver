# Phase 5: Validation and Result Trust - Research

**Researched:** 2026-03-11
**Domain:** Convergence credibility, result provenance, and benchmark-backed trust checks for steady 2D RANS single-run outputs
**Confidence:** MEDIUM-HIGH

<user_constraints>
## User Constraints (from CONTEXT.md)

### Terminal status semantics
- `Converged` must require both residual improvement and force stabilization.
- `Diverged` must cover invalid or non-finite state and sustained runaway growth, not just `NaN` failure.
- `Stalled` means a run stays finite but materially plateaus before the iteration cap.
- `IterationLimitReached` must remain distinct from `Stalled`.

### Trust and provenance payload
- Keep the top-level runtime result compact and attach a dedicated trust/provenance evidence block.
- Preserve a full run fingerprint: turbulence model, operating conditions, medium data, reference-area conventions, and key mesh/solver assumptions.
- Expose full residual history and full force history, plus a compact stabilization summary.
- Keep heavy benchmark-comparison artifacts outside the runtime result DTO.

### Benchmark and confidence policy
- Prefer wind-tunnel data when available.
- Fall back to XFoil when experimental data is missing.
- Include multi-element cases from the start, not only single-element airfoils.
- Benchmark drift outside tolerance must fail validation checks and downgrade trust.
- The validation bench should emit paired polars, numerical error metrics, and per-point status summaries.

### Phase boundary
- Do not expose a new public sweep API in Phase 5.
- Internal sweep-style orchestration is acceptable only for validation-bench work.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| `SOLV-03` | User receives explicit solve status for each run, including converged, stalled, diverged, or iteration-limit reached | Add a first-class terminal-status enum and termination summary to the raw solve surface and the host-facing single-run outcome. |
| `SOLV-04` | User can retrieve solver diagnostics that include residual history and force-stabilization evidence for a run | Capture per-iteration force totals inside the solve loop, not only final-state outputs, and preserve them beside residual history. |
| `RESU-05` | User receives result metadata that makes the coefficient axis conventions and operating conditions unambiguous | Add provenance that echoes operating conditions, medium properties, derived Mach and Reynolds context, and the frozen coefficient/reference-area conventions. |
</phase_requirements>

## Summary

Phase 5 should be planned as two linked deliverables, matching the roadmap split:

1. Add explicit termination classification, evidence capture, and provenance to the runtime solve/result surfaces.
2. Add a separate benchmark and regression bench that detects drift against source-backed reference data without turning Phase 5 into a public sweep feature.

The main hidden work item is not the status enum. It is evidence capture. The current solver records residual-style iteration samples and final-state aerodynamic outputs, but it does not record per-iteration forces, terminal-status reasoning, or provenance rich enough to explain a result later. That means Phase 5 must touch the solve loop, the raw solve-state contract, the host-facing result contract, and the regression-fixture pattern together.

The second planning implication is that convergence credibility and benchmark trust are related but different. Residual and force behavior tell you whether one run appears numerically settled. Benchmark and regression checks tell you whether the solver build is still physically credible against known references. Plan those as separate lanes with separate artifacts and pass/fail meanings.

The third planning implication is that published validation cases are usually specified in `Mach`, `Re`, and `alpha`, while the current runtime input surface stores speed, medium properties, and mesh reference chord separately. Phase 5 should therefore add derived-condition reporting and an explicit benchmark-condition mapping policy. For example, with the current `Air` preset and `a = 340 m/s`, the NASA TMR NACA 0012 point `M = 0.15, Re = 6e6` only matches if reference chord is about `1.72 m` at `51 m/s`, or if speed is about `87.6 m/s` (`M ~ 0.258`) at chord `1.0`. Do not assume a published benchmark maps cleanly onto the default in-repo test cases.

**Primary recommendation:** plan Phase 5 around `(05-01) runtime trust evidence and terminal-status plumbing` and `(05-02) source-backed benchmark validation bench with internal sweep helpers and artifact generation`.

## Standard Stack

### Core
| Library / Component | Version | Purpose | Why Standard |
|---------------------|---------|---------|--------------|
| `CustomFoilSolver.Numerics.Solvers` | current repo | Extend `TurbulentFlowSolver` and `TurbulentSolveState` with termination classification and evidence capture | Keeps status logic adjacent to the iteration loop where the evidence is created. |
| `CustomFoilSolver.Numerics.Results` | current repo | Host-facing trust/provenance DTOs | Matches the existing pattern where runtime outputs live above the raw solve state. |
| `CustomFoilSolver.Numerics.Surface` | current repo | Reuse `SurfaceForceIntegrator` for per-iteration force totals and final aerodynamic outputs | Avoids inventing a second force-definition path for trust evidence. |
| `CustomFoilSolver.Cases` | current repo | Source of medium, freestream, and Mach-screening provenance | Keeps operating-condition metadata anchored to the validated case contract. |
| `CustomFoilSolver.Meshing` | current repo | Source of mesh preset and wall-spacing assumptions, especially `ValidationFarfield` | Validation work should reuse the documented drag-sensitive mesh preset instead of ad hoc overrides. |

### Supporting
| Library / Asset | Version | Purpose | When to Use |
|-----------------|---------|---------|-------------|
| `xUnit` test projects | current repo | Classification tests, regression fixtures, and benchmark gates | Continue the existing manifest-driven semantic test pattern. |
| `System.Text.Json` fixtures | current repo | Checked-in benchmark manifests and reference-data fixtures | Prefer vendored deterministic data over live downloads or scraping. |
| `NumericsTestCaseFactory` | current repo | Build validation cases from geometry and flow manifests | Extend the existing test-support pattern rather than inventing a new harness. |
| NASA Turbulence Modeling Resource (TMR) | official source | Single-element validation references, turbulence-model context, and reporting expectations | Use as a primary source for published airfoil benchmark cases. |
| NASA / NTRS multi-element datasets | official source | Public multi-element validation references | Use for the required multi-element trust lane from Phase 5 onward. |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| A dedicated termination classifier plus evidence collector | Residual-threshold checks embedded inline in `TurbulentFlowSolver` | Faster to code, but harder to test, tune, and keep machine-readable. |
| A broader single-run outcome envelope | Forcing failure states into the current finite-only `SingleRunResult` shape | Simpler on paper, but it encourages placeholder coefficients or contract breakage for diverged runs. |
| Internal validation sweep helper under tests | Public sweep orchestration in Phase 5 | Prematurely steals work from Phase 7 and expands the runtime API too early. |
| Checked-in reference fixtures | Downloading XFoil or experimental data during tests | Non-deterministic, slower, and fragile in CI. |

## Architecture Patterns

### Pattern 1: Separate runtime solve credibility from offline benchmark trust
**What:** Treat terminal status and trust evidence as per-run runtime data, while benchmark comparison remains an offline regression/validation lane.
**When to use:** Everywhere in Phase 5.
**Why:** A run can be numerically converged yet still disagree with experiment, and a benchmark suite can drift without any individual run knowing why.
**Example:**
```csharp
public enum SolveTerminalStatus
{
    Converged,
    Stalled,
    Diverged,
    IterationLimitReached,
}
```

### Pattern 2: Capture force evidence inside the iteration loop
**What:** After each turbulence iteration, record both residual-style fields and integrated force totals before deciding whether to continue.
**When to use:** In `TurbulentFlowSolver.RunCore(...)`.
**Why:** `SOLV-04` explicitly requires force-stabilization evidence. Final-state coefficients are not enough.
**Example:**
```csharp
var iterationEvidence = collector.RecordIteration(
    iteration: history.Count + 1,
    solveStateSnapshot,
    turbulenceMetrics,
    boundaryZoneMassFluxes);

var decision = classifier.Evaluate(history, iterationEvidence, maximumIterations);
if (decision.ShouldStop)
{
    break;
}
```

### Pattern 3: Keep raw solve state and host-facing result separate
**What:** Extend the raw solve state with terminal status and evidence, then map that to a compact host-facing outcome/result surface.
**When to use:** For all runtime status and provenance work.
**Why:** This matches the existing Phase 3 and 4 pattern and avoids hiding numerics detail behind a DTO.
**Example:**
```csharp
public sealed record SingleRunOutcome(
    SolveTerminalStatus Status,
    SingleRunAerodynamicOutputs? Outputs,
    SingleRunTrustEvidence Evidence,
    SingleRunProvenance Provenance,
    IReadOnlyList<CaseValidationDiagnostic> Warnings);
```

### Pattern 4: Propagate conventions and provenance from upstream contracts, not from inference
**What:** Build provenance from `SimulationCase`, `MeshRecipeMetadata`, and geometry reference conventions, then add derived Mach/Reynolds values explicitly.
**When to use:** In the runtime provenance builder and benchmark reports.
**Why:** `RESU-05` is about unambiguous interpretation. Re-deriving conventions from signs or coordinate spans is exactly what earlier phases avoided.
**Example:**
```csharp
var chordReynoldsNumber =
    (case.Medium.DensityKilogramsPerCubicMeter
        * case.Freestream.SpeedMetersPerSecond
        * case.Mesh.Recipe.ReferenceChord)
    / case.Medium.DynamicViscosityPascalSeconds;
```

### Pattern 5: Keep benchmark manifests semantic and source-backed
**What:** Define validation cases by geometry fixture, mesh preset, operating-point policy, reference source, expected tolerances, and whether the case is gating.
**When to use:** In Phase 5 benchmark fixtures.
**Why:** The repo already prefers semantic manifest oracles over raw snapshots, and the benchmark lane needs the same discipline.
**Example:**
```json
{
  "caseId": "naca0012-tmr-wt",
  "geometryCase": "accepted-baseline-single",
  "meshPreset": "ValidationFarfield",
  "referenceSource": {
    "kind": "WindTunnel",
    "sourceId": "NASA-TMR-NACA0012"
  },
  "anglesOfAttackDegrees": [0, 2, 4, 6, 8, 10],
  "tolerances": {
    "clAbs": 0.05,
    "cdAbs": 0.01
  },
  "gating": true
}
```

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Solve credibility | Residual-only convergence labels | Residual trends plus force stabilization plus invalid-state/runaway checks | NASA guidance recommends monitoring both residuals and integrated quantities. |
| Failure representation | Placeholder finite coefficients for diverged runs | A result or outcome surface that can represent missing aerodynamic outputs honestly | Prevents misleading "numbers" from looking valid. |
| Provenance | Heuristic reconstruction from mesh coordinates | Explicit provenance copied from case, mesh recipe, and frozen conventions | Keeps `RESU-05` machine-readable and stable. |
| Benchmark trust | Embedding plots or external reference traces in runtime DTOs | Separate benchmark reports and artifacts under tests or validation outputs | Matches the phase boundary and keeps runtime results compact. |
| Validation sweeps | A public sweep API in Phase 5 | Internal test-side sweep helpers only | Preserves the roadmap boundary with Phase 7. |
| External data access | Network calls or PDF scraping during test execution | Checked-in JSON or CSV reference fixtures with source metadata | Keeps CI deterministic and reviewable. |

## Common Pitfalls

### Pitfall 1: The current solve and result types assume finite successful outputs
`TurbulentIterationSample`, `SurfaceForceSummary`, `SurfacePressurePoint`, and `SingleRunResult` all validate finite values today. If a run diverges or produces non-finite fields, Phase 5 cannot simply "classify later." The planner must decide how divergence is detected before invalid records are constructed, and how non-successful runs are represented without inventing fake coefficients.

### Pitfall 2: Force-stabilization evidence does not exist yet
The current solver only stores residual-like history and final-state aerodynamic outputs. If Phase 5 does not add loop-time force capture, `SOLV-04` will not be satisfied honestly.

### Pitfall 3: `SolverMesh` does not currently preserve the full geometry reference convention block
The runtime solve path has `ReferenceChord` and wall-spacing assumptions in `MeshRecipeMetadata`, but not the full `AreaConvention`, `AxisConvention`, `UnitSpan`, or `ChordSource` surface from geometry import. Plan a propagation step or a centralized provenance builder so result metadata does not scatter hard-coded convention strings.

### Pitfall 4: The mesher's wall-spacing Reynolds assumption is not the same as the run's actual Reynolds number
`MeshWallSpacingAssumption.ReferenceReynoldsNumber` describes the mesh-design assumption. It does not replace the runtime Reynolds value implied by medium, speed, and reference chord. Provenance should report both when relevant and label them clearly.

### Pitfall 5: Validation cases are more sensitive than the current deterministic regression fixtures
Phase 4 fixtures run only a few iterations and mainly prove repeatability. Phase 5 benchmark cases will need higher iteration caps, drag-sensitive mesh policy, and per-case tolerance bands. Do not reuse the current fixture numbers as if they were trust thresholds.

### Pitfall 6: Multi-element validation will be harder than single-element validation
NASA high-lift blind-test summaries show lift and drag sensitivity, especially when flap gap or geometry details shift. Use separate tolerances by metric and by case. Do not assume a single-element `Cl` or `Cd` tolerance should transfer directly to multi-element cases.

### Pitfall 7: Mixing verification and validation into one failure meaning
Internal semantic-regression failures mean code drift against the repo's own locked expectations. Experimental-benchmark failures mean the solver no longer matches a public reference within tolerance. Both matter, but they should be reported separately.

### Pitfall 8: Letting plots become the gating artifact
Plots are useful for humans. Numeric tolerances and per-point status summaries should drive pass/fail. Generate plots from machine-readable outputs, not the other way around.

## Planning Guidance

### Recommended project structure for this phase
```text
src/
`-- CustomFoilSolver.Numerics/
    |-- Results/
    |-- Solvers/
    `-- Surface/
tests/
`-- CustomFoilSolver.Numerics.Tests/
    |-- Fixtures/
    |-- Results/
    |-- Solvers/
    `-- Validation/
docs/
`-- single-run-output-conventions.md
```

### Recommended plan split
- `05-01`: add terminal-status classification, per-iteration force evidence, provenance DTOs, and runtime result-surface changes.
- `05-02`: add source-backed benchmark manifests, internal validation sweeps, numeric tolerance gates, and report/artifact generation.

### Minimum useful verification in `05-01`
- Unit tests for the classifier on synthetic histories that cover `Converged`, `Stalled`, `Diverged`, and `IterationLimitReached`.
- Solver tests proving force history, residual history, and termination summaries are captured consistently.
- Result-contract tests proving provenance echoes model id, operating conditions, warnings, conventions, and mesh assumptions.
- Restart tests that define what happens when a run terminates early for convergence, stall, or divergence.

### Minimum useful verification in `05-02`
- One single-element source-backed validation case, ideally from NASA TMR or equivalent published data.
- One multi-element source-backed validation case from public experimental data.
- Numeric error metrics per AoA point plus a semantic pass/fail policy.
- A small gating corpus for CI and, optionally, a larger report-only corpus for deeper diagnostics.

### Specific planning implications from the current codebase
- `TurbulentFlowSolverOptions.IterationCount` currently behaves like a fixed loop count. The planner should decide whether Phase 5 reinterprets this as a maximum iteration cap with early stop.
- `TurbulentFlowSolver.RunSingle(...)` currently returns a finite-only `SingleRunResult`. The planner should decide whether to broaden the contract or add a wrapper/outcome surface so failed runs can still report status and evidence.
- `SurfaceForceIntegrator` is the right source of truth for force definitions, but per-iteration force capture should record totals only, not per-iteration `Cp` series, to keep evidence compact.
- `ValidationFarfield` should be the default benchmark mesh preset unless a specific case proves `SolverDefault` is adequate.
- Benchmark fixtures should carry source metadata and expected-condition metadata explicitly so future trust drift is reviewable in Git.

## Open Questions

1. **Should Phase 5 extend `SingleRunResult` directly, or introduce a broader `SingleRunOutcome` envelope?**
   - What we know: every run needs explicit status, but the current result type assumes valid finite coefficients and non-empty `Cp`.
   - Recommendation: prefer an outcome envelope if preserving the existing finite-output invariant matters.

2. **Should `IterationCount` become a maximum iteration cap with early stop?**
   - What we know: meaningful `Converged`, `Stalled`, and `Diverged` states are easier to defend if the loop can terminate early.
   - Recommendation: yes, but document the behavior clearly and keep tests explicit about early-stop expectations.

3. **Where should full convention metadata come from at runtime?**
   - What we know: the geometry layer already owns the canonical axis and area conventions, but the current solver path does not preserve all of them.
   - Recommendation: propagate a compact conventions/provenance record from geometry or mesh generation rather than copying string literals in numerics.

4. **What is the smallest acceptable benchmark corpus for Phase 5?**
   - What we know: the phase must include both single-element and multi-element trust lanes.
   - Recommendation: start with one gating single-element case and one gating multi-element case, then keep any broader corpus report-only until runtime cost is understood.

5. **How much benchmark trust belongs in the runtime result?**
   - What we know: heavy artifacts stay outside runtime DTOs.
   - Recommendation: keep runtime trust focused on local evidence and provenance; if benchmark pedigree needs to be referenced, use a small version or corpus identifier instead of embedding comparison data.

## Sources

### Primary sources
- NASA Turbulence Modeling Resource overview: [https://tmbwg.github.io/turbmodels/](https://tmbwg.github.io/turbmodels/)
- NASA TMR NACA 0012 validation case: [https://turbmodels.larc.nasa.gov/naca0012_val.html](https://turbmodels.larc.nasa.gov/naca0012_val.html)
- NASA TMR 2D and 3D validation overview: [https://turbmodels.larc.nasa.gov/validation/val.html](https://turbmodels.larc.nasa.gov/validation/val.html)
- NASA Glenn iterative convergence and convergence monitoring tutorial: [https://www.grc.nasa.gov/www/wind/valid/tutorial/spatconv.html](https://www.grc.nasa.gov/www/wind/valid/tutorial/spatconv.html)
- NPARC Alliance V&V archive home: [https://www.grc.nasa.gov/www/wind/valid/archive.html](https://www.grc.nasa.gov/www/wind/valid/archive.html)
- NASA Technical Memorandum 112858, high-lift blind test workshop: [https://ntrs.nasa.gov/citations/19970036024](https://ntrs.nasa.gov/citations/19970036024)

### Project sources
- `D:/Agents/CustomFoilSolver/.planning/phases/05-validation-and-result-trust/05-CONTEXT.md`
- `D:/Agents/CustomFoilSolver/.planning/ROADMAP.md`
- `D:/Agents/CustomFoilSolver/.planning/REQUIREMENTS.md`
- `D:/Agents/CustomFoilSolver/.planning/STATE.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/04-turbulence-solvers-and-single-case-outputs/04-VERIFICATION.md`
- `D:/Agents/CustomFoilSolver/docs/geometry-import-conventions.md`
- `D:/Agents/CustomFoilSolver/docs/flow-input-conventions.md`
- `D:/Agents/CustomFoilSolver/docs/low-mach-flow-conventions.md`
- `D:/Agents/CustomFoilSolver/docs/meshing-conventions.md`
- `D:/Agents/CustomFoilSolver/docs/turbulence-model-conventions.md`
- `D:/Agents/CustomFoilSolver/docs/single-run-output-conventions.md`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Cases/Contracts/SimulationCaseContracts.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Cases/Diagnostics/CaseValidationDiagnostics.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Geometry/Reference/ReferenceGeometryFactory.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Geometry/Sections/SectionGeometry.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Meshing/Contracts/MeshGenerationContracts.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Meshing/Domain/SolverMesh.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Results/SingleRunResult.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Solvers/SteadySolveState.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Solvers/TurbulentSolveState.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Surface/SurfaceForceIntegrator.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Surface/SurfacePressureExtractor.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Fixtures/Flow/baseline-flow-manifest.json`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Fixtures/Results/single-run-output-manifest.json`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Fixtures/Turbulence/model-selection-manifest.json`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Results/SingleRunResultTests.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Solvers/SteadyFlowSolverTests.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Solvers/TurbulentFlowSolverTests.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/TestSupport/NumericsTestCaseFactory.cs`

## Metadata

**Confidence breakdown:**
- Runtime termination and evidence architecture: HIGH
- Provenance and convention propagation needs: HIGH
- Benchmark-condition mapping and validation-lane structure: HIGH
- Exact benchmark corpus size and exact public result-shape choice: MEDIUM

**Research date:** 2026-03-11
**Valid until:** 2026-06-11
