using System.Globalization;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Cartesian;

public sealed class SquareLeafPreviewMeshBuilder
{
    private const double CoordinateTolerance = 1.0e-9;

    public SolverMesh Build(
        CartesianBackgroundGrid grid,
        SectionSurfaceDiscretization surfaces,
        MeshRecipeMetadata recipe,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(surfaces);
        ArgumentNullException.ThrowIfNull(recipe);

        var bodyClassifier = CartesianBodyClassifier.Create(surfaces);
        var cellRelations = grid.Cells.ToDictionary(
            cell => cell.Id,
            cell =>
            {
                var bounds = grid.ResolveBounds(cell);
                return bodyClassifier.ClassifyCell(bounds.MinX, bounds.MaxX, bounds.MinY, bounds.MaxY);
            });
        var clippingCells = grid.Cells
            .Where(cell => cellRelations[cell.Id] != CartesianBodyCellRelation.Inside)
            .ToArray();
        var visibleCells = clippingCells;
        var edgeRecords = CreateEdgeRecords(grid, visibleCells);
        var faceBuild = BuildFaces(grid.Cells.Count, edgeRecords);
        var faces = faceBuild.Faces;
        var boundaryBuckets = faceBuild.BoundaryBuckets;
        var wallTouchedCellIds = new HashSet<int>();
        var bodyCrossingCellIds = visibleCells
            .Where(cell => cellRelations[cell.Id] == CartesianBodyCellRelation.Crossing)
            .Select(cell => cell.Id)
            .ToHashSet();

        foreach (var chain in surfaces.Chains
                     .OrderBy(entry => entry.InputOrder)
                     .ThenBy(entry => entry.BodyId, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var boundarySegmentId = string.Create(CultureInfo.InvariantCulture, $"wall:{chain.BodyId}");
            if (!boundaryBuckets.TryGetValue(boundarySegmentId, out var wallBucket))
            {
                wallBucket = new BoundaryBucket(boundarySegmentId, SolverBoundaryType.Wall, chain.BodyId);
                boundaryBuckets.Add(boundarySegmentId, wallBucket);
            }

            for (var pointIndex = 0; pointIndex < chain.Loop.Count; pointIndex++)
            {
                var start = chain.Loop[pointIndex];
                var end = chain.Loop[(pointIndex + 1) % chain.Loop.Count];
                foreach (var clipped in ClipSegmentAcrossCells(grid, clippingCells, start.X, start.Y, end.X, end.Y))
                {
                    var faceId = faces.Count;
                    faces.Add(new SolverFace(
                        faceId,
                        new SolverPoint(clipped.StartX, clipped.StartY),
                        new SolverPoint(clipped.EndX, clipped.EndY),
                        clipped.CellId,
                        null,
                        boundarySegmentId));
                    wallBucket.FaceIds.Add(faceId);
                    wallTouchedCellIds.Add(clipped.CellId);
                }
            }
        }

        var cells = visibleCells
            .Select(cell => new SolverCell(
                cell.Id,
                faceBuild.CellFaceIds[cell.Id]
                    .OrderBy(entry => entry.Key)
                    .SelectMany(entry => entry.Value)
                    .ToArray(),
                wallTouchedCellIds.Contains(cell.Id) || bodyCrossingCellIds.Contains(cell.Id)
                    ? SolverCellType.CutCell
                    : SolverCellType.Fluid))
            .ToArray();
        var boundaries = boundaryBuckets.Values
            .OrderBy(bucket => bucket.BoundaryType)
            .ThenBy(bucket => bucket.BodyId, StringComparer.Ordinal)
            .ThenBy(bucket => bucket.SegmentId, StringComparer.Ordinal)
            .Select(bucket => new SolverBoundarySegment(
                bucket.SegmentId,
                bucket.BoundaryType,
                bucket.BodyId,
                bucket.FaceIds.Order().ToArray()))
            .ToArray();
        var bodyIdentities = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .Select(chain => new SolverBodyIdentity(chain.BodyId, chain.DisplayName, chain.InputOrder))
            .DistinctBy(identity => identity.BodyId)
            .ToArray();

        return new SolverMesh(cells, faces, boundaries, bodyIdentities, recipe);
    }

    private static IReadOnlyList<CellEdgeRecord> CreateEdgeRecords(
        CartesianBackgroundGrid grid,
        IReadOnlyList<CartesianBackgroundCell> cells)
    {
        var records = new List<CellEdgeRecord>(cells.Count * 4);
        foreach (var cell in cells)
        {
            var bounds = grid.ResolveBounds(cell);
            var leftBoundary = cell.BoundaryLabels.Contains(CartesianBoundaryLabel.LeftFarfield)
                ? string.Create(CultureInfo.InvariantCulture, $"farfield:left:{cell.Id}")
                : null;
            var rightBoundary = cell.BoundaryLabels.Contains(CartesianBoundaryLabel.RightFarfield)
                ? string.Create(CultureInfo.InvariantCulture, $"farfield:right:{cell.Id}")
                : null;
            var bottomBoundary = cell.BoundaryLabels.Contains(CartesianBoundaryLabel.BottomFarfield)
                ? string.Create(CultureInfo.InvariantCulture, $"farfield:bottom:{cell.Id}")
                : null;
            var topBoundary = cell.BoundaryLabels.Contains(CartesianBoundaryLabel.TopFarfield)
                ? string.Create(CultureInfo.InvariantCulture, $"farfield:top:{cell.Id}")
                : null;

            records.Add(new CellEdgeRecord(cell.Id, 0, new SolverPoint(bounds.MinX, bounds.MinY), new SolverPoint(bounds.MinX, bounds.MaxY), SolverBoundaryType.Farfield, null, leftBoundary));
            records.Add(new CellEdgeRecord(cell.Id, 1, new SolverPoint(bounds.MaxX, bounds.MinY), new SolverPoint(bounds.MaxX, bounds.MaxY), SolverBoundaryType.Farfield, null, rightBoundary));
            records.Add(new CellEdgeRecord(cell.Id, 2, new SolverPoint(bounds.MinX, bounds.MinY), new SolverPoint(bounds.MaxX, bounds.MinY), SolverBoundaryType.Farfield, null, bottomBoundary));
            records.Add(new CellEdgeRecord(cell.Id, 3, new SolverPoint(bounds.MinX, bounds.MaxY), new SolverPoint(bounds.MaxX, bounds.MaxY), SolverBoundaryType.Farfield, null, topBoundary));
        }

        return records;
    }

    private static FaceBuildResult BuildFaces(
        int cellCapacity,
        IReadOnlyList<CellEdgeRecord> edges)
    {
        var faces = new List<SolverFace>(edges.Count * 2);
        var boundaryBuckets = new Dictionary<string, BoundaryBucket>(StringComparer.Ordinal);
        var cellFaceIds = Enumerable.Range(0, cellCapacity)
            .Select(_ => new SortedDictionary<int, List<int>>())
            .ToArray();

        var interiorBuckets = edges
            .GroupBy(CreateBucketKey, StringComparer.Ordinal);

        foreach (var bucket in interiorBuckets)
        {
            var records = bucket.ToArray();
            var axisValues = records
                .SelectMany(record => new[] { GetAxisStart(record), GetAxisEnd(record) })
                .Distinct()
                .Order()
                .ToArray();

            for (var axisIndex = 0; axisIndex < axisValues.Length - 1; axisIndex++)
            {
                var segmentStart = axisValues[axisIndex];
                var segmentEnd = axisValues[axisIndex + 1];
                if (segmentEnd - segmentStart <= CoordinateTolerance)
                {
                    continue;
                }

                var covering = records
                    .Where(record => CoversAtomicSegment(record, segmentStart, segmentEnd))
                    .ToArray();
                if (covering.Length == 0)
                {
                    continue;
                }

                var (start, end) = CreateAtomicSegment(bucket.Key, segmentStart, segmentEnd);
                var uniqueCellIds = covering
                    .Select(record => record.CellId)
                    .Distinct()
                    .Order()
                    .ToArray();
                var boundarySegmentId = uniqueCellIds.Length == 1
                    ? covering.Select(record => record.BoundarySegmentId).FirstOrDefault(candidate => candidate is not null)
                    : null;
                var faceId = faces.Count;
                faces.Add(new SolverFace(
                    faceId,
                    start,
                    end,
                    uniqueCellIds[0],
                    uniqueCellIds.Length > 1 ? uniqueCellIds[^1] : null,
                    boundarySegmentId));

                foreach (var record in covering)
                {
                    AddCellFaceId(cellFaceIds[record.CellId], record.EdgeIndex, faceId);
                }

                if (boundarySegmentId is not null)
                {
                    if (!boundaryBuckets.TryGetValue(boundarySegmentId, out var bucketBoundary))
                    {
                        bucketBoundary = new BoundaryBucket(boundarySegmentId, SolverBoundaryType.Farfield, null);
                        boundaryBuckets.Add(boundarySegmentId, bucketBoundary);
                    }

                    bucketBoundary.FaceIds.Add(faceId);
                }
            }
        }

        return new FaceBuildResult(faces, boundaryBuckets, cellFaceIds);
    }

    private static IEnumerable<ClippedSurfaceSegment> ClipSegmentAcrossCells(
        CartesianBackgroundGrid grid,
        IReadOnlyList<CartesianBackgroundCell> cells,
        double startX,
        double startY,
        double endX,
        double endY)
    {
        var segmentMinX = Math.Min(startX, endX);
        var segmentMaxX = Math.Max(startX, endX);
        var segmentMinY = Math.Min(startY, endY);
        var segmentMaxY = Math.Max(startY, endY);

        foreach (var cell in cells)
        {
            var bounds = grid.ResolveBounds(cell);
            if (bounds.MaxX < segmentMinX - CoordinateTolerance
                || bounds.MinX > segmentMaxX + CoordinateTolerance
                || bounds.MaxY < segmentMinY - CoordinateTolerance
                || bounds.MinY > segmentMaxY + CoordinateTolerance)
            {
                continue;
            }

            if (!TryClipSegmentToRectangle(
                    startX,
                    startY,
                    endX,
                    endY,
                    bounds.MinX,
                    bounds.MaxX,
                    bounds.MinY,
                    bounds.MaxY,
                    out var clippedStartX,
                    out var clippedStartY,
                    out var clippedEndX,
                    out var clippedEndY))
            {
                continue;
            }

            yield return new ClippedSurfaceSegment(cell.Id, clippedStartX, clippedStartY, clippedEndX, clippedEndY);
        }
    }

    private static bool TryClipSegmentToRectangle(
        double startX,
        double startY,
        double endX,
        double endY,
        double minX,
        double maxX,
        double minY,
        double maxY,
        out double clippedStartX,
        out double clippedStartY,
        out double clippedEndX,
        out double clippedEndY)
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
            clippedStartX = 0.0;
            clippedStartY = 0.0;
            clippedEndX = 0.0;
            clippedEndY = 0.0;
            return false;
        }

        clippedStartX = startX + (dx * t0);
        clippedStartY = startY + (dy * t0);
        clippedEndX = startX + (dx * t1);
        clippedEndY = startY + (dy * t1);
        return true;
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

    private static string CreateBucketKey(CellEdgeRecord edge)
    {
        if (Math.Abs(edge.Start.X - edge.End.X) <= CoordinateTolerance)
        {
            return string.Create(CultureInfo.InvariantCulture, $"V:{Math.Round(edge.Start.X, 12):G17}");
        }

        return string.Create(CultureInfo.InvariantCulture, $"H:{Math.Round(edge.Start.Y, 12):G17}");
    }

    private static double GetAxisStart(CellEdgeRecord edge)
    {
        return Math.Abs(edge.Start.X - edge.End.X) <= CoordinateTolerance
            ? Math.Min(edge.Start.Y, edge.End.Y)
            : Math.Min(edge.Start.X, edge.End.X);
    }

    private static double GetAxisEnd(CellEdgeRecord edge)
    {
        return Math.Abs(edge.Start.X - edge.End.X) <= CoordinateTolerance
            ? Math.Max(edge.Start.Y, edge.End.Y)
            : Math.Max(edge.Start.X, edge.End.X);
    }

    private static bool CoversAtomicSegment(CellEdgeRecord edge, double segmentStart, double segmentEnd)
    {
        return GetAxisStart(edge) <= segmentStart + CoordinateTolerance
            && GetAxisEnd(edge) >= segmentEnd - CoordinateTolerance;
    }

    private static (SolverPoint Start, SolverPoint End) CreateAtomicSegment(string bucketKey, double segmentStart, double segmentEnd)
    {
        var parts = bucketKey.Split(':');
        var axisValue = double.Parse(parts[1], CultureInfo.InvariantCulture);
        return parts[0] == "V"
            ? (new SolverPoint(axisValue, segmentStart), new SolverPoint(axisValue, segmentEnd))
            : (new SolverPoint(segmentStart, axisValue), new SolverPoint(segmentEnd, axisValue));
    }

    private static void AddCellFaceId(IDictionary<int, List<int>> faceMap, int edgeIndex, int faceId)
    {
        if (!faceMap.TryGetValue(edgeIndex, out var faceIds))
        {
            faceIds = [];
            faceMap.Add(edgeIndex, faceIds);
        }

        if (!faceIds.Contains(faceId))
        {
            faceIds.Add(faceId);
        }
    }

    private sealed record CellEdgeRecord(
        int CellId,
        int EdgeIndex,
        SolverPoint Start,
        SolverPoint End,
        SolverBoundaryType BoundaryType,
        string? BodyId,
        string? BoundarySegmentId);

    private sealed record ClippedSurfaceSegment(
        int CellId,
        double StartX,
        double StartY,
        double EndX,
        double EndY);

    private sealed record BoundaryBucket(string SegmentId, SolverBoundaryType BoundaryType, string? BodyId)
    {
        public List<int> FaceIds { get; } = [];
    }

    private sealed record FaceBuildResult(
        List<SolverFace> Faces,
        Dictionary<string, BoundaryBucket> BoundaryBuckets,
        SortedDictionary<int, List<int>>[] CellFaceIds);
}
