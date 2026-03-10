using CustomFoilSolver.Geometry.Diagnostics;

namespace CustomFoilSolver.Geometry.Validation;

public sealed record GeometryValidationOptions
{
    public static GeometryValidationOptions Default { get; } = new(
        absoluteToleranceFloor: 1.0e-6,
        relativeToleranceScale: 1.0e-5,
        gapAmbiguityScale: 1.0e-4);

    public GeometryValidationOptions(
        double absoluteToleranceFloor,
        double relativeToleranceScale,
        double gapAmbiguityScale,
        string gapAmbiguityDiagnosticCode = GeometryDiagnosticCodes.MultiGapBelowTolerance)
    {
        AbsoluteToleranceFloor = absoluteToleranceFloor > 0.0
            ? absoluteToleranceFloor
            : throw new ArgumentOutOfRangeException(nameof(absoluteToleranceFloor), "Absolute tolerance floor must be positive.");

        RelativeToleranceScale = relativeToleranceScale > 0.0
            ? relativeToleranceScale
            : throw new ArgumentOutOfRangeException(nameof(relativeToleranceScale), "Relative tolerance scale must be positive.");

        GapAmbiguityScale = gapAmbiguityScale > 0.0
            ? gapAmbiguityScale
            : throw new ArgumentOutOfRangeException(nameof(gapAmbiguityScale), "Gap ambiguity scale must be positive.");

        GapAmbiguityDiagnosticCode = string.IsNullOrWhiteSpace(gapAmbiguityDiagnosticCode)
            ? throw new ArgumentException("Gap ambiguity diagnostic code is required.", nameof(gapAmbiguityDiagnosticCode))
            : gapAmbiguityDiagnosticCode;
    }

    public double AbsoluteToleranceFloor { get; }

    public double RelativeToleranceScale { get; }

    public double GapAmbiguityScale { get; }

    public string GapAmbiguityDiagnosticCode { get; }

    public double GetDuplicatePointTolerance(double referenceChord)
    {
        return GetMixedTolerance(referenceChord, RelativeToleranceScale);
    }

    public double GetGapAmbiguityTolerance(double referenceChord)
    {
        return GetMixedTolerance(referenceChord, GapAmbiguityScale);
    }

    private double GetMixedTolerance(double referenceChord, double scale)
    {
        if (referenceChord <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(referenceChord), "Reference chord must be positive.");
        }

        return Math.Max(AbsoluteToleranceFloor, referenceChord * scale);
    }
}
