# Architecture Research

**Domain:** CFD solver fidelity and benchmark-gate promotion for an existing library
**Researched:** 2026-03-12
**Confidence:** HIGH

## Standard Architecture

### System Overview

```text
+-----------------------------------------------------------+
|                 Host API / Facade Layer                   |
|   single-case runs, sweeps, typed results, progress       |
+---------------------------+-------------------------------+
                            |
+---------------------------v-------------------------------+
|              Runtime Solve and Evidence Layer             |
|  solver core, turbulence models, termination, provenance  |
+---------------------------+-------------------------------+
                            |
+---------------------------v-------------------------------+
|         Validation and Benchmark Promotion Layer          |
|  reference corpus, condition mapping, convergence, gates  |
+-------------------+-------------------+-------------------+
                    |                   |
     +--------------v-----+   +---------v--------------+
     | Solver Fidelity     |   | Benchmark Artifacts    |
     | improvements        |   | reports, margins,      |
     | numerics/model work |   | promotion dossiers     |
     +---------------------+   +------------------------+
```

### Component Responsibilities

| Component | Responsibility | Typical Implementation |
|-----------|----------------|------------------------|
| Benchmark corpus | Own official reference cases, conditions, tolerances, and provenance | Checked-in JSON/data manifests plus explicit case metadata |
| Promotion evaluator | Decide whether a case remains report-only or becomes blocking | Deterministic pass/fail logic over matched conditions, metrics, and convergence evidence |
| Convergence assessor | Quantify discretization confidence for promoted quantities | Nested-grid comparison, Richardson extrapolation, and uncertainty bands |
| Solver fidelity work lane | Improve physics/numerics where promoted cases still drift | Targeted solver and model changes in the production numerics path |
| Artifact writer | Emit reviewable evidence for CI and humans | Reuse the existing JSON/Markdown/CSV/SVG artifact flow |

## Recommended Project Structure

```text
src/
|-- CustomFoilSolver.Numerics/          # Production solver and fidelity fixes
|   |-- Solvers/                        # Solver-control and model execution changes
|   |-- Turbulence/                     # Model-level fidelity work where justified
|   `-- Validation/                     # Runtime-facing fidelity metadata if needed
|
|-- CustomFoilSolver/                   # Host-facing API stays stable
|   `-- Contracts/                      # Trust-tier/result metadata only if user-visible
|
tests/
|-- CustomFoilSolver.Numerics.Tests/
|   |-- Fixtures/Validation/            # Official benchmark inputs and provenance
|   |-- Validation/                     # Promotion, convergence, and artifact gates
|   `-- TestSupport/                    # Shared harness utilities
|
`-- CustomFoilSolver.Tests/             # Host API stability checks against fidelity changes
```

### Structure Rationale

- **Numerics remains the place for actual fidelity gains:** promoted gates are worthless if fixes land only in test scaffolding.
- **Validation stays test-first and artifact-driven:** benchmark promotion is a credibility contract, not a runtime side effect.
- **Host API changes should be minimal:** the milestone goal is better trust on the same surface, not a new public orchestration model.

## Architectural Patterns

### Pattern 1: Promotion Contract Over Raw Benchmark Data

**What:** Separate raw reference data from the explicit promotion rule set.
**When to use:** When the same reference case may remain `ReportOnly` for a time before promotion.
**Trade-offs:** Slightly more metadata, but much clearer trust semantics.

### Pattern 2: Convergence Before Promotion

**What:** Require convergence evidence as part of the promotion pipeline instead of an offline manual check.
**When to use:** For any candidate blocking case where discretization sensitivity could dominate the apparent error.
**Trade-offs:** More compute and fixture management, but far fewer false-confidence gates.

### Pattern 3: Solver-Fix Loop Anchored to Specific QoIs

**What:** Tie each solver fidelity change to a concrete quantity of interest such as `Cl`, `Cd`, or `Cp(x/c)` on a named benchmark case.
**When to use:** Throughout the milestone.
**Trade-offs:** Less broad than "overall improvement" efforts, but much more auditable.

## Data Flow

### Request Flow

```text
[Benchmark case definition]
    -> [Condition normalization]
    -> [Mesh / grid family selection]
    -> [Production solver run]
    -> [QoI extraction]
    -> [Convergence assessment]
    -> [Promotion evaluator]
    -> [Artifacts + gate result]
```

### Key Data Flows

1. **Candidate promotion flow:** reference case -> matched runtime conditions -> solver outputs -> convergence evidence -> promotion decision.
2. **Fidelity-improvement flow:** failing metric -> solver/numerics change -> rerun benchmark family -> updated evidence and gate status.

## Scaling Considerations

| Scale | Architecture Adjustments |
|-------|--------------------------|
| 1-5 promoted cases | Keep the entire flow in the current validation test suite |
| 5-20 promoted cases | Add clearer grouping by regime and benchmark family |
| 20+ promoted cases | Separate longer-running validation lanes from fast CI smoke gates |

### Scaling Priorities

1. **First bottleneck:** repeated high-cost nested-grid studies; solve by curating a small promotion subset.
2. **Second bottleneck:** artifact sprawl; solve with one deterministic dossier format per benchmark family.

## Anti-Patterns

### Anti-Pattern 1: Promotion by Tolerance Relaxation

**What people do:** loosen tolerances until the gate turns green.
**Why it's wrong:** the gate stops representing fidelity.
**Do this instead:** promote only when solver behavior improves under a stable, justified policy.

### Anti-Pattern 2: Validation Logic Hidden in Ad Hoc Test Code

**What people do:** bury promotion rules inside one-off test assertions.
**Why it's wrong:** the trust contract becomes opaque and hard to review.
**Do this instead:** keep corpus metadata, convergence evidence, and promotion rules explicit and artifact-backed.

## Integration Points

### Internal Boundaries

| Boundary | Communication | Notes |
|----------|---------------|-------|
| Numerics <-> Validation harness | Direct shared test harness and fixtures | Promotion logic must consume production outputs, not parallel surrogate calculations |
| Validation harness <-> Artifact writers | Shared comparison payload | Prevent drift between human-readable and machine-readable trust evidence |
| Validation harness <-> Host tests | Selected surface checks only | Host API should confirm stability, not re-own the fidelity logic |

## Sources

- NASA TMR NACA 0012 validation and numerics pages
- NASA CFD V&V tutorial and spatial convergence guidance
- ASME V&V 20 overview
- HLPW overview and goals

---
*Architecture research for: v1.1 Fidelity*
*Researched: 2026-03-12*
