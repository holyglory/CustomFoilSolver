using System.Globalization;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Refinement;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.BodyFitted;

internal sealed class BodyFittedOGridMesher
{
    private const double CoordinateTolerance = 1.0e-9;

    public SolverMesh Generate(
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizing,
        WakeStripPlan wakePlan,
        MeshRecipeMetadata recipe,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(surfaces);
        ArgumentNullException.ThrowIfNull(sizing);
        ArgumentNullException.ThrowIfNull(wakePlan);
        ArgumentNullException.ThrowIfNull(recipe);

        if (surfaces.Chains.Count != 1)
        {
            throw new InvalidOperationException("The current body-fitted mesher supports single-element sections only.");
        }

        var chain = surfaces.Chains[0];
        var wake = wakePlan.Strips.Single(strip => string.Equals(strip.BodyId, chain.BodyId, StringComparison.Ordinal));
        var surfacePointCount = ResolveSurfacePointCount(chain, sizing);
        var surfaceCurve = RedistributeSurfaceCurve(chain, sizing, surfacePointCount);
        var ringDistances = BuildRingDistances(sizing);

        var curves = new List<LayerCurve>(ringDistances.Count + 1)
        {
            BuildLayerCurve(surfaceCurve, chain, wake, 0.0, sizing.Farfield.Radius),
        };

        foreach (var distance in ringDistances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            curves.Add(BuildLayerCurve(surfaceCurve, chain, wake, distance, sizing.Farfield.Radius));
        }

        return BuildMesh(chain, curves, sizing.WallTransition.LayerCount, recipe);
    }

    private static int ResolveSurfacePointCount(SectionSurfaceChain chain, MeshSizingField sizing)
    {
        var target = Math.Max(chain.Loop.Count, sizing.TargetSurfacePointsPerBody);
        return Math.Clamp(target, 48, 720);
    }

    private static IReadOnlyList<SolverPoint> RedistributeSurfaceCurve(
        SectionSurfaceChain chain,
        MeshSizingField sizing,
        int targetPointCount)
    {
        var points = chain.Loop.ToArray();
        var segments = chain.Segments.ToArray();
        var cumulativeWeighted = new double[segments.Length + 1];
        for (var index = 0; index < segments.Length; index++)
        {
            cumulativeWeighted[index + 1] = cumulativeWeighted[index] + (segments[index].Length * ResolveSegmentWeight(segments[index], sizing));
        }

        var totalWeightedLength = cumulativeWeighted[^1];
        var redistributed = new SolverPoint[targetPointCount];
        for (var sampleIndex = 0; sampleIndex < targetPointCount; sampleIndex++)
        {
            var interpolationFactor = targetPointCount == 1 ? 0.0 : sampleIndex / (double)(targetPointCount - 1);
            var targetLength = totalWeightedLength * interpolationFactor;
            var segmentIndex = FindWeightedSegmentIndex(cumulativeWeighted, targetLength);
            var segmentStart = points[segmentIndex];
            var segmentEnd = points[Math.Min(segmentIndex + 1, points.Length - 1)];
            var localWeightedLength = cumulativeWeighted[segmentIndex + 1] - cumulativeWeighted[segmentIndex];
            var localInterpolation = localWeightedLength <= CoordinateTolerance
                ? 0.0
                : (targetLength - cumulativeWeighted[segmentIndex]) / localWeightedLength;
            redistributed[sampleIndex] = new SolverPoint(
                Lerp(segmentStart.X, segmentEnd.X, localInterpolation),
                Lerp(segmentStart.Y, segmentEnd.Y, localInterpolation));
        }

        redistributed[0] = new SolverPoint(points[0].X, points[0].Y);
        redistributed[^1] = new SolverPoint(points[^1].X, points[^1].Y);
        return redistributed;
    }

    private static double ResolveSegmentWeight(SectionSurfaceSegment segment, MeshSizingField sizing)
    {
        if (segment.StartRole == SectionSurfaceTraversalRole.LeadingEdge || segment.EndRole == SectionSurfaceTraversalRole.LeadingEdge)
        {
            return Math.Max(1.0, sizing.Surface.SurfaceCellSize / sizing.Surface.LeadingEdgeCellSize);
        }

        if (segment.StartRole is SectionSurfaceTraversalRole.TrailingEdgeUpper or SectionSurfaceTraversalRole.TrailingEdgeLower
            || segment.EndRole is SectionSurfaceTraversalRole.TrailingEdgeUpper or SectionSurfaceTraversalRole.TrailingEdgeLower)
        {
            return Math.Max(1.0, sizing.Surface.SurfaceCellSize / sizing.Surface.TrailingEdgeCellSize);
        }

        return 1.0;
    }

    private static int FindWeightedSegmentIndex(IReadOnlyList<double> cumulativeWeighted, double targetLength)
    {
        for (var index = 0; index < cumulativeWeighted.Count - 1; index++)
        {
            if (targetLength <= cumulativeWeighted[index + 1] + CoordinateTolerance)
            {
                return index;
            }
        }

        return cumulativeWeighted.Count - 2;
    }

    private static IReadOnlyList<double> BuildRingDistances(MeshSizingField sizing)
    {
        var distances = new List<double>(sizing.WallTransition.LayerCount + 48);
        var cumulative = 0.0;
        var step = sizing.WallSpacing.FirstLayerHeight;
        for (var layerIndex = 0; layerIndex < sizing.WallTransition.LayerCount; layerIndex++)
        {
            cumulative += step;
            distances.Add(cumulative);
            step *= sizing.WallTransition.GrowthFactor;
        }

        var outerCellSize = Math.Max(
            sizing.WallTransition.TransitionCellSize,
            Math.Max(sizing.BaseCellSize * 1.15, sizing.Surface.SurfaceCellSize * 1.6));
        while (cumulative + outerCellSize < sizing.Farfield.Radius)
        {
            cumulative += outerCellSize;
            distances.Add(cumulative);
            outerCellSize = Math.Min(
                outerCellSize * 1.18,
                Math.Max(sizing.BaseCellSize * 8.0, sizing.Wake.StreamwiseCellSize * 3.0));
        }

        if (distances.Count == 0 || Math.Abs(distances[^1] - sizing.Farfield.Radius) > CoordinateTolerance)
        {
            distances.Add(sizing.Farfield.Radius);
        }

        return distances;
    }

    private static LayerCurve BuildLayerCurve(
        IReadOnlyList<SolverPoint> surfaceCurve,
        SectionSurfaceChain chain,
        WakeStripRule wake,
        double offsetDistance,
        double farfieldRadius)
    {
        var normals = BuildCurveNormals(surfaceCurve, chain);
        var offsetCurve = new SolverPoint[surfaceCurve.Count];
        for (var index = 0; index < surfaceCurve.Count; index++)
        {
            offsetCurve[index] = new SolverPoint(
                surfaceCurve[index].X + (normals[index].X * offsetDistance),
                surfaceCurve[index].Y + (normals[index].Y * offsetDistance));
        }

        SmoothOpenCurve(offsetCurve, Math.Clamp(offsetDistance / Math.Max(farfieldRadius, CoordinateTolerance), 0.0, 1.0));
        var wakeExtension = ComputeWakeExtension(offsetDistance, wake, farfieldRadius);
        return new LayerCurve(
            offsetCurve,
            new SolverPoint(offsetCurve[0].X + wakeExtension, offsetCurve[0].Y),
            new SolverPoint(offsetCurve[^1].X + wakeExtension, offsetCurve[^1].Y),
            offsetDistance);
    }

    private static SolverPoint[] BuildCurveNormals(
        IReadOnlyList<SolverPoint> curve,
        SectionSurfaceChain chain)
    {
        var closedLoop = chain.Loop.Select(point => new SolverPoint(point.X, point.Y)).ToArray();
        var orientation = Math.Sign(ComputeSignedArea(closedLoop));
        var normals = new SolverPoint[curve.Count];
        for (var index = 0; index < curve.Count; index++)
        {
            var previous = curve[Math.Max(index - 1, 0)];
            var next = curve[Math.Min(index + 1, curve.Count - 1)];
            var tangentX = next.X - previous.X;
            var tangentY = next.Y - previous.Y;
            var magnitude = Math.Sqrt((tangentX * tangentX) + (tangentY * tangentY));
            if (magnitude <= CoordinateTolerance)
            {
                normals[index] = new SolverPoint(0.0, 0.0);
                continue;
            }

            var outwardX = orientation >= 0.0 ? tangentY / magnitude : -tangentY / magnitude;
            var outwardY = orientation >= 0.0 ? -tangentX / magnitude : tangentX / magnitude;
            normals[index] = new SolverPoint(outwardX, outwardY);
        }

        return normals;
    }

    private static void SmoothOpenCurve(IList<SolverPoint> curve, double normalizedDistance)
    {
        if (curve.Count < 3)
        {
            return;
        }

        var iterations = normalizedDistance < 0.30 ? 1 : 2;
        var relaxation = 0.06 + (normalizedDistance * 0.08);
        for (var iteration = 0; iteration < iterations; iteration++)
        {
            var snapshot = curve.ToArray();
            for (var index = 1; index < curve.Count - 1; index++)
            {
                var previous = snapshot[index - 1];
                var current = snapshot[index];
                var next = snapshot[index + 1];
                curve[index] = new SolverPoint(
                    current.X + ((((previous.X + next.X) * 0.5) - current.X) * relaxation),
                    current.Y + ((((previous.Y + next.Y) * 0.5) - current.Y) * relaxation));
            }
        }
    }

    private static double ComputeWakeExtension(double offsetDistance, WakeStripRule wake, double farfieldRadius)
    {
        var normalizedDistance = Math.Clamp(offsetDistance / Math.Max(farfieldRadius, CoordinateTolerance), 0.0, 1.0);
        return Math.Max(
            wake.StreamwiseCellSize,
            wake.Length * (0.08 + (0.92 * Math.Pow(normalizedDistance, 1.15))));
    }

    private static SolverMesh BuildMesh(
        SectionSurfaceChain chain,
        IReadOnlyList<LayerCurve> curves,
        int boundaryLayerStripCount,
        MeshRecipeMetadata recipe)
    {
        var cellDefinitions = new List<CellDefinition>((curves.Count - 1) * (curves[0].SurfacePoints.Count + 2));
        for (var layerIndex = 0; layerIndex < curves.Count - 1; layerIndex++)
        {
            var inner = curves[layerIndex];
            var outer = curves[layerIndex + 1];

            for (var pointIndex = 0; pointIndex < inner.SurfacePoints.Count - 1; pointIndex++)
            {
                cellDefinitions.Add(new CellDefinition(
                    layerIndex < boundaryLayerStripCount ? SolverCellType.BoundaryLayer : SolverCellType.Fluid,
                    [
                        inner.SurfacePoints[pointIndex],
                        inner.SurfacePoints[pointIndex + 1],
                        outer.SurfacePoints[pointIndex + 1],
                        outer.SurfacePoints[pointIndex],
                    ],
                    BoundaryKind.Wall,
                    BoundaryKind.None,
                    BoundaryKind.None,
                    BoundaryKind.None));
            }

            cellDefinitions.Add(new CellDefinition(
                layerIndex < boundaryLayerStripCount ? SolverCellType.BoundaryLayer : SolverCellType.Fluid,
                [
                    inner.SurfacePoints[0],
                    inner.UpperWakePoint,
                    outer.UpperWakePoint,
                    outer.SurfacePoints[0],
                ],
                BoundaryKind.UpperWake,
                BoundaryKind.None,
                BoundaryKind.None,
                BoundaryKind.None));

            cellDefinitions.Add(new CellDefinition(
                layerIndex < boundaryLayerStripCount ? SolverCellType.BoundaryLayer : SolverCellType.Fluid,
                [
                    inner.UpperWakePoint,
                    inner.LowerWakePoint,
                    outer.LowerWakePoint,
                    outer.UpperWakePoint,
                ],
                BoundaryKind.DownstreamWake,
                BoundaryKind.None,
                BoundaryKind.None,
                BoundaryKind.None));

            cellDefinitions.Add(new CellDefinition(
                layerIndex < boundaryLayerStripCount ? SolverCellType.BoundaryLayer : SolverCellType.Fluid,
                [
                    inner.SurfacePoints[^1],
                    inner.LowerWakePoint,
                    outer.LowerWakePoint,
                    outer.SurfacePoints[^1],
                ],
                BoundaryKind.LowerWake,
                BoundaryKind.None,
                BoundaryKind.None,
                BoundaryKind.None));
        }

        return AssembleMesh(chain, cellDefinitions, curves, recipe);
    }

    private static SolverMesh AssembleMesh(
        SectionSurfaceChain chain,
        IReadOnlyList<CellDefinition> cellDefinitions,
        IReadOnlyList<LayerCurve> curves,
        MeshRecipeMetadata recipe)
    {
        var faces = new List<SolverFace>();
        var cells = new List<SolverCell>(cellDefinitions.Count);
        var sharedFaces = new Dictionary<string, int>(StringComparer.Ordinal);
        var boundaryBuckets = new Dictionary<string, BoundaryBucket>(StringComparer.Ordinal)
        {
            ["body-" + chain.BodyId] = new BoundaryBucket("body-" + chain.BodyId, SolverBoundaryType.Wall, chain.BodyId),
            ["farfield-upper"] = new BoundaryBucket("farfield-upper", SolverBoundaryType.Farfield, null),
            ["farfield-lower"] = new BoundaryBucket("farfield-lower", SolverBoundaryType.Farfield, null),
            ["farfield-downstream"] = new BoundaryBucket("farfield-downstream", SolverBoundaryType.Farfield, null),
            ["farfield-outer-curve"] = new BoundaryBucket("farfield-outer-curve", SolverBoundaryType.Farfield, null),
        };

        var outerCurve = curves[^1];
        var outerSurfaceEdgeKeys = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < outerCurve.SurfacePoints.Count - 1; index++)
        {
            outerSurfaceEdgeKeys.Add(CreateUndirectedKey(outerCurve.SurfacePoints[index], outerCurve.SurfacePoints[index + 1]));
        }

        var outerUpperWakeKey = CreateUndirectedKey(outerCurve.SurfacePoints[0], outerCurve.UpperWakePoint);
        var outerLowerWakeKey = CreateUndirectedKey(outerCurve.SurfacePoints[^1], outerCurve.LowerWakePoint);
        var downstreamWakeKey = CreateUndirectedKey(outerCurve.UpperWakePoint, outerCurve.LowerWakePoint);

        for (var cellId = 0; cellId < cellDefinitions.Count; cellId++)
        {
            var definition = cellDefinitions[cellId];
            var faceIds = new List<int>(definition.Points.Count);
            for (var index = 0; index < definition.Points.Count; index++)
            {
                var start = definition.Points[index];
                var end = definition.Points[(index + 1) % definition.Points.Count];
                var key = CreateUndirectedKey(start, end);
                if (sharedFaces.TryGetValue(key, out var existingFaceId))
                {
                    var existing = faces[existingFaceId];
                    faces[existingFaceId] = new SolverFace(
                        existing.Id,
                        existing.Start,
                        existing.End,
                        existing.LeftCellId,
                        cellId,
                        existing.BoundarySegmentId);
                    faceIds.Add(existingFaceId);
                    continue;
                }

                var boundarySegmentId = ResolveBoundarySegmentId(
                    definition.EdgeBoundaryKinds[index],
                    key,
                    outerSurfaceEdgeKeys,
                    outerUpperWakeKey,
                    outerLowerWakeKey,
                    downstreamWakeKey,
                    chain.BodyId);
                var faceId = faces.Count;
                faces.Add(new SolverFace(faceId, start, end, cellId, null, boundarySegmentId));
                sharedFaces.Add(key, faceId);
                faceIds.Add(faceId);

                if (boundarySegmentId is not null)
                {
                    boundaryBuckets[boundarySegmentId].FaceIds.Add(faceId);
                }
            }

            cells.Add(new SolverCell(cellId, faceIds, definition.CellType));
        }

        var boundaries = boundaryBuckets.Values
            .Where(bucket => bucket.FaceIds.Count > 0)
            .OrderBy(bucket => bucket.BoundaryType)
            .ThenBy(bucket => bucket.SegmentId, StringComparer.Ordinal)
            .Select(bucket => new SolverBoundarySegment(
                bucket.SegmentId,
                bucket.BoundaryType,
                bucket.BodyId,
                bucket.FaceIds.Order().ToArray()))
            .ToArray();

        return new SolverMesh(
            cells,
            faces,
            boundaries,
            [new SolverBodyIdentity(chain.BodyId, chain.DisplayName, chain.InputOrder)],
            recipe);
    }

    private static string? ResolveBoundarySegmentId(
        BoundaryKind boundaryKind,
        string edgeKey,
        IReadOnlySet<string> outerSurfaceEdgeKeys,
        string outerUpperWakeKey,
        string outerLowerWakeKey,
        string downstreamWakeKey,
        string bodyId)
    {
        if (boundaryKind == BoundaryKind.Wall)
        {
            return "body-" + bodyId;
        }

        if (outerSurfaceEdgeKeys.Contains(edgeKey))
        {
            return "farfield-outer-curve";
        }

        if (edgeKey == outerUpperWakeKey)
        {
            return "farfield-upper";
        }

        if (edgeKey == outerLowerWakeKey)
        {
            return "farfield-lower";
        }

        if (edgeKey == downstreamWakeKey)
        {
            return "farfield-downstream";
        }

        return null;
    }

    private static string CreateUndirectedKey(SolverPoint start, SolverPoint end)
    {
        var first = CreatePointKey(start);
        var second = CreatePointKey(end);
        return string.CompareOrdinal(first, second) <= 0
            ? $"{first}|{second}"
            : $"{second}|{first}";
    }

    private static string CreatePointKey(SolverPoint point)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{Math.Round(point.X, 12):G17},{Math.Round(point.Y, 12):G17}");
    }

    private static double ComputeSignedArea(IReadOnlyList<SolverPoint> points)
    {
        var area = 0.0;
        for (var index = 0; index < points.Count; index++)
        {
            var next = points[(index + 1) % points.Count];
            area += (points[index].X * next.Y) - (next.X * points[index].Y);
        }

        return 0.5 * area;
    }

    private static double Lerp(double start, double end, double interpolation)
    {
        return start + ((end - start) * interpolation);
    }

    private enum BoundaryKind
    {
        None,
        Wall,
        UpperWake,
        LowerWake,
        DownstreamWake,
    }

    private sealed record LayerCurve(
        IReadOnlyList<SolverPoint> SurfacePoints,
        SolverPoint UpperWakePoint,
        SolverPoint LowerWakePoint,
        double OffsetDistance);

    private sealed record CellDefinition(
        SolverCellType CellType,
        IReadOnlyList<SolverPoint> Points,
        BoundaryKind Edge0,
        BoundaryKind Edge1,
        BoundaryKind Edge2,
        BoundaryKind Edge3)
    {
        public IReadOnlyList<BoundaryKind> EdgeBoundaryKinds { get; } = [Edge0, Edge1, Edge2, Edge3];
    }

    private sealed class BoundaryBucket(string segmentId, SolverBoundaryType boundaryType, string? bodyId)
    {
        public string SegmentId { get; } = segmentId;

        public SolverBoundaryType BoundaryType { get; } = boundaryType;

        public string? BodyId { get; } = bodyId;

        public List<int> FaceIds { get; } = [];
    }
}
