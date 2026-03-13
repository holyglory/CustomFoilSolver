# Phase 11: Blocking Gate Stability - Research

**Researched:** 2026-03-13
**Domain:** Keeping the promoted blocking benchmark pair dependable under ongoing solver and benchmark-contract changes
**Confidence:** HIGH

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| `FIDL-03` | User can keep promoted benchmark gates stable under automated regression checks as solver changes land | Reuse the promoted pair from Phase 10 as a tiny authoritative stability program, add explicit failure classification for drift versus infrastructure faults, and freeze failure-evidence behavior so a single miss is reviewable and blocking. |
</phase_requirements>

## Summary

Phase 10 already did the hard credibility work. The project now has exactly two promoted `Blocking` benchmark lanes, one single-element and one multi-element, and both are backed by current convergence evidence plus passing host and numerics suites. That means Phase 11 should not reopen fidelity, promotion criteria, or benchmark selection. Its job is narrower: make those promoted lanes dependable as a living automation gate while future solver changes continue to land.

The first planning implication is authority. The promoted pair must remain the only blocking benchmark surface in this phase. The current benchmark stack already exposes gate mode, gate reason, benchmark fingerprints, convergence-family fingerprints, and typed case-review results. That is enough to build a source-owned blocking stability runner rather than another general benchmark facility. The runner should execute only the promoted pair, fail immediately on the first miss, and classify whether the failure came from declared aerodynamic drift or from an infrastructure fault. That distinction matters operationally even though both outcomes must still fail automation.

The second planning implication is evidence packaging. The repo already has synchronized benchmark artifacts through `BenchmarkArtifactWriter` and convergence artifacts through `BenchmarkConvergenceArtifactWriter`, but those are general review outputs, not an explicit blocking-gate failure bundle. Phase 11 should build on those patterns rather than inventing a new artifact language. A failed promoted lane should always emit the full benchmark-side artifact set plus the convergence fingerprint context that explains what contract the run was measured against. The report should start with expected-versus-actual differences so reviewers see drift immediately, and the default local retention policy should keep only the newest failure bundle rather than growing a history mechanism.

The third planning implication is test shape. Phase 10 tests prove the promoted pair currently passes, but that is not the same as hardening future gate behavior. Phase 11 needs tests that prove immediate-fail semantics, prove failure classification stays machine-readable, prove failure artifacts are emitted for both aerodynamic misses and infrastructure faults, and prove the promoted suite is still tied to the checked-in benchmark plus convergence fingerprints. The implementation can remain narrow if the tests freeze those behaviors at the host-facing and numerics-facing layers.

**Primary recommendation:** plan Phase 11 as three sequential slices: `(11-01) source-owned blocking stability execution and failure classification for the promoted pair`, `(11-02) latest-failure artifact bundle and reviewer-first failure reporting with benchmark plus convergence fingerprints`, and `(11-03) regression hardening, docs, and final suite-policy freeze around the promoted blocking pair`.

## Standard Stack

### Core
| Library / Component | Version | Purpose | Why Standard |
|---------------------|---------|---------|--------------|
| `CustomFoilSolver` top-level benchmark layer | current repo | Source-owned home for promoted-pair stability orchestration and typed failure reporting | The benchmark contract already lives on the shipped library surface after Phases 8-10. |
| Promoted benchmark catalog and gate policy | current repo | Source of truth for which lanes are blocking and why | Phase 11 should consume the promoted pair, not rediscover it. |
| Existing benchmark and convergence manifests | current repo | Fingerprint-bearing contract surfaces for benchmark and readiness evidence | Stability evidence must stay tied to the checked-in contract. |
| `System.Text.Json` and existing artifact-writing conventions | .NET 10 BCL / current repo | Stable machine-readable failure output and synchronized human-readable projections | Already used throughout the benchmark and convergence review path. |

### Supporting
| Library / Asset | Version | Purpose | When to Use |
|-----------------|---------|---------|-------------|
| `BenchmarkArtifactWriter` | current repo | JSON/Markdown/CSV benchmark review projection | Reuse for benchmark-side blocking-failure evidence instead of inventing a second report format. |
| `BenchmarkConvergenceArtifactWriter` | current repo | JSON/Markdown/CSV/SVG convergence evidence projection | Reuse its fingerprint-aware evidence pattern so stability failures show the current readiness contract. |
| `BenchmarkRunTests` and `ValidationBenchmarkBenchTests` | current repo | Existing promoted-lane pass/fail regression coverage | Extend them into stability semantics instead of duplicating benchmark execution logic elsewhere. |
| `BenchmarkCatalog` / promotion eligibility surfaces | current repo | Existing promoted-pair and fingerprint governance | Stability orchestration should remain aligned with the same authoritative catalog and readiness data. |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| A promoted-pair-only stability runner | Re-run the entire benchmark catalog as a gate | Wider, slower, and violates the deliberate Phase 10 choice that exactly two lanes are blocking. |
| Explicit drift-versus-infrastructure classification | One undifferentiated benchmark failure status | Simpler, but weaker operationally because it hides whether solver behavior changed or the execution environment broke. |
| Latest-failure-only retention by default | Keep a full local archive of every failure bundle | More history, but adds storage and policy scope the context explicitly deferred. |
| Failure reports led by expected-versus-actual differences | Raw logs or raw solver summaries first | Harder to review and obscures the benchmark contract delta reviewers care about first. |
| Reuse existing benchmark/convergence artifact patterns | Build a separate blocking-gate-only reporting format | Creates a second evidence path that can drift from the established benchmark contract surface. |

## Architecture Patterns

### Pattern 1: Treat the promoted pair as a tiny authoritative stability program
**What:** Introduce a source-owned runner and typed result for the blocking suite that executes only the two promoted lanes and preserves the first-failure semantics required by Phase 11.

**When to use:** For every automated blocking-gate stability run.

**Why:** Phase 11 is about preserving trust in the already-promoted pair, not broadening the benchmark surface.

### Pattern 2: Separate failure cause classification from gate outcome
**What:** Both aerodynamic drift and infrastructure faults fail automation, but the typed result should distinguish them explicitly.

**When to use:** In suite-level and case-level blocking stability results.

**Why:** Reviewers need to know whether to investigate solver behavior, benchmark-contract drift, or the execution environment.

### Pattern 3: Reuse synchronized artifact writers under a failure-focused envelope
**What:** Compose the existing benchmark and convergence artifact patterns into a dedicated failure bundle that always includes benchmark and readiness fingerprints plus expected-versus-actual deltas first.

**When to use:** For any promoted-lane stability failure.

**Why:** It keeps evidence consistent with existing benchmark review semantics while making failure triage faster.

### Pattern 4: Keep retention policy source-owned and intentionally narrow
**What:** Default to retaining only the newest failure bundle for the promoted suite.

**When to use:** In the blocking-gate artifact writer and any facade-level helper.

**Why:** The context explicitly rejects building a long local archive policy in Phase 11.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Stability execution scope | A full benchmark-matrix scheduler | A promoted-pair runner keyed from the catalog's blocking lanes | The authoritative gate surface is intentionally tiny. |
| Failure evidence | Ad hoc text dumps | Typed result payloads projected through the existing artifact conventions | Keeps machine and human review aligned. |
| Failure classification | String parsing or log heuristics | Explicit typed enums/reason codes for drift versus infrastructure | Stability policy needs machine-readable outcomes. |
| Contract identity | Loose notes in docs | Checked-in benchmark and convergence fingerprints carried into failure outputs | Reviewers need to know exactly what contract changed or remained fixed. |
| Retention behavior | Implicit temp-file cleanup | Source-owned latest-failure policy with deterministic output paths | Makes local automation behavior reviewable and testable. |

## Common Pitfalls

### Pitfall 1: Reopening fidelity or promotion work during the stability phase
Phase 10 already selected and promoted the blocking pair. Phase 11 should assume that pair is authoritative and focus only on keeping the gate dependable.

### Pitfall 2: Treating every failure as "benchmark drift"
Infrastructure breakage also needs to fail the gate, but it must remain distinguishable from solver or contract drift.

### Pitfall 3: Emitting only a summary on failure
The context is explicit that a failed promoted lane must always produce the full evidence bundle.

### Pitfall 4: Letting failure outputs lose benchmark or convergence identity
Without both fingerprints, reviewers cannot tell whether the miss came from changed runtime behavior or a changed checked-in contract.

### Pitfall 5: Building a historical archive policy by accident
Phase 11 should keep the default retention rule minimal: latest failure only.

### Pitfall 6: Freezing only pass-path tests
Stability hardening requires failure-path assertions: immediate fail, explicit classification, and artifact emission.

## Code Examples

### Blocking stability suite result
```csharp
public sealed record BlockingBenchmarkSuiteResult(
    IReadOnlyList<BlockingBenchmarkCaseResult> Cases,
    BlockingBenchmarkFailureKind? FailureKind,
    bool Passed);
```

### Failure classification
```csharp
public enum BlockingBenchmarkFailureKind
{
    BenchmarkDrift,
    InfrastructureFault
}
```

### Failure bundle metadata
```csharp
public sealed record BlockingBenchmarkFailureEvidence(
    string BenchmarkFingerprint,
    string ConvergenceFingerprint,
    string SummaryMarkdownPath,
    string JsonPath,
    string CsvPath);
```

## Open Questions

1. **Where should the blocking stability runner live?**
   - What we know: the promoted benchmark contract already lives in `src/CustomFoilSolver`, and the authoritative gate is host-facing.
   - Recommendation: keep the runner in the top-level benchmark layer rather than pushing it back into test support.

2. **Should the suite stop after the first failing case or finish the currently-started case and then stop?**
   - What we know: the context requires immediate automation failure on a single failed promoted run.
   - Recommendation: finish the current case result cleanly, then stop the suite before launching the next case.

3. **Does Phase 11 need to finalize when the promoted suite runs automatically?**
   - What we know: trigger timing was left open in context.
   - Recommendation: freeze only the suite contract and artifacts in this phase; keep CI/workflow wiring thin unless current tests already need a concrete trigger statement in docs.

## Sources

### Project sources
- `D:/Agents/CustomFoilSolver/.planning/ROADMAP.md`
- `D:/Agents/CustomFoilSolver/.planning/REQUIREMENTS.md`
- `D:/Agents/CustomFoilSolver/.planning/STATE.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/11-blocking-gate-stability/11-CONTEXT.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/10-promoted-case-fidelity/10-05-SUMMARY.md`
- `D:/Agents/CustomFoilSolver/.planning/phases/10-promoted-case-fidelity/10-VERIFICATION.md`
- `D:/Agents/CustomFoilSolver/docs/validation-benchmark-conventions.md`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkCatalog.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkPromotionEligibility.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkArtifactWriter.cs`
- `D:/Agents/CustomFoilSolver/src/CustomFoilSolver/Benchmarks/BenchmarkConvergenceArtifactWriter.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Tests/Benchmarks/BenchmarkRunTests.cs`
- `D:/Agents/CustomFoilSolver/tests/CustomFoilSolver.Numerics.Tests/Benchmarks/ValidationBenchmarkBenchTests.cs`
