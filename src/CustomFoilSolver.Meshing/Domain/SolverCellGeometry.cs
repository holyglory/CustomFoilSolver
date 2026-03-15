namespace CustomFoilSolver.Meshing.Domain;

public static class SolverCellGeometry
{
    private const double Tolerance = 1.0e-12;

    public static IReadOnlyList<SolverPoint> BuildOrderedPolygon(
        SolverCell cell,
        IReadOnlyDictionary<int, SolverFace> facesById)
    {
        ArgumentNullException.ThrowIfNull(cell);
        ArgumentNullException.ThrowIfNull(facesById);

        var faces = cell.FaceIds
            .Select(faceId => facesById[faceId])
            .ToArray();
        if (faces.Length < 3)
        {
            throw new ArgumentException("A solver cell must have at least three faces.", nameof(cell));
        }

        var polygon = new SolverPoint[faces.Length];
        for (var index = 0; index < faces.Length; index++)
        {
            var previousFace = faces[(index + faces.Length - 1) % faces.Length];
            var currentFace = faces[index];
            if (!TryResolveSharedPoint(previousFace, currentFace, out var sharedPoint))
            {
                return BuildFallbackPolygon(faces);
            }

            polygon[index] = sharedPoint;
        }

        if (polygon.Distinct().Count() != polygon.Length)
        {
            return BuildFallbackPolygon(faces);
        }

        return polygon;
    }

    public static double ComputeSignedArea(IReadOnlyList<SolverPoint> polygon)
    {
        ArgumentNullException.ThrowIfNull(polygon);

        var area = 0.0;
        for (var index = 0; index < polygon.Count; index++)
        {
            var next = polygon[(index + 1) % polygon.Count];
            area += (polygon[index].X * next.Y) - (next.X * polygon[index].Y);
        }

        return 0.5 * area;
    }

    public static SolverPoint ComputeCentroid(IReadOnlyList<SolverPoint> polygon)
    {
        ArgumentNullException.ThrowIfNull(polygon);

        var signedArea = ComputeSignedArea(polygon);
        if (Math.Abs(signedArea) <= Tolerance)
        {
            return new SolverPoint(
                polygon.Average(point => point.X),
                polygon.Average(point => point.Y));
        }

        var centroidX = 0.0;
        var centroidY = 0.0;
        for (var index = 0; index < polygon.Count; index++)
        {
            var current = polygon[index];
            var next = polygon[(index + 1) % polygon.Count];
            var cross = (current.X * next.Y) - (next.X * current.Y);
            centroidX += (current.X + next.X) * cross;
            centroidY += (current.Y + next.Y) * cross;
        }

        var factor = 1.0 / (6.0 * signedArea);
        return new SolverPoint(centroidX * factor, centroidY * factor);
    }

    public static double MeasureMinimumCornerAngleDegrees(IReadOnlyList<SolverPoint> polygon)
    {
        ArgumentNullException.ThrowIfNull(polygon);

        return polygon
            .Select((point, index) => MeasureInteriorAngleDegrees(
                polygon[(index + polygon.Count - 1) % polygon.Count],
                point,
                polygon[(index + 1) % polygon.Count]))
            .Min();
    }

    public static double ComputeAspectRatio(IReadOnlyList<SolverPoint> polygon)
    {
        ArgumentNullException.ThrowIfNull(polygon);

        var minX = polygon.Min(point => point.X);
        var maxX = polygon.Max(point => point.X);
        var minY = polygon.Min(point => point.Y);
        var maxY = polygon.Max(point => point.Y);
        var width = Math.Max(maxX - minX, Tolerance);
        var height = Math.Max(maxY - minY, Tolerance);
        return Math.Max(width, height) / Math.Min(width, height);
    }

    private static IReadOnlyList<SolverPoint> BuildFallbackPolygon(IReadOnlyList<SolverFace> faces)
    {
        var points = faces
            .SelectMany(face => new[] { face.Start, face.End })
            .Distinct()
            .ToArray();
        var centroid = new SolverPoint(
            points.Average(point => point.X),
            points.Average(point => point.Y));

        return points
            .OrderBy(point => Math.Atan2(point.Y - centroid.Y, point.X - centroid.X))
            .ToArray();
    }

    private static bool TryResolveSharedPoint(SolverFace left, SolverFace right, out SolverPoint sharedPoint)
    {
        if (PointsEqual(left.Start, right.Start) || PointsEqual(left.Start, right.End))
        {
            sharedPoint = left.Start;
            return true;
        }

        if (PointsEqual(left.End, right.Start) || PointsEqual(left.End, right.End))
        {
            sharedPoint = left.End;
            return true;
        }

        sharedPoint = default;
        return false;
    }

    private static bool PointsEqual(SolverPoint left, SolverPoint right)
    {
        return Math.Abs(left.X - right.X) <= Tolerance
            && Math.Abs(left.Y - right.Y) <= Tolerance;
    }

    private static double MeasureInteriorAngleDegrees(SolverPoint previous, SolverPoint current, SolverPoint next)
    {
        var leftX = previous.X - current.X;
        var leftY = previous.Y - current.Y;
        var rightX = next.X - current.X;
        var rightY = next.Y - current.Y;
        var denominator = Math.Max(Tolerance, Magnitude(leftX, leftY) * Magnitude(rightX, rightY));
        var cosine = Math.Clamp(((leftX * rightX) + (leftY * rightY)) / denominator, -1.0, 1.0);
        return Math.Acos(cosine) * (180.0 / Math.PI);
    }

    private static double Magnitude(double x, double y)
    {
        return Math.Sqrt((x * x) + (y * y));
    }
}
