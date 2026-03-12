using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Numerics.Results;

namespace CustomFoilSolver.Contracts;

public sealed record PolarSweepPointReference(
    int PointIndex,
    int PointCount,
    double AngleOfAttackDegrees)
{
    public int PointIndex { get; } = PointIndex >= 0
        ? PointIndex
        : throw new ArgumentOutOfRangeException(nameof(PointIndex), "Point index must be zero or greater.");

    public int PointCount { get; } = PointCount > 0
        ? PointCount
        : throw new ArgumentOutOfRangeException(nameof(PointCount), "Point count must be positive.");

    public double AngleOfAttackDegrees { get; } = double.IsFinite(AngleOfAttackDegrees)
        ? AngleOfAttackDegrees
        : throw new ArgumentOutOfRangeException(nameof(AngleOfAttackDegrees), "Angle of attack must be finite.");
}

public sealed record PolarSweepPointResult(
    PolarSweepPointReference Point,
    SingleRunResult Outputs,
    IReadOnlyList<CaseValidationDiagnostic> Warnings,
    SingleRunOutcome? AdvancedDetail)
{
    public PolarSweepPointReference Point { get; } = Point ?? throw new ArgumentNullException(nameof(Point));

    public SingleRunResult Outputs { get; } = Outputs ?? throw new ArgumentNullException(nameof(Outputs));

    public IReadOnlyList<CaseValidationDiagnostic> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));

    public SingleRunOutcome? AdvancedDetail { get; } = AdvancedDetail;
}

public abstract record PolarSweepRunResult
{
    public sealed record Completed(IReadOnlyList<PolarSweepPointResult> Points) : PolarSweepRunResult
    {
        public IReadOnlyList<PolarSweepPointResult> Points { get; } = Points is { Count: > 0 }
            ? Points
            : throw new ArgumentException("Completed sweep results must contain at least one point.", nameof(Points));
    }

    public sealed record Aborted(
        PolarSweepPointReference? FailedPoint,
        SingleCaseSolveResult Failure) : PolarSweepRunResult
    {
        public PolarSweepPointReference? FailedPoint { get; } = FailedPoint;

        public SingleCaseSolveResult Failure { get; } = Failure ?? throw new ArgumentNullException(nameof(Failure));
    }
}
