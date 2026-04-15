using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Cartesian;

internal enum CartesianBodyCellRelation
{
    Outside,
    Crossing,
    Inside,
}

internal sealed class CartesianBodyClassifier
{
    private const double CoordinateTolerance = 1.0e-9;

    private readonly BodyLoop[] loops;
    private readonly SurfaceSegment[] segments;

    private CartesianBodyClassifier(BodyLoop[] loops, SurfaceSegment[] segments)
    {
        this.loops = loops;
        this.segments = segments;
    }

    public static CartesianBodyClassifier Create(SectionSurfaceDiscretization surfaces)
    {
        ArgumentNullException.ThrowIfNull(surfaces);

        var loops = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .Select(chain => new BodyLoop(
                chain.BodyId,
                chain.Loop.ToArray()))
            .ToArray();
        var segments = loops
            .SelectMany(loop => EnumerateSegments(loop.Points))
            .ToArray();

        return new CartesianBodyClassifier(loops, segments);
    }

    public CartesianBodyCellRelation ClassifyCell(
        double minX,
        double maxX,
        double minY,
        double maxY)
    {
        if (ComputeCrossingLength(minX, maxX, minY, maxY) > CoordinateTolerance)
        {
            return CartesianBodyCellRelation.Crossing;
        }

        if (MeasureMinimumDistanceToSurface(minX, maxX, minY, maxY) <= CoordinateTolerance)
        {
            return CartesianBodyCellRelation.Crossing;
        }

        var corners = new[]
        {
            (X: minX, Y: minY),
            (X: maxX, Y: minY),
            (X: maxX, Y: maxY),
            (X: minX, Y: maxY),
        };

        foreach (var loop in loops)
        {
            var insideCornerCount = 0;
            foreach (var corner in corners)
            {
                if (IsPointInsideLoop(corner.X, corner.Y, loop.Points))
                {
                    insideCornerCount++;
                }
            }

            if (insideCornerCount == corners.Length)
            {
                return CartesianBodyCellRelation.Inside;
            }

            if (insideCornerCount > 0)
            {
                return CartesianBodyCellRelation.Crossing;
            }
        }

        var centerX = 0.5 * (minX + maxX);
        var centerY = 0.5 * (minY + maxY);
        return IsPointInsideAnyBody(centerX, centerY)
            ? CartesianBodyCellRelation.Inside
            : CartesianBodyCellRelation.Outside;
    }

    public double MeasureMinimumDistanceToSurface(
        double minX,
        double maxX,
        double minY,
        double maxY)
    {
        var minimumDistance = double.PositiveInfinity;
        foreach (var segment in segments)
        {
            minimumDistance = Math.Min(
                minimumDistance,
                DistanceSegmentToRectangle(
                    segment.StartX,
                    segment.StartY,
                    segment.EndX,
                    segment.EndY,
                    minX,
                    maxX,
                    minY,
                    maxY));
        }

        return minimumDistance;
    }

    public double ComputeCrossingLength(
        double minX,
        double maxX,
        double minY,
        double maxY)
    {
        var totalLength = 0.0;
        foreach (var segment in segments)
        {
            totalLength += ClipSegmentLengthToRectangle(
                segment.StartX,
                segment.StartY,
                segment.EndX,
                segment.EndY,
                minX,
                maxX,
                minY,
                maxY);
        }

        return totalLength;
    }

    public bool IsPointInsideAnyBody(double x, double y)
    {
        foreach (var loop in loops)
        {
            if (IsPointInsideLoop(x, y, loop.Points))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<SurfaceSegment> EnumerateSegments(IReadOnlyList<SectionPoint> loop)
    {
        if (loop.Count < 2)
        {
            yield break;
        }

        for (var index = 0; index < loop.Count; index++)
        {
            var start = loop[index];
            var end = loop[(index + 1) % loop.Count];
            if (Distance(start.X, start.Y, end.X, end.Y) <= CoordinateTolerance)
            {
                continue;
            }

            yield return new SurfaceSegment(start.X, start.Y, end.X, end.Y);
        }
    }

    private static bool IsPointInsideLoop(double x, double y, IReadOnlyList<SectionPoint> loop)
    {
        var inside = false;
        for (var i = 0; i < loop.Count; i++)
        {
            var start = loop[i];
            var end = loop[(i + 1) % loop.Count];
            if (DistancePointToSegment(x, y, start.X, start.Y, end.X, end.Y) <= CoordinateTolerance)
            {
                return true;
            }

            var denominator = end.Y - start.Y;
            if (Math.Abs(denominator) <= CoordinateTolerance)
            {
                continue;
            }

            var intersects = ((start.Y > y) != (end.Y > y))
                && (x < (((end.X - start.X) * (y - start.Y)) / denominator) + start.X);
            if (intersects)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static double DistanceSegmentToRectangle(
        double startX,
        double startY,
        double endX,
        double endY,
        double minX,
        double maxX,
        double minY,
        double maxY)
    {
        if (ClipSegmentLengthToRectangle(startX, startY, endX, endY, minX, maxX, minY, maxY) > CoordinateTolerance)
        {
            return 0.0;
        }

        var minimumDistance = Math.Min(
            DistancePointToRectangle(startX, startY, minX, maxX, minY, maxY),
            DistancePointToRectangle(endX, endY, minX, maxX, minY, maxY));
        minimumDistance = Math.Min(minimumDistance, DistancePointToSegment(minX, minY, startX, startY, endX, endY));
        minimumDistance = Math.Min(minimumDistance, DistancePointToSegment(maxX, minY, startX, startY, endX, endY));
        minimumDistance = Math.Min(minimumDistance, DistancePointToSegment(maxX, maxY, startX, startY, endX, endY));
        minimumDistance = Math.Min(minimumDistance, DistancePointToSegment(minX, maxY, startX, startY, endX, endY));
        return minimumDistance;
    }

    private static double DistancePointToRectangle(
        double x,
        double y,
        double minX,
        double maxX,
        double minY,
        double maxY)
    {
        var dx = x < minX
            ? minX - x
            : x > maxX
                ? x - maxX
                : 0.0;
        var dy = y < minY
            ? minY - y
            : y > maxY
                ? y - maxY
                : 0.0;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    private static double DistancePointToSegment(
        double x,
        double y,
        double startX,
        double startY,
        double endX,
        double endY)
    {
        var dx = endX - startX;
        var dy = endY - startY;
        var segmentLengthSquared = (dx * dx) + (dy * dy);
        if (segmentLengthSquared <= CoordinateTolerance * CoordinateTolerance)
        {
            return Distance(x, y, startX, startY);
        }

        var projection = (((x - startX) * dx) + ((y - startY) * dy)) / segmentLengthSquared;
        projection = Math.Clamp(projection, 0.0, 1.0);
        var projectedX = startX + (projection * dx);
        var projectedY = startY + (projection * dy);
        return Distance(x, y, projectedX, projectedY);
    }

    private static double ClipSegmentLengthToRectangle(
        double startX,
        double startY,
        double endX,
        double endY,
        double minX,
        double maxX,
        double minY,
        double maxY)
    {
        var dx = endX - startX;
        var dy = endY - startY;
        var t0 = 0.0;
        var t1 = 1.0;

        if (!ClipTest(-dx, startX - minX, ref t0, ref t1)
            || !ClipTest(dx, maxX - startX, ref t0, ref t1)
            || !ClipTest(-dy, startY - minY, ref t0, ref t1)
            || !ClipTest(dy, maxY - startY, ref t0, ref t1)
            || t1 <= t0 + CoordinateTolerance)
        {
            return 0.0;
        }

        var clippedDx = dx * (t1 - t0);
        var clippedDy = dy * (t1 - t0);
        return Math.Sqrt((clippedDx * clippedDx) + (clippedDy * clippedDy));
    }

    private static bool ClipTest(double p, double q, ref double t0, ref double t1)
    {
        if (Math.Abs(p) <= CoordinateTolerance)
        {
            return q >= 0.0;
        }

        var ratio = q / p;
        if (p < 0.0)
        {
            if (ratio > t1)
            {
                return false;
            }

            if (ratio > t0)
            {
                t0 = ratio;
            }
        }
        else
        {
            if (ratio < t0)
            {
                return false;
            }

            if (ratio < t1)
            {
                t1 = ratio;
            }
        }

        return true;
    }

    private static double Distance(double x0, double y0, double x1, double y1)
    {
        var dx = x0 - x1;
        var dy = y0 - y1;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    private sealed record BodyLoop(string BodyId, IReadOnlyList<SectionPoint> Points);

    private sealed record SurfaceSegment(
        double StartX,
        double StartY,
        double EndX,
        double EndY);
}
