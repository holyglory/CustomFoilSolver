# Geometry Import Conventions

Accepted `SectionGeometry` instances are already in the canonical section frame used by later phases:

- Leading edge at `X=0`
- Chord aligned with `+X`
- Upper surface positive `Y`
- Freestream coefficients interpreted on the positive-`X` canonical axis

Reference metadata is part of the accepted geometry contract and is the source of truth for downstream normalization:

- `ReferenceChord` always comes from the caller's explicit physical request chord
- `ReferenceArea` is always `ReferenceChord x UnitSpan`
- `UnitSpan` is fixed at `1.0` for 2D section imports
- Single-element imports use the canonical axis to normalize the section frame while preserving the explicit requested chord magnitude
- Multi-element imports use one section-level translation and one uniform scale across every declared element
- Multi-element canonical coordinates preserve local body chord, gap, and offset relationships in physical space instead of stretching each element independently
- `ReferenceMetadata.ReferenceChord` remains the caller-supplied section convention; downstream code must not infer a new reference chord from any one local element span

Downstream meshing and coefficient code should consume `SectionGeometry.ReferenceMetadata` directly instead of re-deriving chord, area, or axis conventions from coordinates.
