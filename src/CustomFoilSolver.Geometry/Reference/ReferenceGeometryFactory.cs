using CustomFoilSolver.Geometry.Sections;

namespace CustomFoilSolver.Geometry.Reference;

public sealed class ReferenceGeometryFactory
{
    public const double UnitSpan = 1.0;
    public const string CanonicalAxisConvention = "CanonicalFreestreamPositiveX";
    public const string AreaConvention = "ReferenceChordTimesUnitSpan";
    public const string SingleElementChordSource = "ExplicitPhysicalChord";
    public const string MultiElementChordSource = "ExplicitSectionReferenceChord";

    public GeometryReferenceMetadata Build(double physicalReferenceChord, IReadOnlyList<SectionElement> elements)
    {
        if (physicalReferenceChord <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(physicalReferenceChord), "Physical reference chord must be positive.");
        }

        if (elements is not { Count: > 0 })
        {
            throw new ArgumentException("At least one section element is required.", nameof(elements));
        }

        var chordSource = elements.Count == 1
            ? SingleElementChordSource
            : MultiElementChordSource;

        return new GeometryReferenceMetadata(
            physicalReferenceChord,
            physicalReferenceChord * UnitSpan,
            UnitSpan,
            chordSource,
            AreaConvention,
            CanonicalAxisConvention);
    }
}
