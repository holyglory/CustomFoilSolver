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
    private static readonly GeometryFactory GeometryFactory = new();

    public CutCellClipResult Clip(CartesianBackgroundGrid backgroundGrid, SectionSurfaceDiscretization surfaces)
    {
        ArgumentNullException.ThrowIfNull(backgroundGrid);
        ArgumentNullException.ThrowIfNull(surfaces);

        var chains = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .ToArray();
        var bodyPolygons = chains.ToDictionary(chain => chain.BodyId, CreatePolygon, StringComparer.Ordinal);
        var bodyUnion = GeometryFactory.BuildGeometry(bodyPolygons.Values.ToList()).Union();
        var bodies = chains
            .Select(chain => new SolverBodyIdentity(chain.BodyId, chain.DisplayName, chain.InputOrder))
            .ToArray();

        var polygonCells = new List<PolygonCell>();
        foreach (var backgroundCell in backgroundGrid.Cells)
        {
            var cellPolygon = CreateRectangle(backgroundCell);
            if (bodyUnion.Covers(cellPolygon))
            {
                continue;
            }

            var fluidGeometry = cellPolygon.Difference(bodyUnion);
            foreach (var polygon in EnumeratePolygons(fluidGeometry))
            {
                if (polygon.Area <= CoordinateTolerance)
                {
                    continue;
                }

                var cellType = cellPolygon.EqualsTopologically(polygon)
                    ? SolverCellType.Fluid
                    : SolverCellType.CutCell;
                polygonCells.Add(new PolygonCell(backgroundCell.Id, cellType, polygon));
            }
        }

        var orderedCells = polygonCells
            .OrderBy(cell => cell.BackgroundCellId)
            .ThenBy(cell => cell.CellType)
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

                var boundary = ResolveBoundary(start, end, backgroundGrid.Domain, chains, bodyPolygons);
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
            bodies,
            CreateSignature(cells, faces, boundaries, bodies));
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

    private sealed record PolygonCell(int BackgroundCellId, SolverCellType CellType, Polygon Polygon);

    private sealed record FaceAccumulator(int FaceId);

    private sealed record BoundaryDescriptor(string SegmentId, SolverBoundaryType BoundaryType, string? BodyId);

    private sealed class BoundaryBucket(string segmentId, SolverBoundaryType boundaryType, string? bodyId)
    {
        public string SegmentId { get; } = segmentId;

        public SolverBoundaryType BoundaryType { get; } = boundaryType;

        public string? BodyId { get; } = bodyId;

        public List<int> FaceIds { get; } = [];
    }
}
