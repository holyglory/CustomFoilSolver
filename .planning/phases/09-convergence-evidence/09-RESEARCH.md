# Phase 9: Convergence Evidence - Research

**Researched:** 2026-03-13
**Domain:** Convergence-study execution, review, and promotion prerequisites for benchmark-backed solver trust
**Confidence:** HIGH

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| `CONV-01` | User can generate convergence evidence for benchmark quantities of interest across a defined grid family | Build a source-owned convergence-study runner on top of the existing benchmark catalog and meshing seams, using one strict 4-level mesh family per benchmark case and reusing one prepared mesh per level across the case's declared angle list. |
| `CONV-02` | User can review discretization-uncertainty or convergence diagnostics for a candidate blocking benchmark case | Add a typed verdict surface with explicit reasons, per-angle and per-metric convergence summaries, runtime-status stability checks, and review artifacts projected from the same in-memory study result. |
| `CONV-03` | User cannot promote a benchmark case to `Blocking` when required convergence evidence is missing or inconclusive | Add a source-owned promotion-prerequisite contract so any future `Blocking` benchmark case must reference matching `Ready` convergence evidence with a stable case and mesh-family fingerprint. |
</phase_requirements>

## Summary

Phase 8 made benchmark identity, gate policy, and point-by-point drift review explicit, but it still evaluates one mesh per case and has no convergence proof. Phase 9 should add that missing proof without inventing a second benchmark system. The right architectural move is to layer a convergence-study runner on top of the existing `BenchmarkCatalog`, `BenchmarkRunner`, and `CustomFoilSolverFacade` seams so the study still uses the real geometry import, meshing, case preflight, and turbulence solve path.

The existing meshing surface already exposes the ingredients needed for a strict grid family: one mesh preset, deterministic intent-level overrides, deterministic recipe signatures, and surfaced mesh diagnostics. That means Phase 9 does not need a new mesher. It needs a documented refinement-family contract that derives four related levels from one benchmark case while keeping the same geometry, operating conditions, turbulence model, and angle list. Each level should be prepared once, then reused across that case's declared alphas so the study compares mesh family changes rather than setup churn.

The study verdict should stay strict and honest. NASA and ASME verification guidance supports using nested-grid evidence, observed-order or Richardson-style diagnostics, and explicit uncertainty summaries, but only when the grid family is coherent. For this codebase, the important behavioral rule is even simpler: if runtime terminal status drifts across levels for any tracked angle, the study is not `Ready`. Likewise, if the force metrics do not show credible refinement behavior, the result should be `Inconclusive` instead of manufacturing a false sense of certainty.

Phase 9 also has a policy implication that is easy to miss: once convergence evidence exists, the benchmark catalog cannot treat `Blocking` as an isolated manifest toggle anymore. Future promotion must be coupled to persisted convergence evidence with a stable fingerprint. The current public-reference cases remain `ReportOnly`, but the codebase should be ready to reject any future attempt to mark a case `Blocking` unless matching `Ready` evidence exists and is still current for the case definition and study-family contract.

**Primary recommendation:** plan Phase 9 as three sequential slices: `(09-01) strict four-level convergence-study contracts and execution`, `(09-02) convergence verdicts, diagnostics, and artifact projection`, and `(09-03) benchmark-promotion prerequisite enforcement tied to matching `Ready` evidence`.

## Standard Stack

### Core
| Library / Component | Version | Purpose | Why Standard |
|---------------------|---------|---------|--------------|
| `CustomFoilSolver` benchmark layer | current repo | Source-owned home for convergence-study contracts, runners, verdicts, and artifact writers | Phase 8 already established this project as the library-owned benchmark boundary. |
| `BenchmarkCatalog` and `BenchmarkRunner` | current repo | Reuse shipped benchmark identity, operating conditions, provenance, and point-review execution patterns | Prevents Phase 9 from creating a second benchmark-definition path. |
| `CustomFoilSolverFacade` prepare/solve seams | current repo | Reuse the actual geometry, mesh, preflight, and solver path at every grid level | Convergence evidence only builds trust if it exercises the shipped pipeline. |
| `CustomFoilSolver.Meshing` contracts | current repo | Define deterministic grid-family refinement through preset-plus-override inputs and recipe signatures | The mesher already exposes documented, deterministic intent-level controls. |
| `System.Text.Json` | .NET 10 BCL | Persist typed convergence summaries and any prerequisite metadata | Already used throughout the benchmark and artifact layers. |

### Supporting
| Library / Asset | Version | Purpose | When to Use |
|-----------------|---------|---------|-------------|
| `MeshGenerationOverrides`, `MeshSizingField`, `MeshRecipeMetadata` | current repo | Express and fingerprint strict grid-family refinement levels | Use when defining the four-level family and invalidation fingerprints. |
| `BenchmarkArtifactWriter` | current repo | Established pattern for projecting typed benchmark review payloads into JSON/Markdown/CSV | Reuse the same projection philosophy for convergence review artifacts. |
| `ValidationBenchmarkPlotWriter` | current repo | Existing SVG-writing style and review-plot precedent | Use as the reference style for Phase 9's plot suite. |
| `CustomFoilSolver.Tests` and `CustomFoilSolver.Numerics.Tests` | current repo | Host-facing contract coverage plus low-level bench/artifact coverage | Split tests by public benchmark-convergence contract versus projection fidelity. |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| Source-owned convergence studies layered on Phase 8 benchmarks | A numerics-test-only convergence harness | Faster initially, but fails the milestone goal that promotion prerequisites live on the shipped benchmark surface. |
| Strict four-level family derived from one preset and deterministic overrides | Any four accepted meshes that "look similar enough" | Violates the context decision that loosely comparable meshes do not count as promotion-grade evidence. |
| Typed convergence results feeding artifacts | Plot-only or Markdown-only convergence dossiers | Makes automation and review drift apart and weakens the future promotion gate. |
| Fingerprinted promotion prerequisites | Manual reviewer judgment before flipping `gateMode` | Too easy to bypass and too hard to keep synchronized in CI. |
| Reuse one prepared mesh per level across the case angle list | Re-mesh independently for every alpha | Adds setup noise and weakens the interpretation of level-to-level differences. |

## Architecture Patterns

### Pattern 1: One study equals one benchmark case across one strict mesh family
**What:** A convergence study should accept one shipped benchmark case and execute that case's full declared angle list across four documented mesh levels.

**When to use:** As the default and only promotion-grade study shape in Phase 9.

**Why:** This matches the context decision, keeps the evidence tied to the shipped benchmark surface, and avoids cherry-picking one favorable alpha.

### Pattern 2: Prepare once per level, solve many points on that prepared topology
**What:** For each level, import geometry and generate mesh once, then reuse the prepared topology across every declared angle in the case.

**When to use:** In the convergence runner implementation.

**Why:** This preserves a clean separation between mesh-family variation and angle-by-angle flow variation.

### Pattern 3: Separate raw study execution from convergence verdict assessment
**What:** Keep the level-by-level execution payload distinct from the verdict logic that computes `Ready`, `Inconclusive`, or `Failed`.

**When to use:** Between the runner and the convergence assessor.

**Why:** It keeps the raw evidence inspectable and lets later phases tighten promotion criteria without rewriting the execution layer.

### Pattern 4: Runtime-status stability is a first-class convergence signal
**What:** Treat terminal-status agreement across levels as part of the verdict, not as an afterthought hidden in notes.

**When to use:** In every per-angle and case-level convergence summary.

**Why:** The context explicitly says runtime-status drift blocks readiness, even if one metric trend looks numerically favorable.

### Pattern 5: Promotion eligibility must reference matching evidence, not just existence of a report
**What:** Any future `Blocking` benchmark case should require a matching convergence-evidence reference keyed to case identity and a staleness fingerprint.

**When to use:** In the benchmark catalog and promotion-prerequisite validation path.

**Why:** Without a match requirement, Phase 9 would generate evidence but still allow manual promotion to bypass it.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Mesh families | Ad hoc per-case mesh tweaks in test code | Source-owned four-level family definitions built from `MeshGenerationPreset` plus deterministic overrides | Keeps studies reproducible and reviewable. |
| Convergence verdicts | Spreadsheet math outside the repo | Typed assessor output plus projected artifacts | Keeps automation, docs, and review aligned. |
| Runtime stability handling | Free-form notes in Markdown | Explicit per-angle status-stability fields in the study result | Status drift is part of the pass/fail contract. |
| Promotion prerequisites | "Just flip `gateMode`" manifest edits | Fingerprinted readiness metadata checked by tests and catalog validation | Prevents silent bypass of convergence requirements. |
| Plot generation | A separate plotting stack or external notebook dependency | The existing lightweight SVG-writing pattern already used in validation tests | Keeps v1.1 focused on trust, not tooling sprawl. |

## Common Pitfalls

### Pitfall 1: Calling unrelated accepted meshes a convergence family
The mesher already has presets and overrides. Phase 9 should document one family policy and enforce it. Mixing unrelated settings would make the verdict meaningless.

### Pitfall 2: Letting alpha selection drift away from the shipped benchmark definition
The study unit must stay aligned with `BenchmarkCaseDefinition.AnglesOfAttackDegrees`. Promotion-grade evidence should not quietly become "best alpha only."

### Pitfall 3: Collapsing runtime-status drift into coefficient-drift math
A case that converges on one level and stalls on another is not a clean coefficient-convergence story. The typed result needs both lanes.

### Pitfall 4: Treating fine-grid agreement alone as enough
Two close fine-grid values without coherent family behavior should lead to `Inconclusive`, not `Ready`.

### Pitfall 5: Emitting review plots that are not projections of the typed result
If the SVG or Markdown recomputes different status logic than the typed DTOs, later promotion checks will drift from what reviewers see.

### Pitfall 6: Forgetting staleness after solver, benchmark, or family-definition changes
Phase 9 does not need a complex cache system, but it does need a stable fingerprint story so future promotions know when old evidence is no longer valid.

### Pitfall 7: Overreaching into solver-fidelity tuning
The current benchmark cases still drift and remain `ReportOnly`. Phase 9 should build the evidence contract, not pretend the solver is already ready for promotion.

## Code Examples

### Convergence study request surface
```csharp
public sealed record BenchmarkConvergenceRequest(
    string CaseId,
    string StudyProfileId);
```

### Level-by-level study payload
```csharp
public sealed record BenchmarkConvergenceLevelResult(
    string LevelId,
    string MeshFamilyFingerprint,
    BenchmarkCaseRunResult CaseResult,
    int CellCount);
```

### Case-level verdict surface
```csharp
public sealed record BenchmarkConvergenceStudyResult(
    BenchmarkCaseDefinition BenchmarkCase,
    BenchmarkConvergenceVerdict Verdict,
    IReadOnlyList<BenchmarkConvergenceLevelResult> Levels,
    IReadOnlyList<string> Reasons);
```

## Open Questions

1. **Should the grid-family schedule live inside the benchmark manifest or in a companion convergence-policy manifest?**
   - What we know: the benchmark manifest already defines the trusted case surface, but convergence families add a second concern with its own fingerprint and future invalidation needs.
   - Recommendation: keep the benchmark case definition stable and put grid-family policy plus readiness references in a companion convergence manifest or catalog.

2. **Which meshing knobs should define the family level progression?**
   - What we know: `TargetSurfacePointsPerBody`, `FirstLayerHeight`, wake length, farfield radius, and deterministic recipe signatures already exist.
   - Recommendation: use a documented subset of those knobs and keep the preset fixed per case so every level is clearly derived from one family policy.

3. **How large should the Phase 9 plot suite be?**
   - What we know: the context explicitly wants a full plot suite, but not at the cost of forking away from the typed payload.
   - Recommendation: include at least metric-vs-level trend plots, a per-angle status-stability view, and a compact case-summary chart; add more only if they reuse the same typed result cleanly.

## Sources

### Project sources
- `D:/Agents/CustomFoilSolver/.planning/ROADMAP.md`
- `D:/Agents/CustomFoilSolver/.planning/REQUIREMENTS.md`
- `D:/Agents/CustomFoilSolver/.planning/STATE.md`
- `D:/Agents/CustomFoilSolver/.planning/research/SUMMARY.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/08-benchmark-promotion-contract/08-RESEARCH.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/08-benchmark-promotion-contract/08-03-PLAN.md`
- `D:/Agents/CustomFoilSolver/docs/validation-benchmark-conventions.md`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkRunner.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkArtifactWriter.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkCaseRunResult.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkPointReview.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Services/ICustomFoilSolver.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Meshing/Contracts/MeshGenerationContracts.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Meshing/Sizing/MeshSizingField.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Meshing/Generation/SectionMesher.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkPlotWriter.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkReportWriter.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkRunTests.cs`

### Primary milestone references
- NASA TMR NACA 0012 numerical-analysis case
- NASA CFD verification and validation tutorial
- NASA spatial convergence guidance
- ASME V&V 20 benchmark credibility guidance

## Metadata

**Confidence breakdown:**
- Reusing the shipped benchmark and meshing seams: HIGH
- Four-level family design on top of current overrides and signatures: HIGH
- Verdict and artifact layering: HIGH
- Exact prerequisite-manifest shape for future `Blocking` promotion: MEDIUM

**Research date:** 2026-03-13
**Valid until:** 2026-06-13
