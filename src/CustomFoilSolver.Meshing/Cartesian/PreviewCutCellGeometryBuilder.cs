using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Surface;
using NetTopologySuite.Geometries;
using NtsGeometry = NetTopologySuite.Geometries.Geometry;

namespace CustomFoilSolver.Meshing.Cartesian;

public sealed class PreviewCutCellGeometryBuilder
{
    private const double CoordinateTolerance = 1.0e-9;
    private static readonly GeometryFactory GeometryFactory = new();

    private readonly NtsGeometry bodyUnion;

    public PreviewCutCellGeometryBuilder(SectionSurfaceDiscretization surfaces)
    {
        ArgumentNullException.ThrowIfNull(surfaces);

        var bodyPolygons = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .Select(CreateBodyPolygon)
            .ToArray();
        bodyUnion = bodyPolygons.Length switch
        {
            0 => GeometryFactory.CreateGeometryCollection(),
            1 => bodyPolygons[0],
            _ => GeometryFactory.BuildGeometry(bodyPolygons).Union(),
        };
    }

    public bool TryBuildFluidPolygon(
        CartesianCellBounds bounds,
        out IReadOnlyList<SolverPoint> polygon)
    {
        var square = CreateSquare(bounds);
        var fluid = square.Difference(bodyUnion);
        if (fluid.IsEmpty)
        {
            polygon = [];
            return false;
        }

        var centerPoint = GeometryFactory.CreatePoint(new Coordinate(
            0.5 * (bounds.MinX + bounds.MaxX),
            0.5 * (bounds.MinY + bounds.MaxY)));
        var polygonCandidates = ExtractPolygons(fluid)
            .Where(candidate => candidate.Area > CoordinateTolerance)
            .ToArray();
        if (polygonCandidates.Length == 0)
        {
            polygon = [];
            return false;
        }

        var selected = polygonCandidates.FirstOrDefault(candidate => candidate.Covers(centerPoint))
            ?? polygonCandidates
                .OrderByDescending(candidate => candidate.Area)
                .First();
        var coordinates = selected.ExteriorRing.Coordinates;
        var uniqueCoordinates = coordinates.Length > 1 && coordinates[0].Equals2D(coordinates[^1])
            ? coordinates.Take(coordinates.Length - 1).ToArray()
            : coordinates;
        if (uniqueCoordinates.Length < 3)
        {
            polygon = [];
            return false;
        }

        polygon = uniqueCoordinates
            .Select(coordinate => new SolverPoint(coordinate.X, coordinate.Y))
            .ToArray();
        return true;
    }

    private static Polygon CreateBodyPolygon(SectionSurfaceChain chain)
    {
        var loop = chain.Loop;
        var uniquePoints = loop.Count > 1 && loop[0].Equals(loop[^1])
            ? loop.Take(loop.Count - 1).ToArray()
            : loop.ToArray();
        var coordinates = uniquePoints
            .Select(point => new Coordinate(point.X, point.Y))
            .Append(new Coordinate(uniquePoints[0].X, uniquePoints[0].Y))
            .ToArray();
        return GeometryFactory.CreatePolygon(coordinates);
    }

    private static Polygon CreateSquare(CartesianCellBounds bounds)
    {
        return GeometryFactory.CreatePolygon(
            [
                new Coordinate(bounds.MinX, bounds.MinY),
                new Coordinate(bounds.MaxX, bounds.MinY),
                new Coordinate(bounds.MaxX, bounds.MaxY),
                new Coordinate(bounds.MinX, bounds.MaxY),
                new Coordinate(bounds.MinX, bounds.MinY),
            ]);
    }

    private static IEnumerable<Polygon> ExtractPolygons(NtsGeometry geometry)
    {
        if (geometry is Polygon polygon)
        {
            yield return polygon;
            yield break;
        }

        for (var geometryIndex = 0; geometryIndex < geometry.NumGeometries; geometryIndex++)
        {
            foreach (var polygonPart in ExtractPolygons(geometry.GetGeometryN(geometryIndex)))
            {
                yield return polygonPart;
            }
        }
    }
}
