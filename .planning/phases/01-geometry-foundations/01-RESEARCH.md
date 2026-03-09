# Phase 1 Research: Geometry Foundations

**Phase:** 1 - Geometry Foundations
**Researched:** 2026-03-10
**Status:** Ready for planning
**Confidence:** High on phase boundaries and format conventions; medium on tolerance policy details that still need project decisions

## Executive Summary

Phase 1 is not "parse a `.dat` file." It is the point where the project locks the geometry contract that every later phase will trust. The planner should treat this phase as three concrete workstreams: (1) build a typed SELIG import contract and canonical section model, (2) enforce topology-safe validation with machine-readable diagnostics, and (3) define reference chord and area conventions plus regression fixtures that freeze the behavior.

The most important planning decision is to make the canonical artifact richer than a point list. The output of import should be an immutable section object with stable element identity, canonical coordinates in physical units, explicit reference geometry metadata, and structured diagnostics describing both applied cleanups and rejected conditions. Later phases should consume that artifact directly rather than reinterpreting raw coordinates.

The most important boundary decision is to allow only non-topology-changing cleanup automatically. Trimming comments, removing repeated points, deduplicating an exact repeated trailing-edge endpoint, and normalizing winding are safe. Anything that changes topology or hides ambiguity, such as repairing self-intersections or merging nearly overlapping bodies, should be rejected and surfaced as a validation error.

The most important multi-element decision is to keep element identity explicit all the way through the API. Multi-element import should be represented primarily as a typed list of named element inputs. "Combined payload" support should be implemented as one request object that still contains explicit element boundaries, not as a heuristic parser over one concatenated text blob.

## What The Planner Must Lock Up Front

1. The canonical geometry artifact shape, including which metadata later phases can rely on without recomputation.
2. The exact boundary between safe normalization and hard rejection.
3. How the importer identifies the reference chord axis and when caller hints are required.
4. The multi-element import contract, especially how element identity and ordering are preserved.
5. The diagnostics schema and stable error/normalization codes.
6. The fixture strategy that proves the importer preserves identity, scale, and conventions across both accepted and rejected cases.

## Normative Facts That Matter

- The current UIUC standard `.dat` archive defines SELIG-format coordinates in this order: upper-surface trailing edge to leading edge to lower-surface trailing edge, with the first line carrying the airfoil name/description. UIUC also states that `.dat` files on the site may contain `#` comment lines anywhere, and tools should handle them accordingly.
- XFOIL documents the normalized airfoil convention as leading edge at `(0,0)` and trailing edge at `(1,0)`, and its coordinate reader accepts either clockwise or counterclockwise traversal around the leading edge. Planning implication: Phase 1 should canonicalize traversal and frame rather than rejecting an otherwise valid loop because it arrived in reverse order.
- The UIUC site distinguishes between the standard SELIG archive and Lednicer-format archives. Planning implication: the Phase 1 importer should either reject non-SELIG ordering explicitly or require the caller to declare the input format. It should not silently guess.
- UIUC also documents an old XFOIL header edge case for names beginning with `T` or `F`. Planning implication: the first non-comment line should be treated as opaque display metadata only, never as something with semantic meaning to the importer.
- The NASA TMR 2D multielement verification case defines a 3-element section with geometry units in meters and a local chord of 1 meter measured with the flap and slat stowed. Planning implication: multi-element reference chord can be a section-level convention that is not derivable from the current deflected outline, so the API must carry it explicitly.
- NASA TMR also warns that exact minimum distance to the nearest wall matters near sharp convex corners such as an airfoil trailing edge. Planning implication: Phase 1 should preserve enough topology and element separation for a later exact wall-distance implementation; it must not collapse or blur sharp corners now.
- NetTopologySuite `IsValidOp` exposes a `ValidationError`, and `Polygonizer` exposes dangles, cut edges, and invalid ring lines. Planning implication: diagnostics can be machine-readable without inventing custom computational geometry from scratch.
- NetTopologySuite `GeometryFixer` explicitly processes even valid inputs and may alter them. Planning implication: do not put `GeometryFixer` in the automatic import path as a silent cleanup step.

## Standard Stack

- Use the `.NET 10` / `C#` direction already established in project research and keep Phase 1 purely in-process.
- Use `NetTopologySuite` for ring validity, self-intersection detection, polygonization diagnostics, point-in-polygon checks, and overlap/containment queries.
- Keep the SELIG parser hand-rolled and small. The format is simple enough, and the project-specific behavior is in the validation and conventions, not in the text tokenization.
- Use plain fixture assets in the repo plus test code in the future implementation phase. No external runtime geometry tools are needed for this phase.
- Use UIUC standard-format files for single-element corpus fixtures and NASA TMR multielement geometry for at least one authoritative multi-body regression anchor.

## Architecture Patterns

### Pattern 1: Source Payload -> Parsed Points -> Canonical Section -> Validation Report

Do not collapse parsing, normalization, and validation into one opaque method. The planner should keep these as explicit stages:

1. Parse raw SELIG text into source points and source metadata.
2. Normalize only safe surface-order and duplicate-point issues.
3. Build canonical section and element objects in physical units.
4. Run topology validation and emit diagnostics.
5. Return either a rejected import report or an accepted canonical section plus diagnostics.

Planning implication:
- This maps directly to Plan `01-01` for parser/model work and Plan `01-02` for validation/diagnostics work.

### Pattern 2: Separate Source Representation From Canonical Representation

The source format is an ordered airfoil coordinate list. The canonical format should not stay coupled to that serialization shape.

Recommended canonical object graph:

- `SectionGeometry`
  - `Elements[]`
  - `ReferenceGeometry`
  - `CanonicalFrame`
  - `Diagnostics`
  - `SourceSummary`
- `SectionElement`
  - `ElementId`
  - `InputOrder`
  - `SourceName`
  - `CanonicalLoop`
  - `LeadingEdge`
  - `TrailingEdgeUpper`
  - `TrailingEdgeLower`
  - `TrailingEdgeMidpoint`
  - `NormalizationEvents[]`

Planning implication:
- The planner should not let later phases depend on raw text or raw point arrays. They should depend on `SectionGeometry`.

### Pattern 3: Element Identity Is First-Class, Not Reconstructed Later

For multi-element sections, preserve:

- caller-provided `ElementId`
- input order
- optional element label/source name
- per-element raw payload provenance

Do not sort elements by `x`, area, or centroid and call that identity. That will break regression stability and later force accounting.

Planning implication:
- The public request type should accept a collection of element inputs. Auto-generated IDs are acceptable only as a fallback, and they must be stable and deterministic.

### Pattern 4: Reference Geometry Is Its Own Immutable Value Object

Later phases need a single source of truth for coefficient normalization. The import result should therefore carry a dedicated `ReferenceGeometry` object with:

- `ReferenceChord`
- `ReferenceArea`
- `UnitSpan`
- `ChordConvention`
- `AreaConvention`
- `SourceOfTruth`

Planning implication:
- Plan `01-03` should define this object and freeze its semantics before any meshing or solver work starts.

## Canonical Geometry Representation

The planner should aim for the following opinionated contract.

### Import Request

Recommended shape:

```csharp
public sealed record GeometryImportRequest(
    IReadOnlyList<GeometryElementInput> Elements,
    double PhysicalReferenceChord,
    GeometryInputFormat InputFormat = GeometryInputFormat.Selig,
    GeometryFrameHint? FrameHint = null,
    string? SectionName = null);

public sealed record GeometryElementInput(
    string ElementId,
    string RawText,
    string? SourceName = null);
```

Key decisions:

- `PhysicalReferenceChord` should always be explicit in the request, even for normalized single-airfoil input. This keeps physical scale unambiguous and avoids later Reynolds-number confusion.
- For multi-element sections, `PhysicalReferenceChord` is mandatory and section-level.
- `FrameHint` should be optional, but Phase 1 should reserve a place for it because not every geometry can be normalized unambiguously from coordinates alone.
- `InputFormat` should default to SELIG and reject unsupported formats explicitly.

### Accepted Import Result

Recommended shape:

```csharp
public sealed record GeometryImportResult(
    bool Accepted,
    SectionGeometry? Geometry,
    GeometryDiagnostics Diagnostics);
```

What `SectionGeometry` should contain:

- coordinates in physical units
- one closed loop per element
- preserved sharp trailing-edge geometry if thickness is real
- a canonical section frame
- stable leading-edge and trailing-edge feature points
- section-level reference chord and area metadata

What it should not contain:

- guessed solver assumptions
- mesh-specific discretization
- silent topological repairs

## Validation And Normalization Boundary

This is the most important planning material in the phase.

### Safe Automatic Cleanup

These should be allowed automatically and reported as normalization events:

- strip header line and `#` comments
- ignore blank lines
- parse standard SELIG coordinate rows
- remove exact duplicate consecutive points
- remove an exact or tolerance-equal repeated closing point at the trailing edge
- normalize winding/orientation once the loop is formed, including reversed traversal of an otherwise valid airfoil loop
- remove zero-length segments created by duplicate-point removal
- apply rigid transform into the canonical frame after the reference axis is known

Planning implication:
- Every automatic cleanup must emit a machine-readable event with the element ID and enough detail for regression checks.

### Hard Rejects

These should fail import:

- non-finite numbers or parse failures
- unsupported format or ambiguous format declaration
- too few unique points after safe cleanup
- self-intersection or disconnected polygon interior
- non-noded linework that cannot form a valid polygon
- overlapping elements
- one element fully containing another when the contract expects isolated bodies
- near-contact or gap ambiguity below the chosen coincidence tolerance
- inability to determine a valid canonical reference axis without caller help
- any combined payload whose element boundaries are inferred heuristically rather than declared

Planning implication:
- Plan `01-02` needs a clear tolerance policy document or implementation note. Without one, "near-contact" and "duplicate point" will stay subjective and regress later.
- Phase 1 should keep the hard rejection floor tied to topology validity and canonicalization ambiguity. More aggressive minimum-feature-size or meshing-fit limits belong primarily to Phase 2 unless the project can justify a numeric threshold already in this phase.

### What Not To Do Automatically

- Do not call `GeometryFixer` and accept the modified output as if the source were valid.
- Do not merge nearly coincident points across different elements.
- Do not repair self-intersections into a different polygon.
- Do not infer missing element separators from blank lines or comments.
- Do not derive multi-element reference chord from the current deflected envelope.

These all change meaning, not just cleanliness.

## Multi-Element Modeling Decisions

This is where the planner can avoid a lot of future rework.

### Primary API Shape

The primary multi-element contract should be:

- one section request
- many named element payloads
- one section-level physical reference chord
- optional caller frame hint

Inference:
- This is the safest way to satisfy the project requirement that multi-element sections may be supplied "as separate element inputs or as one combined payload" without inventing a non-standard raw-text concatenation format.

### Combined Payload Support

Recommended interpretation of "combined payload":

- a typed wrapper object that still contains explicit element entries
- not one raw `.dat` string that the importer tries to split by blank lines

Reason:
- UIUC-standard files already allow comments and blank-line noise, so using whitespace as a multi-element delimiter conflicts with the tolerance requirement and creates ambiguity.

### Element Ordering

Preserve input order exactly. Later code can add optional semantic roles such as `Slat`, `Main`, or `Flap`, but Phase 1 should not require aerodynamic role inference.

### Reference Chord Convention

Recommended rule:

- single-element section: reference chord may be computed from the canonical reference axis of the imported element, but the physical magnitude still comes from the explicit request chord
- multi-element section: reference chord is always section-level and caller-supplied; default documentation should describe it as the physical section chord convention used for the case, not the span of the deflected outer envelope

This matches the Phase 1 context and is consistent with NASA TMR's multielement verification convention of using the stowed chord.

## Diagnostics Shape

Diagnostics should be an API contract, not a log string.

Recommended structure:

```csharp
public sealed record GeometryDiagnostics(
    ImmutableArray<GeometryDiagnostic> Events,
    ImmutableArray<GeometryDiagnostic> Errors);

public sealed record GeometryDiagnostic(
    string Code,
    GeometryDiagnosticSeverity Severity,
    string Message,
    string? ElementId = null,
    int? SourceLine = null,
    int? SourcePointIndex = null,
    double? MeasuredValue = null,
    double? Tolerance = null);
```

Recommended code families:

- `GEOM_PARSE_*`
- `GEOM_NORMALIZE_*`
- `GEOM_TOPOLOGY_*`
- `GEOM_REFERENCE_*`
- `GEOM_MULTI_*`

Minimum required behavior:

- accepted imports can still carry `GEOM_NORMALIZE_*` events
- rejected imports must carry one or more stable error codes
- diagnostics must identify the element involved whenever possible
- diagnostics must include measured values for tolerance-driven failures

Planning implication:
- Plan `01-02` should define the codes first, then implement around them. Otherwise tests will couple to ad hoc message text.

## Regression Fixture Strategy

The planner should treat fixtures as deliverables in this phase, not cleanup work for later.

### Fixture Lane 1: Tiny Synthetic Acceptance Cases

Create hand-authored fixtures for:

- clean single-airfoil SELIG loop
- clean two-element section
- repeated trailing-edge endpoint
- consecutive duplicate point
- clockwise winding
- comments and blank lines in valid locations
- scaled physical chord input over normalized coordinates

Purpose:
- prove safe cleanup and metadata conventions

### Fixture Lane 2: Tiny Synthetic Rejection Cases

Create hand-authored fixtures for:

- self-intersection
- bow-tie loop
- open contour
- too few unique points
- unsupported format ordering
- overlapping elements
- gap below tolerance
- ambiguous combined-payload separator usage

Purpose:
- freeze the rejection boundary and diagnostic codes

### Fixture Lane 3: Real Single-Element Corpus

Curate a small but diverse UIUC subset:

- one symmetric airfoil
- one cambered airfoil
- one blunt trailing-edge airfoil
- one file with `#` comments
- one file whose first-line naming could trip older XFOIL-style logic

Purpose:
- prove the parser handles real-world file noise without relaxing the contract into guesswork

### Fixture Lane 4: Real Multi-Element Anchor

Use at least one authoritative multi-element geometry source from NASA TMR's CRM-HL 2D multielement verification case.

Purpose:
- freeze section-level chord convention, preserved element identity, and multi-body topology handling against a real benchmark geometry

### Golden Outputs

For accepted fixtures, store assertions for:

- accepted or rejected status
- element count
- element IDs and order
- reference chord and area
- leading-edge and trailing-edge feature points
- emitted normalization codes

For rejected fixtures, store assertions for:

- rejection code set
- offending element
- measured value and tolerance when applicable

Planning implication:
- Do not use only full coordinate snapshots as the golden artifact. Include semantic assertions so later refactors can be validated without brittle text diffs alone.

## Don't Hand-Roll

- Do not hand-roll polygon validity or self-intersection classification when `NetTopologySuite` already exposes `IsValidOp` and `ValidationError`.
- Do not hand-roll polygonization error reporting when `Polygonizer` already reports dangles, cut edges, and invalid ring lines.
- Do not hand-roll a clever raw-text multielement container format inside this phase. Use the typed request contract.
- Do not hand-roll hidden topology repair. Rejection is cheaper and safer than accepting a changed geometry with false confidence.

## Common Pitfalls

- Treating "SELIG import" as only text parsing and leaving canonical geometry semantics for later phases.
- Silently converting invalid input into something valid-looking.
- Deriving multi-element reference chord from the current extreme `x` span of the deflected outline.
- Losing element identity by sorting elements after import.
- Using blank lines as both harmless noise and structural delimiters.
- Collapsing a physically blunt trailing edge into a sharp one because the code only understands repeated endpoints.
- Treating reverse traversal as invalid input instead of normalizing it into the canonical frame.
- Failing to preserve enough feature metadata for later exact wall-distance or wake-anchor logic.

## Code Examples

Example acceptance flow:

```csharp
GeometryImportResult Import(GeometryImportRequest request)
{
    var parsed = _seligParser.Parse(request);
    var normalized = _normalizer.ApplySafeCleanup(parsed);
    var geometry = _builder.BuildCanonicalSection(normalized, request);
    var diagnostics = _validator.Validate(geometry, request);

    return diagnostics.Errors.Length > 0
        ? new GeometryImportResult(false, null, diagnostics)
        : new GeometryImportResult(true, geometry with { Diagnostics = diagnostics }, diagnostics);
}
```

Example of a useful rejection:

```text
Code: GEOM_MULTI_GAP_BELOW_TOLERANCE
Severity: Error
ElementId: flap
Message: Minimum gap to element 'main' is below coincidence tolerance.
MeasuredValue: 2.1e-6
Tolerance: 1.0e-5
```

## Planning Implications By Roadmap Plan

### Plan 01-01: Build SELIG Parsing, Normalization, And Canonical Geometry Models

The planner should include tasks for:

- request and result DTO design
- SELIG parser with comment/header handling
- explicit format detection and rejection rules
- canonical section and element model
- canonical frame derivation and optional frame hints
- preservation of raw provenance for diagnostics

Definition of done for the plan:

- single-element imports succeed on curated valid fixtures
- accepted imports expose canonical coordinates, feature points, and reference metadata
- parser behavior is deterministic for headers, comments, and duplicate TE endpoint cases

### Plan 01-02: Implement Multi-Body Topology Tagging And Geometry Validation Rules

The planner should include tasks for:

- per-element loop formation
- orientation normalization
- topology validation using `NetTopologySuite`
- overlap and containment checks across elements
- tolerance policy implementation
- machine-readable diagnostics schema and code list

Definition of done for the plan:

- invalid and unsafe cases reject with stable codes
- multi-element imports preserve IDs and order
- no silent topology-changing repair is present in the acceptance path

### Plan 01-03: Define Aerodynamic Reference Conventions And Geometry Regression Fixtures

The planner should include tasks for:

- `ReferenceGeometry` semantics and documentation
- single-element vs multi-element chord rules
- reference area = reference chord x unit span
- fixture manifest and golden assertion design
- authoritative corpus selection from UIUC and NASA TMR

Definition of done for the plan:

- reference conventions are explicit in code and docs
- later phases can consume reference chord and area without reinterpretation
- fixture suite covers both accepted normalization and rejected ambiguity cases

## Open Risks

- The exact algorithm for determining the canonical reference axis from arbitrary rotated or unusual shapes may still need caller hints in edge cases. The planner should decide whether that hint is in scope for Phase 1 or whether unsupported cases are rejected.
- Tolerance scaling is unresolved. A pure absolute tolerance will break across very small and very large physical chords; a pure relative tolerance can mis-handle nearly coincident points around the trailing edge. Plan `01-02` should explicitly decide mixed absolute/relative tolerances.
- If stakeholders expect raw concatenated text for multielement input, the typed-wrapper interpretation of "combined payload" will need explicit sign-off. It is still the safest recommendation.
- UIUC includes Lednicer and other non-standard variants elsewhere on the site. The project should decide whether Phase 1 rejects them outright or leaves a clean extension point for future support.
- No implementation code exists yet, so the planner should budget a small amount of time for domain-model refinement once the first tests are written.

## Sources

- UIUC Airfoil Coordinates Database: [https://m-selig.ae.illinois.edu/ads/coord_database.html](https://m-selig.ae.illinois.edu/ads/coord_database.html)
  - comment lines beginning with `#` may appear anywhere
  - standard-format archive is upper-surface TE -> LE -> lower-surface TE
  - first line contains airfoil name/description
- XFOIL documentation: [https://web.mit.edu/drela/Public/web/xfoil/xfoil_doc.txt](https://web.mit.edu/drela/Public/web/xfoil/xfoil_doc.txt)
  - normalized airfoil convention is LE at `(0,0)` and TE at `(1,0)`
  - traversal may be clockwise or counterclockwise around the leading edge
- NASA TMR 2D Multielement Verification Intro: [https://tmbwg.github.io/turbmodels/multielementverif.html](https://tmbwg.github.io/turbmodels/multielementverif.html)
  - multielement verification case uses Reynolds number based on stowed airfoil chord length
- NASA TMR 2D Multielement Geometry and Grids: [https://tmbwg.github.io/turbmodels/multielementverif_grids.html](https://tmbwg.github.io/turbmodels/multielementverif_grids.html)
  - geometry units are meters
  - local chord with slat and flap stowed is 1 meter
  - two unstructured grid families are available and differ in TE and wake clustering
- NASA TMR Spalart-Allmaras notes: [https://tmbwg.github.io/turbmodels/spalart.html](https://tmbwg.github.io/turbmodels/spalart.html)
  - minimum distance must be actual distance to nearest wall, including sharp convex trailing-edge corners
- NetTopologySuite `IsValidOp`: [https://nettopologysuite.github.io/NetTopologySuite/api/NetTopologySuite.Operation.Valid.IsValidOp.html](https://nettopologysuite.github.io/NetTopologySuite/api/NetTopologySuite.Operation.Valid.IsValidOp.html)
  - exposes validity checks and `ValidationError`
- NetTopologySuite `Polygonizer`: [https://nettopologysuite.github.io/NetTopologySuite/api/NetTopologySuite.Operation.Polygonize.Polygonizer.html](https://nettopologysuite.github.io/NetTopologySuite/api/NetTopologySuite.Operation.Polygonize.Polygonizer.html)
  - exposes dangles, cut edges, and invalid ring lines for linework diagnostics
- NetTopologySuite `GeometryFixer`: [https://nettopologysuite.github.io/NetTopologySuite/api/NetTopologySuite.Geometries.Utilities.GeometryFixer.html](https://nettopologysuite.github.io/NetTopologySuite/api/NetTopologySuite.Geometries.Utilities.GeometryFixer.html)
  - processes even valid inputs and may alter them, so it should not be a silent import cleanup step
- Project context:
  - `D:/Agents/CustomFoilSolver/.planning/phases/01-geometry-foundations/01-CONTEXT.md`
  - `D:/Agents/CustomFoilSolver/.planning/REQUIREMENTS.md`
  - `D:/Agents/CustomFoilSolver/.planning/STATE.md`
  - `D:/Agents/CustomFoilSolver/.planning/ROADMAP.md`
  - `D:/Agents/CustomFoilSolver/.planning/research/SUMMARY.md`
  - `D:/Agents/CustomFoilSolver/.planning/research/STACK.md`
  - `D:/Agents/CustomFoilSolver/.planning/research/ARCHITECTURE.md`
  - `D:/Agents/CustomFoilSolver/.planning/research/PITFALLS.md`

---
*Research completed for Phase 1 on 2026-03-10*
