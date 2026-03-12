using CustomFoilSolver.Contracts;
using CustomFoilSolver.Numerics.Results;

namespace CustomFoilSolver.Polar;

public sealed class PolarAssembler
{
    public PolarSweepDerivedPolar Build(IReadOnlyList<PolarSweepPointResult> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        var anchors = points
            .Where(point => point.Converged && point.Outputs is not null)
            .GroupBy(point => point.Point.AngleOfAttackDegrees)
            .Select(group => group.First())
            .OrderBy(point => point.Point.AngleOfAttackDegrees)
            .Select(point => new PolarAnchor(point.Point.AngleOfAttackDegrees, point.Outputs!))
            .ToArray();

        var referenceArea = anchors.FirstOrDefault()?.Outputs.ReferenceArea;
        var polarPoints = new PolarSweepPolarPoint[points.Count];
        for (var index = 0; index < points.Count; index++)
        {
            polarPoints[index] = CreatePolarPoint(points[index], anchors, referenceArea);
        }

        return new PolarSweepDerivedPolar(polarPoints);
    }

    private static PolarSweepPolarPoint CreatePolarPoint(
        PolarSweepPointResult point,
        IReadOnlyList<PolarAnchor> anchors,
        double? referenceArea)
    {
        if (point.Converged && point.Outputs is not null)
        {
            return new PolarSweepPolarPoint(
                point.Point,
                PolarSweepPolarPointSourceKind.Converged,
                point.Outputs.Lift,
                point.Outputs.Drag,
                point.Outputs.Cx,
                point.Outputs.Cy,
                point.Outputs.ReferenceArea);
        }

        if (referenceArea is not null
            && TryInterpolate(anchors, point.Point.AngleOfAttackDegrees, anchor => anchor.Outputs.Lift, out var lift)
            && TryInterpolate(anchors, point.Point.AngleOfAttackDegrees, anchor => anchor.Outputs.Drag, out var drag)
            && TryInterpolate(anchors, point.Point.AngleOfAttackDegrees, anchor => anchor.Outputs.Cx, out var cx)
            && TryInterpolate(anchors, point.Point.AngleOfAttackDegrees, anchor => anchor.Outputs.Cy, out var cy))
        {
            return new PolarSweepPolarPoint(
                point.Point,
                PolarSweepPolarPointSourceKind.Interpolated,
                lift,
                drag,
                cx,
                cy,
                referenceArea);
        }

        return new PolarSweepPolarPoint(
            point.Point,
            PolarSweepPolarPointSourceKind.Unavailable,
            Lift: null,
            Drag: null,
            Cx: null,
            Cy: null,
            ReferenceArea: null);
    }

    private static bool TryInterpolate(
        IReadOnlyList<PolarAnchor> anchors,
        double angleOfAttackDegrees,
        Func<PolarAnchor, double> selector,
        out double value)
    {
        if (anchors.Count < 2)
        {
            value = default;
            return false;
        }

        if (angleOfAttackDegrees < anchors[0].AngleOfAttackDegrees
            || angleOfAttackDegrees > anchors[^1].AngleOfAttackDegrees)
        {
            value = default;
            return false;
        }

        foreach (var anchor in anchors)
        {
            if (anchor.AngleOfAttackDegrees == angleOfAttackDegrees)
            {
                value = selector(anchor);
                return true;
            }
        }

        if (anchors.Count == 2)
        {
            var first = anchors[0];
            var second = anchors[1];
            var blend = (angleOfAttackDegrees - first.AngleOfAttackDegrees)
                / (second.AngleOfAttackDegrees - first.AngleOfAttackDegrees);
            value = selector(first) + (blend * (selector(second) - selector(first)));
            return true;
        }

        var spline = new ShapePreservingSpline(
            anchors.Select(anchor => anchor.AngleOfAttackDegrees).ToArray(),
            anchors.Select(selector).ToArray());
        return spline.TryInterpolate(angleOfAttackDegrees, out value);
    }

    private sealed record PolarAnchor(
        double AngleOfAttackDegrees,
        SingleRunResult Outputs);
}
