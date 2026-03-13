# Phase 10: Promoted Case Fidelity - Research

**Researched:** 2026-03-13
**Domain:** benchmark-backed solver fidelity promotion for single-element and multi-element public-reference cases
**Confidence:** HIGH

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

### Promotion Targets
- Phase 10 should prefer the current shipped benchmark pair first: `naca0012-tmr-wt` for the single-element lane and `high-lift-public` for the multi-element lane.
- Target replacement is allowed only as a last resort. A lane may be swapped only if the current shipped case clearly cannot become a credible blocking candidate within this phase.
- Any replacement target must stay in the same role class: one single-element public-reference lane and one multi-element public-reference lane.
- Any replacement target must use public experimental or wind-tunnel pedigree. Phase 10 should not promote an XFoil-only or non-experimental fallback lane as the credible blocking case.

### Blocking Meaning
- A promoted blocking benchmark case should remain a full case-level gate, not a reduced promoted subset.
- A case only becomes `Blocking` when every declared angle in that case passes together under the shipped tolerance contract.
- Phase 10 should not redefine promoted lanes as per-angle blocking gates.

### Promotion Timing
- The milestone should hold both promotions until both the single-element and multi-element candidates are ready.
- Even if one lane becomes ready earlier, Phase 10 should not flip it to `Blocking` until the paired lane is also credible.
- Phase 10 success remains one promoted single-element case plus one promoted multi-element case, not "whichever one gets there first."

### Claude's Discretion
- Whether the current shipped pair can stay intact, or whether one side needs a last-resort replacement after honest evidence review.
- The exact fidelity-improvement path, as long as it does not hide behind narrowed benchmark scope or non-experimental target substitution.
- The exact proof package for "credible" promotion, as long as it respects the already-shipped benchmark and convergence contracts.
- The exact intermediate diagnostics and review artifacts used during tuning, as long as final promotion stays case-level and honest.

### Deferred Ideas (OUT OF SCOPE)
- Promoting more than one single-element case or more than one multi-element case in this milestone.
- Splitting one benchmark case into per-angle blocking lanes.
- Relaxing the source pedigree to allow non-experimental replacement targets.
- Partial promotion where one lane becomes blocking while the paired lane remains report-only.
- Long-term regression hardening for promoted lanes; that remains Phase 11.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| `FIDL-01` | User can rely on at least one single-element public-reference benchmark case that passes as a `Blocking` automated gate | Keep the current single-element case first, make any replacement explicit and source-owned, tune fidelity on the real benchmark plus convergence path, and only flip the selected lane to `Blocking` in the paired closeout once matching `Ready` evidence is current. |
| `FIDL-02` | User can rely on at least one multi-element public-reference benchmark case that passes as a `Blocking` automated gate | Keep the current multi-element case first, tune the real high-lift benchmark path with explicit gap-aware evidence refresh, and only promote the selected lane together with the single-element lane so the final blocking program stays paired and honest. |
</phase_requirements>

## Summary

Phase 8 and Phase 9 already established almost everything Phase 10 needs except the actual fidelity lift. The shipped library now owns benchmark identity, public-source pedigree, gate semantics, review artifacts, convergence studies, and the hard prerequisite that any `Blocking` case must have matching current `Ready` convergence evidence. That means Phase 10 should not invent a second benchmark system, a special-case tuning harness, or a relaxed notion of promotion. It should improve the real catalog-backed cases until one selected single-element lane and one selected multi-element lane can pass as honest case-level blocking gates.

The current benchmark surface already exposes the main tuning levers. `BenchmarkCaseDefinition` owns case identity, turbulence model, mesh preset, condition mapping, iteration cap, and tolerance bands. `BenchmarkCatalog.CreateSingleCaseRequest(...)` already has seams for mesh overrides and operating-point hints, while `BenchmarkConvergenceRunner` already regenerates deterministic family fingerprints and level definitions through the same catalog. Phase 10 should exploit those source-owned seams first, then make only the minimum meshing or numerics changes that the benchmark and convergence evidence actually justify.

The one missing governance piece is paired promotion honesty. Current gate-reason codes distinguish drift, convergence, and blocking success, but they do not yet express "this lane is ready, but Phase 10 is intentionally holding it until the paired lane is also ready." Phase 10 should therefore start by making selected promotion targets explicit and machine-readable, along with a paired-hold reason or equivalent contract so a ready single-element lane does not have to lie about still drifting. After that, the fidelity work can proceed lane by lane while both selected lanes remain `ReportOnly` until the final paired closeout flips both to `Blocking` together.

**Primary recommendation:** plan Phase 10 as four sequential slices: `(10-01) explicit promotion-target selection plus paired-hold gate semantics`, `(10-02) single-element lane becomes promotion-ready on the real benchmark and convergence path`, `(10-03) multi-element lane becomes promotion-ready on the real benchmark and convergence path`, `(10-04) both ready lanes flip to Blocking together and the paired gate contract is frozen in tests and docs`.

## Standard Stack

### Core
| Library / Component | Version | Purpose | Why Standard |
|---------------------|---------|---------|--------------|
| `CustomFoilSolver` benchmark layer | current repo | Own benchmark identity, target selection, gate policy, review payloads, and promotion eligibility | Phases 8 and 9 already made the shipped library the source of truth for benchmark trust. |
| `BenchmarkCatalog`, `BenchmarkRunner`, `BenchmarkConvergenceRunner`, `BenchmarkPromotionEligibility` | current repo | Reuse the exact benchmark execution, convergence, and blocking-prerequisite path that already exists | Promotion only has credibility if it stays on the same runtime path already exposed to the host. |
| `benchmark-manifest.json` + `benchmark-convergence-manifest.json` | current repo | Keep case definitions and readiness evidence machine-readable and Git-reviewable | Existing benchmark governance already prefers checked-in manifests over hidden code-only policy. |
| `BenchmarkCaseDefinition` plus embedded reference fixtures | current repo | Store mesh preset, model kind, tolerances, operating conditions, and public reference pedigree for each candidate lane | Phase 10 fidelity work needs to tune or replace cases through the same source-owned contract surface. |
| `CustomFoilSolverFacade` | current repo | Execute benchmark runs and convergence studies through the real geometry, meshing, preflight, and solver pipeline | Prevents a test-only promotion path from drifting away from the shipped API behavior. |

### Supporting
| Library / Asset | Version | Purpose | When to Use |
|-----------------|---------|---------|-------------|
| `MeshGenerationOverrides`, `MeshOperatingPointHint` | current repo | Case-level mesh tuning without inventing a new mesher or hidden benchmark path | Use first when the current benchmark preset needs a source-owned fidelity adjustment. |
| `TurbulentFlowSolverOptions` and current turbulence models | current repo | Raise iteration budget or relaxation behavior while staying inside shipped physics | Use before broader numerics rewrites; Phase 10 is fidelity improvement, not model expansion. |
| `BenchmarkArtifactWriter` and `BenchmarkConvergenceArtifactWriter` | current repo | Keep human review outputs synchronized with the typed benchmark and convergence results | Use for honest promotion review and for documenting why a case still is or is not ready. |
| `CustomFoilSolver.Tests` and `CustomFoilSolver.Numerics.Tests` | current repo | Freeze host-facing gate semantics plus lower-level fixture and artifact behavior | Split tests by source-owned contract versus benchmark bench behavior, as Phases 8 and 9 already do. |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| Improve or replace lanes through the shipped benchmark catalog | A separate tuning-only harness or hidden case table | Faster locally, but it would bypass the exact runtime and trust contracts that must become blocking. |
| Explicit companion promotion-target metadata | Ad hoc release-note decisions about which case is "the one that counts" | Too easy to swap to an easier case without a reviewable rationale. |
| Keep ready lanes report-only until the paired closeout | Promote whichever lane gets ready first | Violates the locked paired-promotion decision and creates an uneven blocking program. |
| Refresh case and family fingerprints whenever fidelity inputs change | Leave old readiness metadata in place after tuning | Breaks the already-shipped Phase 9 trust contract and risks false eligibility. |
| Full case-level promotion across all declared alphas | Promote only the easiest angles | Contradicts the locked case-level blocking rule and weakens benchmark credibility. |

## Architecture Patterns

### Pattern 1: Promotion target governance stays source-owned and explicit
**What:** Keep one machine-readable record of which single-element and multi-element lanes are the current promotion targets, why they were selected, and whether a replacement was approved.

**When to use:** At the start of Phase 10 before any fidelity tuning or lane swapping.

**Why:** The context allows replacement only as a last resort, so the selection and any swap must be reviewable in Git and testable in code.

### Pattern 2: Promotion-ready fidelity work happens on the real benchmark plus convergence path
**What:** Tune or replace the candidate lane through the existing benchmark case definition, reference fixture, convergence family, and real solver pipeline rather than through a one-off harness.

**When to use:** In the single-element and multi-element promotion-ready slices.

**Why:** A case only deserves `Blocking` authority if the exact catalog-backed benchmark and convergence path already says it passes.

### Pattern 3: Ready-but-held lanes need explicit paired-hold semantics
**What:** If one lane becomes promotion-ready first, keep it `ReportOnly` with an honest paired-hold reason rather than pretending the lane still drifts or still lacks convergence.

**When to use:** Between the first ready lane and the final paired closeout.

**Why:** The context locks simultaneous promotion, so the gate policy must be truthful during the hold period.

### Pattern 4: Final promotion is a catalog and eligibility flip, not a new runtime mode
**What:** Once both selected lanes pass their full cases and carry matching current `Ready` evidence, Phase 10 should only need to update gate mode and gate rationale on the existing benchmark contracts.

**When to use:** In the final paired closeout.

**Why:** Blocking is a trust-policy elevation on top of the existing runtime path, not a second execution mode.

### Pattern 5: Replacement must preserve role, pedigree, and whole-case scope
**What:** Any last-resort swap must remain one single-element or one multi-element public experimental lane, with full-case angles and matching convergence evidence.

**When to use:** Only if the current shipped lane clearly cannot become credible in this phase.

**Why:** This is the only way to honor the context's narrow replacement allowance without quietly weakening the benchmark program.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Promotion target selection | Release-note-only or hard-coded case picks | Source-owned companion promotion-target manifest plus tests | Keeps lane selection auditable and prevents hidden swaps. |
| Ready-vs-held semantics | Free-form gate-reason strings in tests or docs | Extend `BenchmarkGateReasonCode` and the existing benchmark contracts | Gate policy is already machine-readable; paired hold should be too. |
| Fidelity validation | A separate solver script or notebook that bypasses the catalog | `BenchmarkRunner` plus `BenchmarkConvergenceRunner` and the existing artifact writers | Promotion must reflect the same pipeline the host surface exposes. |
| Replacement evidence | Per-angle or cherry-picked success screenshots | Full case-level benchmark and convergence artifacts from the existing typed results | The locked scope requires whole-case blocking, not favorable subsets. |
| Promotion gating | Manual reviewer memory that a case was "good enough" | Existing `BenchmarkPromotionEligibility` plus refreshed fingerprints and tests | Phase 9 already established the machine-readable eligibility contract. |

## Common Pitfalls

### Pitfall 1: Promoting a lane without refreshing convergence fingerprints
Changing case definition, mesh family, or tuning inputs without updating the convergence manifest would create stale `Ready` evidence and break the trust contract established in Phase 9.

### Pitfall 2: Quietly replacing a hard case with an easier one
The context allows replacement only as a last resort. If a replacement is needed, the selected case, role match, and public-source pedigree have to be explicit and regression-tested.

### Pitfall 3: Letting a ready lane keep a false drift reason
If the single-element lane starts passing while the multi-element lane is still not ready, leaving `PublicReferenceDrift` in place would make the gate semantics dishonest. Phase 10 needs an explicit paired-hold state.

### Pitfall 4: Using a tuning path that bypasses the shipped library
If fidelity work happens in numerics-only helpers or scripts that do not flow through `BenchmarkCatalog` and `CustomFoilSolverFacade`, the promoted case may pass in development but not on the actual host surface.

### Pitfall 5: Promoting only the easy alphas
The phase success criteria and context both require full case-level promotion. A case that only passes some declared angles is still not ready.

### Pitfall 6: Mixing fidelity work with Phase 11 stability hardening
Phase 10 needs enough tests to freeze the initial promotion, but long-term blocking-lane regression hardening belongs to Phase 11. Do not widen the scope into a full ongoing bench program here.

## Code Examples

### Existing benchmark case contract already owns the fidelity levers
```csharp
public sealed record BenchmarkCaseDefinition(
    string CaseId,
    string DisplayName,
    string GeometryCase,
    MeshGenerationPreset MeshPreset,
    WorkingMediumPreset MediumPreset,
    TurbulenceModelKind ModelKind,
    string ReferenceDataPath,
    BenchmarkSource ReferenceSource,
    BenchmarkConditionMapping ConditionMapping,
    IReadOnlyList<double> AnglesOfAttackDegrees,
    int IterationCap,
    BenchmarkGatePolicy GatePolicy,
    BenchmarkMetricTolerances Tolerances);
```

### The catalog already has a seam for case-specific benchmark request tuning
```csharp
public SingleCaseSolveRequest CreateSingleCaseRequest(
    BenchmarkCaseDefinition benchmarkCase,
    double angleOfAttackDegrees,
    MeshGenerationPreset? meshPreset,
    MeshGenerationOverrides? meshOverrides,
    MeshOperatingPointHint? meshOperatingPointHint)
```

### Blocking promotion is already coupled to current `Ready` evidence
```csharp
public static BenchmarkPromotionEligibility Evaluate(
    BenchmarkCaseDefinition benchmarkCase,
    string caseFingerprint,
    string familyFingerprint,
    BenchmarkConvergenceEvidenceEntry? evidence)
```

## Open Questions

1. **Does Phase 10 need a dedicated paired-hold gate-reason code?**
   - What we know: current reason codes cover drift, convergence, and successful blocking promotion, but not "ready and intentionally held for the paired lane."
   - Recommendation: yes. Add an explicit paired-hold reason so a ready lane does not have to pretend it still drifts.

2. **Where should target selection live if a replacement becomes necessary?**
   - What we know: the codebase already favors companion manifests for adjacent trust concerns (`benchmark-convergence-manifest.json`).
   - Recommendation: keep benchmark case execution inputs on the benchmark case definition, but store lane selection and replacement rationale in a separate promotion-target manifest.

3. **How much solver or meshing change should Phase 10 tolerate?**
   - What we know: the current benchmark layer already exposes mesh preset, model kind, iteration cap, overrides, and operating-point seams.
   - Recommendation: exhaust case-definition and source-owned benchmark tuning levers first; only then make the minimum shared meshing or numerics changes justified by the benchmark and convergence evidence.

## Sources

### Project sources
- `D:/Agents/CustomFoilSolver/.planning/ROADMAP.md`
- `D:/Agents/CustomFoilSolver/.planning/REQUIREMENTS.md`
- `D:/Agents/CustomFoilSolver/.planning/STATE.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/10-promoted-case-fidelity/10-CONTEXT.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/08-benchmark-promotion-contract/08-RESEARCH.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/09-convergence-evidence/09-RESEARCH.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/08-benchmark-promotion-contract/08-03-SUMMARY.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/09-convergence-evidence/09-03-SUMMARY.md`
- `D:/Agents/CustomFoilSolver/docs/validation-benchmark-conventions.md`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkCaseDefinition.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkRunner.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceRunner.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkPromotionEligibility.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Numerics/Solvers/TurbulentFlowSolver.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver.Meshing/Contracts/MeshGenerationContracts.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkCatalogTests.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkRunTests.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkConvergenceRunTests.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkPromotionEligibilityTests.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-convergence-manifest.json`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/naca0012-tmr-reference.json`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/high-lift-reference.json`

## Metadata

**Confidence breakdown:**
- Source-owned promotion-governance and paired-hold contract shape: HIGH
- Reusing the existing benchmark and convergence execution path for fidelity promotion: HIGH
- Whether the current shipped pair can stay intact without replacement: MEDIUM
- Exact amount of solver or meshing retuning needed for the two selected lanes: MEDIUM

**Research date:** 2026-03-13
**Valid until:** 2026-06-13
