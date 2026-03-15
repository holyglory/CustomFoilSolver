using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Surface;
using NetTopologySuite.Geometries;

namespace CustomFoilSolver.Meshing.Cartesian;

public sealed record CutCellClipResult(
    IReadOnlyList<SolverCell> Cells,
    IReadOnlyList<SolverFace> Faces,
    IReadOnlyList<SolverBoundarySegment> Boundaries,
    IReadOnlyList<SolverBodyIdentity> BodyIdentities,
    string DeterministicSignature)
{
    public IReadOnlyList<SolverCell> Cells { get; } = Cells ?? throw new ArgumentNullException(nameof(Cells));

    public IReadOnlyList<SolverFace> Faces { get; } = Faces ?? throw new ArgumentNullException(nameof(Faces));

    public IReadOnlyList<SolverBoundarySegment> Boundaries { get; } = Boundaries ?? throw new ArgumentNullException(nameof(Boundaries));

    public IReadOnlyList<SolverBodyIdentity> BodyIdentities { get; } = BodyIdentities ?? throw new ArgumentNullException(nameof(BodyIdentities));

    public string DeterministicSignature { get; } = string.IsNullOrWhiteSpace(DeterministicSignature)
        ? throw new ArgumentException("Deterministic signature is required.", nameof(DeterministicSignature))
        : DeterministicSignature;
}

public sealed class CutCellClipper
{
    private const double CoordinateTolerance = 1.0e-9;
    private const double AgglomerationCornerAngleThresholdDegrees = 4.0;
    private const double PreClipRefinementCornerAngleThresholdDegrees = 8.0;
    private const double PreClipRefinementFillRatioThreshold = 0.14;
    private static readonly GeometryFactory GeometryFactory = new();

    public CutCellClipResult Clip(CartesianBackgroundGrid backgroundGrid, SectionSurfaceDiscretization surfaces)
    {
        ArgumentNullException.ThrowIfNull(backgroundGrid);
        ArgumentNullException.ThrowIfNull(surfaces);

        var clippingContext = BuildClippingContext(surfaces);
        var polygonCells = CreatePolygonCells(backgroundGrid, clippingContext);

        var agglomeratedCells = AgglomeratePoorQualityCutCells(polygonCells);
        var orderedCells = agglomeratedCells
            .OrderBy(cell => cell.PrimaryBackgroundCellId)
            .ThenBy(cell => cell.CellType)
            .ThenBy(cell => cell.DeterministicKey, StringComparer.Ordinal)
            .ThenBy(cell => cell.Polygon.Centroid.X)
            .ThenBy(cell => cell.Polygon.Centroid.Y)
            .ToArray();

        var faces = new List<SolverFace>();
        var cells = new List<SolverCell>(orderedCells.Length);
        var sharedFaces = new Dictionary<string, FaceAccumulator>(StringComparer.Ordinal);
        var boundaryBuckets = new Dictionary<string, BoundaryBucket>(StringComparer.Ordinal);

        for (var cellId = 0; cellId < orderedCells.Length; cellId++)
        {
            var polygonCell = orderedCells[cellId];
            var coordinates = polygonCell.Polygon.ExteriorRing.Coordinates;
            var faceIds = new List<int>(coordinates.Length - 1);
            for (var index = 0; index < coordinates.Length - 1; index++)
            {
                var start = new SolverPoint(coordinates[index].X, coordinates[index].Y);
                var end = new SolverPoint(coordinates[index + 1].X, coordinates[index + 1].Y);
                var key = CreateUndirectedKey(start, end);
                if (sharedFaces.TryGetValue(key, out var existing))
                {
                    var currentFace = faces[existing.FaceId];
                    faces[existing.FaceId] = new SolverFace(
                        currentFace.Id,
                        currentFace.Start,
                        currentFace.End,
                        currentFace.LeftCellId,
                        cellId,
                        currentFace.BoundarySegmentId);
                    faceIds.Add(existing.FaceId);
                    continue;
                }

                var boundary = ResolveBoundary(start, end, backgroundGrid.Domain, clippingContext.Chains, clippingContext.BodyPolygons);
                var faceId = faces.Count;
                var boundarySegmentId = boundary?.SegmentId;
                faces.Add(new SolverFace(faceId, start, end, cellId, null, boundarySegmentId));
                sharedFaces.Add(key, new FaceAccumulator(faceId));
                faceIds.Add(faceId);

                if (boundary is not null)
                {
                    if (!boundaryBuckets.TryGetValue(boundary.SegmentId, out var bucket))
                    {
                        bucket = new BoundaryBucket(boundary.SegmentId, boundary.BoundaryType, boundary.BodyId);
                        boundaryBuckets.Add(boundary.SegmentId, bucket);
                    }

                    bucket.FaceIds.Add(faceId);
                }
            }

            cells.Add(new SolverCell(cellId, faceIds, polygonCell.CellType));
        }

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

        return new CutCellClipResult(
            cells,
            faces,
            boundaries,
            clippingContext.Bodies,
            CreateSignature(cells, faces, boundaries, clippingContext.Bodies));
    }

    public IReadOnlyList<int> CollectBackgroundRefinementCandidates(
        CartesianBackgroundGrid backgroundGrid,
        SectionSurfaceDiscretization surfaces)
    {
        ArgumentNullException.ThrowIfNull(backgroundGrid);
        ArgumentNullException.ThrowIfNull(surfaces);

        var clippingContext = BuildClippingContext(surfaces);
        var backgroundCellsById = backgroundGrid.Cells.ToDictionary(cell => cell.Id);

        return CreatePolygonCells(backgroundGrid, clippingContext)
            .Where(cell => cell.CellType == SolverCellType.CutCell)
            .Where(cell =>
            {
                var analysis = AnalyzePolygon(cell.Polygon);
                var backgroundCell = backgroundCellsById[cell.PrimaryBackgroundCellId];
                var backgroundCellArea = (backgroundCell.MaxX - backgroundCell.MinX) * (backgroundCell.MaxY - backgroundCell.MinY);
                var fluidFillRatio = backgroundCellArea <= CoordinateTolerance
                    ? 1.0
                    : Math.Abs(cell.Polygon.Area) / backgroundCellArea;

                return analysis.MinimumCornerAngleDegrees <= PreClipRefinementCornerAngleThresholdDegrees
                    || fluidFillRatio <= PreClipRefinementFillRatioThreshold
                    || fluidFillRatio >= 1.0 - PreClipRefinementFillRatioThreshold;
            })
            .Select(cell => cell.PrimaryBackgroundCellId)
            .Distinct()
            .Order()
            .ToArray();
    }

    private static ClippingContext BuildClippingContext(SectionSurfaceDiscretization surfaces)
    {
        var chains = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .ToArray();
        var bodyPolygons = chains.ToDictionary(chain => chain.BodyId, CreatePolygon, StringComparer.Ordinal);
        var bodyUnion = GeometryFactory.BuildGeometry(bodyPolygons.Values.ToList()).Union();
        var bodies = chains
            .Select(chain => new SolverBodyIdentity(chain.BodyId, chain.DisplayName, chain.InputOrder))
            .ToArray();

        return new ClippingContext(chains, bodyPolygons, bodyUnion, bodies);
    }

    private static IReadOnlyList<PolygonCell> CreatePolygonCells(
        CartesianBackgroundGrid backgroundGrid,
        ClippingContext clippingContext)
    {
        var polygonCells = new List<PolygonCell>();
        foreach (var backgroundCell in backgroundGrid.Cells)
        {
            var cellPolygon = CreateRectangle(backgroundCell);
            if (clippingContext.BodyUnion.Covers(cellPolygon))
            {
                continue;
            }

            var fluidGeometry = cellPolygon.Difference(clippingContext.BodyUnion);
            foreach (var polygon in EnumeratePolygons(fluidGeometry))
            {
                if (polygon.Area <= CoordinateTolerance)
                {
                    continue;
                }

                var cellType = cellPolygon.EqualsTopologically(polygon)
                    ? SolverCellType.Fluid
                    : SolverCellType.CutCell;
                polygonCells.Add(new PolygonCell([backgroundCell.Id], cellType, polygon));
            }
        }

        return polygonCells;
    }

    private static IEnumerable<Polygon> EnumeratePolygons(NetTopologySuite.Geometries.Geometry geometry)
    {
        switch (geometry)
        {
            case Polygon polygon:
                yield return polygon;
                yield break;
            case MultiPolygon multiPolygon:
                for (var index = 0; index < multiPolygon.NumGeometries; index++)
                {
                    yield return (Polygon)multiPolygon.GetGeometryN(index);
                }

                yield break;
            case GeometryCollection collection:
                for (var index = 0; index < collection.NumGeometries; index++)
                {
                    foreach (var polygon in EnumeratePolygons(collection.GetGeometryN(index)))
                    {
                        yield return polygon;
                    }
                }

                yield break;
        }
    }

    private static IReadOnlyList<PolygonCell> AgglomeratePoorQualityCutCells(IReadOnlyList<PolygonCell> polygonCells)
    {
        var workingCells = polygonCells
            .Select(cell => new PolygonCell([cell.PrimaryBackgroundCellId], cell.CellType, cell.Polygon))
            .ToList();
        var madeProgress = true;

        while (madeProgress)
        {
            madeProgress = false;
            var sharedEdges = BuildSharedEdgeMap(workingCells);
            for (var cellIndex = 0; cellIndex < workingCells.Count; cellIndex++)
            {
                var cell = workingCells[cellIndex];
                if (!RequiresAgglomeration(cell))
                {
                    continue;
                }

                if (!TryAgglomerateCell(cellIndex, workingCells, sharedEdges))
                {
                    continue;
                }

                madeProgress = true;
                break;
            }
        }

        return workingCells;
    }

    private static Dictionary<string, List<SharedEdgeReference>> BuildSharedEdgeMap(IReadOnlyList<PolygonCell> cells)
    {
        var map = new Dictionary<string, List<SharedEdgeReference>>(StringComparer.Ordinal);
        for (var cellIndex = 0; cellIndex < cells.Count; cellIndex++)
        {
            var coordinates = cells[cellIndex].Polygon.ExteriorRing.Coordinates;
            for (var coordinateIndex = 0; coordinateIndex < coordinates.Length - 1; coordinateIndex++)
            {
                var start = new SolverPoint(coordinates[coordinateIndex].X, coordinates[coordinateIndex].Y);
                var end = new SolverPoint(coordinates[coordinateIndex + 1].X, coordinates[coordinateIndex + 1].Y);
                var key = CreateUndirectedKey(start, end);
                if (!map.TryGetValue(key, out var references))
                {
                    references = [];
                    map.Add(key, references);
                }

                references.Add(new SharedEdgeReference(
                    cellIndex,
                    start,
                    end,
                    Distance(start, end)));
            }
        }

        return map;
    }

    private static bool RequiresAgglomeration(PolygonCell cell)
    {
        return cell.CellType == SolverCellType.CutCell
            && AnalyzePolygon(cell.Polygon).MinimumCornerAngleDegrees <= AgglomerationCornerAngleThresholdDegrees;
    }

    private static bool TryAgglomerateCell(
        int targetCellIndex,
        IList<PolygonCell> workingCells,
        IReadOnlyDictionary<string, List<SharedEdgeReference>> sharedEdges)
    {
        var targetCell = workingCells[targetCellIndex];
        var targetAnalysis = AnalyzePolygon(targetCell.Polygon);
        var candidateMerges = sharedEdges.Values
            .Where(references => references.Count == 2 && references.Any(reference => reference.CellIndex == targetCellIndex))
            .Select(references =>
            {
                var targetReference = references.Single(reference => reference.CellIndex == targetCellIndex);
                var neighborReference = references.Single(reference => reference.CellIndex != targetCellIndex);
                var neighborCell = workingCells[neighborReference.CellIndex];
                var merged = targetCell.Polygon.Union(neighborCell.Polygon);
                return merged is Polygon polygon
                    ? new AgglomerationCandidate(
                        NeighborCellIndex: neighborReference.CellIndex,
                        SharedEdgeLength: targetReference.Length,
                        MergedPolygon: polygon,
                        Analysis: AnalyzePolygon(polygon),
                        NeighborCellType: neighborCell.CellType)
                    : null;
            })
            .Where(candidate => candidate is not null)
            .Cast<AgglomerationCandidate>()
            .OrderByDescending(candidate => candidate.Analysis.MinimumCornerAngleDegrees)
            .ThenByDescending(candidate => candidate.SharedEdgeLength)
            .ThenBy(candidate => candidate.NeighborCellType)
            .ThenBy(candidate => workingCells[candidate.NeighborCellIndex].DeterministicKey, StringComparer.Ordinal)
            .ToArray();

        var selected = candidateMerges
            .FirstOrDefault(candidate => candidate.Analysis.MinimumCornerAngleDegrees > targetAnalysis.MinimumCornerAngleDegrees + 1.0e-9);
        if (selected is null && targetAnalysis.BoundingBoxFillRatio < 0.45)
        {
            selected = candidateMerges
                .FirstOrDefault(candidate =>
                    candidate.Analysis.BoundingBoxFillRatio > targetAnalysis.BoundingBoxFillRatio + 1.0e-9
                    && candidate.Analysis.MinimumCornerAngleDegrees >= targetAnalysis.MinimumCornerAngleDegrees - 0.5);
        }

        if (selected is null)
        {
            return false;
        }

        var neighborCell = workingCells[selected.NeighborCellIndex];
        var mergedBackgroundCellIds = targetCell.BackgroundCellIds
            .Concat(neighborCell.BackgroundCellIds)
            .Distinct()
            .Order()
            .ToArray();
        var mergedCell = new PolygonCell(
            mergedBackgroundCellIds,
            targetCell.CellType == SolverCellType.CutCell || neighborCell.CellType == SolverCellType.CutCell
                ? SolverCellType.CutCell
                : SolverCellType.Fluid,
            selected.MergedPolygon);

        var removedIndex = Math.Max(targetCellIndex, selected.NeighborCellIndex);
        var retainedIndex = Math.Min(targetCellIndex, selected.NeighborCellIndex);
        workingCells[retainedIndex] = mergedCell;
        workingCells.RemoveAt(removedIndex);
        return true;
    }

    private static Polygon CreateRectangle(CartesianBackgroundCell cell)
    {
        return GeometryFactory.CreatePolygon(
            [
                new Coordinate(cell.MinX, cell.MinY),
                new Coordinate(cell.MaxX, cell.MinY),
                new Coordinate(cell.MaxX, cell.MaxY),
                new Coordinate(cell.MinX, cell.MaxY),
                new Coordinate(cell.MinX, cell.MinY),
            ]);
    }

    private static Polygon CreatePolygon(SectionSurfaceChain chain)
    {
        var points = chain.Loop;
        var uniquePoints = points[0].Equals(points[^1])
            ? points.Take(points.Count - 1)
            : points;
        var coordinates = uniquePoints
            .Select(point => new Coordinate(point.X, point.Y))
            .Append(new Coordinate(uniquePoints.First().X, uniquePoints.First().Y))
            .ToArray();
        return GeometryFactory.CreatePolygon(coordinates);
    }

    private static BoundaryDescriptor? ResolveBoundary(
        SolverPoint start,
        SolverPoint end,
        FarfieldDomain domain,
        IReadOnlyList<SectionSurfaceChain> chains,
        IReadOnlyDictionary<string, Polygon> bodyPolygons)
    {
        if (IsVertical(start, end) && Near(start.X, domain.MinX) && Near(end.X, domain.MinX))
        {
            return new BoundaryDescriptor("farfield-left", SolverBoundaryType.Farfield, null);
        }

        if (IsVertical(start, end) && Near(start.X, domain.MaxX) && Near(end.X, domain.MaxX))
        {
            return new BoundaryDescriptor("farfield-right", SolverBoundaryType.Farfield, null);
        }

        if (IsHorizontal(start, end) && Near(start.Y, domain.MinY) && Near(end.Y, domain.MinY))
        {
            return new BoundaryDescriptor("farfield-bottom", SolverBoundaryType.Farfield, null);
        }

        if (IsHorizontal(start, end) && Near(start.Y, domain.MaxY) && Near(end.Y, domain.MaxY))
        {
            return new BoundaryDescriptor("farfield-top", SolverBoundaryType.Farfield, null);
        }

        var midPoint = new Coordinate(0.5 * (start.X + end.X), 0.5 * (start.Y + end.Y));
        foreach (var chain in chains)
        {
            var polygon = bodyPolygons[chain.BodyId];
            if (polygon.Boundary.Distance(GeometryFactory.CreatePoint(midPoint)) <= CoordinateTolerance * 10.0)
            {
                return new BoundaryDescriptor($"body-{chain.BodyId}", SolverBoundaryType.Wall, chain.BodyId);
            }
        }

        return null;
    }

    private static bool IsVertical(SolverPoint start, SolverPoint end)
    {
        return Near(start.X, end.X);
    }

    private static bool IsHorizontal(SolverPoint start, SolverPoint end)
    {
        return Near(start.Y, end.Y);
    }

    private static bool Near(double left, double right)
    {
        return Math.Abs(left - right) <= CoordinateTolerance * Math.Max(1.0, Math.Max(Math.Abs(left), Math.Abs(right)));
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

    private static PolygonAnalysis AnalyzePolygon(Polygon polygon)
    {
        var coordinates = polygon.ExteriorRing.Coordinates;
        var uniqueCoordinates = coordinates.Length > 1 && coordinates[0].Equals2D(coordinates[^1])
            ? coordinates.Take(coordinates.Length - 1).ToArray()
            : coordinates;
        var minX = uniqueCoordinates.Min(coordinate => coordinate.X);
        var maxX = uniqueCoordinates.Max(coordinate => coordinate.X);
        var minY = uniqueCoordinates.Min(coordinate => coordinate.Y);
        var maxY = uniqueCoordinates.Max(coordinate => coordinate.Y);
        var boundingBoxArea = Math.Max(CoordinateTolerance, (maxX - minX) * (maxY - minY));
        var minimumCornerAngleDegrees = uniqueCoordinates
            .Select((coordinate, index) => MeasureInteriorAngleDegrees(
                uniqueCoordinates[(index + uniqueCoordinates.Length - 1) % uniqueCoordinates.Length],
                coordinate,
                uniqueCoordinates[(index + 1) % uniqueCoordinates.Length]))
            .Min();

        return new PolygonAnalysis(
            minimumCornerAngleDegrees,
            Math.Abs(polygon.Area),
            Math.Abs(polygon.Area) / boundingBoxArea);
    }

    private static double MeasureInteriorAngleDegrees(Coordinate previous, Coordinate current, Coordinate next)
    {
        var leftX = previous.X - current.X;
        var leftY = previous.Y - current.Y;
        var rightX = next.X - current.X;
        var rightY = next.Y - current.Y;
        var denominator = Math.Max(CoordinateTolerance, Magnitude(leftX, leftY) * Magnitude(rightX, rightY));
        var cosine = Math.Clamp(((leftX * rightX) + (leftY * rightY)) / denominator, -1.0, 1.0);
        return Math.Acos(cosine) * (180.0 / Math.PI);
    }

    private static double Magnitude(double x, double y)
    {
        return Math.Sqrt((x * x) + (y * y));
    }

    private static double Distance(SolverPoint start, SolverPoint end)
    {
        return Magnitude(end.X - start.X, end.Y - start.Y);
    }

    private static string CreateSignature(
        IEnumerable<SolverCell> cells,
        IEnumerable<SolverFace> faces,
        IEnumerable<SolverBoundarySegment> boundaries,
        IEnumerable<SolverBodyIdentity> bodies)
    {
        var payload = string.Join(
            "||",
            cells.Select(cell => $"{cell.Id}:{cell.CellType}:{string.Join(',', cell.FaceIds)}")
                .Concat(faces.Select(face => string.Create(
                    CultureInfo.InvariantCulture,
                    $"face:{face.Id}:{face.Start.X:G17},{face.Start.Y:G17}>{face.End.X:G17},{face.End.Y:G17}:{face.LeftCellId}:{face.RightCellId}:{face.BoundarySegmentId}")))
                .Concat(boundaries.Select(boundary => $"{boundary.SegmentId}:{boundary.BoundaryType}:{boundary.BodyId}:{string.Join(',', boundary.FaceIds)}"))
                .Concat(bodies.Select(body => $"{body.BodyId}:{body.DisplayName}:{body.InputOrder}")));
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes);
    }

    private sealed record PolygonCell(
        IReadOnlyList<int> BackgroundCellIds,
        SolverCellType CellType,
        Polygon Polygon)
    {
        public int PrimaryBackgroundCellId => BackgroundCellIds[0];

        public string DeterministicKey => string.Join(",", BackgroundCellIds);
    }

    private sealed record SharedEdgeReference(
        int CellIndex,
        SolverPoint Start,
        SolverPoint End,
        double Length);

    private sealed record PolygonAnalysis(
        double MinimumCornerAngleDegrees,
        double Area,
        double BoundingBoxFillRatio);

    private sealed record AgglomerationCandidate(
        int NeighborCellIndex,
        double SharedEdgeLength,
        Polygon MergedPolygon,
        PolygonAnalysis Analysis,
        SolverCellType NeighborCellType);

    private sealed record FaceAccumulator(int FaceId);

    private sealed record BoundaryDescriptor(string SegmentId, SolverBoundaryType BoundaryType, string? BodyId);

    private sealed record ClippingContext(
        IReadOnlyList<SectionSurfaceChain> Chains,
        IReadOnlyDictionary<string, Polygon> BodyPolygons,
        NetTopologySuite.Geometries.Geometry BodyUnion,
        IReadOnlyList<SolverBodyIdentity> Bodies);

    private sealed class BoundaryBucket(string segmentId, SolverBoundaryType boundaryType, string? bodyId)
    {
        public string SegmentId { get; } = segmentId;

        public SolverBoundaryType BoundaryType { get; } = boundaryType;

        public string? BodyId { get; } = bodyId;

        public List<int> FaceIds { get; } = [];
    }
}
