# Phase 8: Benchmark Promotion Contract - Research

**Researched:** 2026-03-12
**Domain:** Formalizing the shipped benchmark corpus into an explicit, reviewable promotion contract for CustomFoilSolver
**Confidence:** HIGH

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| `BENC-01` | User can run a shipped public-reference benchmark case using the exact reference conditions and provenance defined by the validation corpus | Reuse the existing benchmark manifest, reference fixtures, and solver pipeline, but move the case-definition contract and runner out of test-only internals into a source-owned benchmark surface. |
| `BENC-02` | User can see whether a benchmark case is `ReportOnly` or `Blocking`, with explicit reason for that status | Treat gate mode as first-class contract metadata, with an explicit rationale field rather than only an enum in fixtures and tests. |
| `BENC-03` | User can review the per-metric pass/fail results and tolerances that determine benchmark status | Keep one comparison payload as the source of truth for JSON, Markdown, CSV, and any host-facing review surface so metric status, tolerances, and remaining margins cannot drift apart. |
</phase_requirements>

## Summary

Phase 5 already built the seed of the benchmark contract, but it lives almost entirely inside the numerics test project. The manifest in `tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json`, the internal types in `ValidationBenchmarkHarness.cs`, and the generated artifact path in `ValidationBenchmarkReportWriter.cs` already encode source pedigree, operating-condition mapping, gate mode, metric tolerances, and case-level pass or fail. That means Phase 8 should not invent a new benchmark philosophy. It should turn the existing test-only semantics into a formal, reviewable benchmark-promotion surface.

The main planning implication is scope discipline. Phase 8 is about the benchmark contract, not convergence evidence and not solver improvement. NASA and ASME guidance already captured in the milestone research support explicit conditions, explicit source provenance, and explicit gate semantics as prerequisites for trust. But they also imply that convergence evidence belongs in the next phase, and actual fidelity promotion belongs later still. Phase 8 should therefore freeze what a benchmark case means, how it is executed, how gate mode and gate rationale are represented, and how per-metric pass or fail is exposed for review. It should not promote current drifting cases to `Blocking`, and it should not pull grid-family studies forward.

The second planning implication is architecture placement. The current benchmark model is buried under `tests/.../TestSupport` as `internal` types. That is good enough for Phase 5 diagnostics, but not good enough for a milestone whose goal is that users can inspect and trust the benchmark-promotion contract. Phase 8 needs a source-owned benchmark contract layer and benchmark runner boundary that can be exercised outside a single xUnit file while still reusing the real `Geometry -> Meshing -> Cases -> Numerics` pipeline. The top-level `CustomFoilSolver` project is the natural home because it already owns the host-facing facade and orchestration surface.

The third planning implication is data ownership. The checked-in JSON fixtures are already the right source of truth for reference values and provenance, but some semantics still exist only implicitly in code or prose. A benchmark case needs explicit rationale for its gate mode, clear machine-readable published-versus-achieved condition mapping, explicit per-metric comparison results, and a stable artifact contract that reviewers and automation read from the same payload. The plan should tighten these contracts before any fidelity promotion work starts.

**Primary recommendation:** plan Phase 8 as three sequential slices: `(08-01) source-owned benchmark contract and fixture-loading boundary`, `(08-02) benchmark execution and result-review surface reusing the shipped solver facade`, and `(08-03) contract hardening through docs, artifact conventions, and regression tests that freeze gate rationale plus metric-level review behavior`.

## Standard Stack

### Core
| Library / Component | Version | Purpose | Why Standard |
|---------------------|---------|---------|--------------|
| `CustomFoilSolver` top-level project | current repo | Public orchestration layer for benchmark execution and review surfaces | Already owns the host-facing facade and is the right layer for source-owned benchmark services. |
| Existing domain projects (`Geometry`, `Meshing`, `Cases`, `Numerics`) | current repo | Real execution path for benchmark cases | Prevents benchmark drift between "validation mode" and the actual shipped solver pipeline. |
| Checked-in JSON benchmark corpus | current repo | Source of truth for reference data, provenance, conditions, and tolerances | The repo already stores benchmark definitions in Git; Phase 8 should formalize, not replace, that corpus. |
| `System.Text.Json` | .NET 10 BCL | Manifest/reference serialization and round-trip review payloads | Already used in the current benchmark harness and report writer. |
| Existing host facade pattern | current repo | Stable place to expose benchmark execution without inventing a new orchestration model | Keeps v1.1 aligned with the "trust on the shipped surface" goal. |

### Supporting
| Library / Asset | Version | Purpose | When to Use |
|-----------------|---------|---------|-------------|
| `docs/validation-benchmark-conventions.md` | current repo | Human-readable benchmark trust policy | Extend it when formalizing gate rationale and review semantics. |
| `ValidationBenchmarkHarness` | current repo | Seed implementation for case loading, condition mapping, and execution | Reuse its execution semantics, but stop treating it as the only benchmark contract home. |
| `ValidationBenchmarkReportWriter` | current repo | Shared artifact writer pattern for machine and human outputs | Use it as the model for a stable comparison payload feeding every review artifact. |
| `CustomFoilSolver.Tests` and `CustomFoilSolver.Numerics.Tests` | current repo | Regression tests for host-facing benchmark contracts and low-level benchmark semantics | Split tests by host boundary versus core comparison correctness. |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| Source-owned benchmark contracts in `src/CustomFoilSolver` | Keep benchmark definitions entirely under `tests/.../TestSupport` | Faster short-term, but fails the milestone goal that the promotion contract be inspectable and trustworthy outside a single test harness. |
| Reuse the existing `ICustomFoilSolver` orchestration path | Build a separate benchmark-only execution pipeline | Creates avoidable drift between benchmark runs and the shipped solver path. |
| One comparison payload feeding all review artifacts | Separate bespoke JSON, Markdown, and CSV builders with duplicated logic | Easier to start, but risks semantic drift between automation and human review. |
| Explicit gate rationale in data/contracts | Infer rationale from enum value, docs, or test names | Too implicit for a phase whose purpose is making promotion policy reviewable. |
| Keep current public-reference lanes as `ReportOnly` in Phase 8 | Promote a case to `Blocking` during contract work | Violates the roadmap boundary by skipping convergence evidence and solver-fidelity work. |

## Architecture Patterns

### Pattern 1: Promote benchmark definitions from test support to a source-owned contract surface
**What:** Create source-owned types for benchmark case definition, source pedigree, condition mapping, gate mode, gate rationale, tolerances, point-level reference data, and comparison results.

**When to use:** As the foundation of every Phase 8 benchmark operation.

**Why:** The current definitions are accurate but trapped inside internal test support, which is too weak a boundary for a milestone about benchmark trust.

**Example:**
```csharp
public sealed record BenchmarkCaseDefinition(
    string CaseId,
    string DisplayName,
    BenchmarkSource Source,
    BenchmarkConditionMapping Conditions,
    BenchmarkGatePolicy GatePolicy,
    BenchmarkMetricTolerances Tolerances,
    IReadOnlyList<double> AnglesOfAttackDegrees);

public sealed record BenchmarkGatePolicy(
    BenchmarkGateMode Mode,
    string Reason);
```

### Pattern 2: Reuse one real execution path for benchmark runs
**What:** Benchmark execution should reuse the shipped geometry import, mesh generation, case preflight, and turbulence solve path rather than reimplementing it under tests.

**When to use:** For every shipped benchmark run surface.

**Why:** A benchmark contract only builds trust if it exercises the real solver path users rely on.

**Example:**
```csharp
public interface IBenchmarkRunner
{
    Task<BenchmarkCaseRunResult> RunCaseAsync(
        string caseId,
        CancellationToken cancellationToken = default);
}
```

### Pattern 3: Separate contract from promotion eligibility
**What:** Phase 8 should expose gate mode and gate rationale, but treat promotion to `Blocking` as external policy constrained by later convergence and fidelity phases.

**When to use:** In benchmark case metadata and docs.

**Why:** Prevents Phase 8 from collapsing into Phase 9 or 10.

### Pattern 4: Use one comparison payload as the source of truth for review surfaces
**What:** JSON summary, Markdown, CSV, and any host-facing review result should be projections of one typed comparison payload that already contains metric deltas, tolerances, remaining margins, and runtime-status evaluation.

**When to use:** For every artifact or user-review surface.

**Why:** This keeps machine gating and human review aligned.

### Pattern 5: Preserve published-versus-achieved condition mapping explicitly
**What:** Every benchmark point review should echo published Mach/Reynolds inputs, the runtime speed policy used, achieved runtime values, and reference chord.

**When to use:** In benchmark result DTOs and generated artifacts.

**Why:** Phase 8 trust depends on exact case definition, not just coefficient comparison.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Benchmark execution path | A separate solver path hidden in tests | The existing host/domain pipeline used by the shipped facade | Avoids "benchmark mode" drift. |
| Gate semantics | Boolean `gating` flags or inferred policy | Explicit `GateMode` plus rationale/authority metadata | Phase 8 needs human-reviewable promotion semantics. |
| Review artifacts | Independent serializers with duplicated status math | One typed comparison payload projected into JSON/Markdown/CSV/SVG | Keeps automation and review aligned. |
| Source pedigree | Ad hoc notes in docs or test names | Checked-in per-case and per-point provenance fields | Provenance must stay machine-readable. |
| Promotion logic | Early convergence or solver-accuracy decisions | A contract-only benchmark surface that defers promotion proof to Phase 9+ | Preserves roadmap boundaries. |

## Common Pitfalls

### Pitfall 1: Leaving the benchmark contract trapped in internal test-only types
The current harness is good evidence that the semantics exist, but Phase 8 fails if the promotion contract remains accessible only through `internal` xUnit support classes.

### Pitfall 2: Conflating gate mode with current pass or fail
`ReportOnly` versus `Blocking` is policy. `Passed` versus `ToleranceExceeded` or `RuntimeStatusProblem` is observed run outcome. The plan must keep those concepts distinct.

### Pitfall 3: Pulling convergence evidence into the contract phase
NASA and ASME guidance support convergence evidence as a promotion prerequisite, but that belongs to Phase 9. If Phase 8 starts building grid-family studies, the milestone sequence collapses.

### Pitfall 4: Promoting current public-reference cases too early
Both checked-in public reference lanes are intentionally `ReportOnly` today. Phase 8 should make that limitation explicit and reviewable, not hide it or over-correct it.

### Pitfall 5: Duplicating condition mapping logic across manifests, code, and docs
Published Mach, Reynolds, explicit speed policy, and runtime reference chord already exist in the harness. Phase 8 should centralize and expose them, not fork them.

### Pitfall 6: Letting human-facing artifacts drift from machine gating
If Markdown or CSV computes its own status text independently of the comparison payload, reviewers will see a different contract than automation sees.

### Pitfall 7: Flattening benchmark review into raw runtime DTOs
`SingleRunOutcome` is necessary but insufficient. Benchmark review must also expose source pedigree, gate policy, tolerances, and published-versus-achieved condition mapping.

## Code Examples

### Benchmark contract loader
```csharp
public sealed class BenchmarkCatalog
{
    public IReadOnlyList<BenchmarkCaseDefinition> LoadCases(string rootPath)
    {
        var manifest = JsonSerializer.Deserialize<BenchmarkManifest>(
            File.ReadAllText(Path.Combine(rootPath, "benchmark-manifest.json")),
            SerializerOptions)
            ?? throw new InvalidOperationException("Failed to load benchmark manifest.");

        return manifest.Cases;
    }
}
```

### Metric-level review result
```csharp
public sealed record BenchmarkMetricReview(
    string MetricId,
    double ReferenceValue,
    double RuntimeValue,
    double AbsoluteError,
    double AllowedAbsoluteError,
    double RemainingMargin,
    bool Passed);
```

### Case review surface
```csharp
public sealed record BenchmarkCaseRunResult(
    BenchmarkCaseDefinition Case,
    BenchmarkGatePolicy GatePolicy,
    IReadOnlyList<BenchmarkPointReview> Points,
    bool Passed);
```

## Open Questions

1. **Should the benchmark surface live entirely inside `src/CustomFoilSolver`, or should it get a dedicated source project?**
   - What we know: the benchmark contract must stop being test-only, and the top-level host project already owns orchestration.
   - Recommendation: keep Phase 8 in `src/CustomFoilSolver` unless a separate project is needed for packaging clarity later.

2. **How much of the current artifact writer belongs in the public benchmark review surface versus test utilities?**
   - What we know: one shared comparison payload is necessary; public file emission may or may not need to be first-class yet.
   - Recommendation: make the comparison result and review semantics first-class in Phase 8, and keep actual artifact writing thin until the contract settles.

3. **Should gate rationale be a free-form note or a constrained enum plus note?**
   - What we know: `Blocking` versus `ReportOnly` reason needs to be explicit and reviewable.
   - Recommendation: use a constrained reason code plus human note if the planner wants stronger machine review later.

## Sources

### Project sources
- `D:/Agents/CustomFoilSolver/.planning/ROADMAP.md`
- `D:/Agents/CustomFoilSolver/.planning/REQUIREMENTS.md`
- `D:/Agents/CustomFoilSolver/.planning/STATE.md`
- `D:/Agents/CustomFoilSolver/.planning/research/SUMMARY.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/05-validation-and-result-trust/05-05-SUMMARY.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/05-validation-and-result-trust/05-VERIFICATION.md`
- `D:/Agents/CustomFoilSolver/docs/validation-benchmark-conventions.md`
- `D:/Agents/CustomFoilSolver/docs/library-api-conventions.md`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/benchmark-manifest.json`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/naca0012-tmr-reference.json`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Fixtures/Validation/high-lift-reference.json`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/TestSupport/ValidationBenchmarkHarness.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkBenchTests.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Validation/ValidationBenchmarkReportWriter.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Services/ICustomFoilSolver.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Services/CustomFoilSolverFacade.cs`

### Primary milestone references
- NASA TMR NACA 0012 validation case
- NASA CFD verification and validation tutorial
- ASME V&V 20 benchmark credibility guidance

## Metadata

**Confidence breakdown:**
- Benchmark contract boundary: HIGH
- Architecture placement in the existing solution: HIGH
- Artifact/review payload approach: HIGH
- Exact packaging split for public benchmark services: MEDIUM

**Research date:** 2026-03-12
**Valid until:** 2026-06-12
