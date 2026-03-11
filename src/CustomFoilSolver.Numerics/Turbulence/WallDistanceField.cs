using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Numerics.Mesh;

namespace CustomFoilSolver.Numerics.Turbulence;

public sealed class WallDistanceField
{
    private WallDistanceField(
        double[] distanceToWall,
        int[] nearestWallZoneIndices,
        string?[] nearestBodyIds)
    {
        DistanceToWall = distanceToWall;
        NearestWallZoneIndices = nearestWallZoneIndices;
        NearestBodyIds = nearestBodyIds;
    }

    public int CellCount => DistanceToWall.Count;

    public IReadOnlyList<double> DistanceToWall { get; }

    public IReadOnlyList<int> NearestWallZoneIndices { get; }

    public IReadOnlyList<string?> NearestBodyIds { get; }

    public double MinimumDistance => DistanceToWall.Min();

    public static WallDistanceField Build(ControlVolumeMesh mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);

        var wallZones = mesh.BoundaryZones
            .Where(zone => zone.BoundaryType == SolverBoundaryType.Wall)
            .ToArray();

        if (wallZones.Length == 0)
        {
            throw new InvalidOperationException("Wall distance requires at least one wall boundary zone.");
        }

        var distanceToWall = new double[mesh.CellCount];
        var nearestWallZoneIndices = new int[mesh.CellCount];
        var nearestBodyIds = new string?[mesh.CellCount];

        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            var minimumDistance = double.MaxValue;
            var nearestZoneIndex = -1;
            string? nearestBodyId = null;

            foreach (var zone in wallZones)
            {
                foreach (var faceIndex in zone.FaceIndices)
                {
                    var distance = DistancePointToSegment(
                        mesh.CellCenterX[cellIndex],
                        mesh.CellCenterY[cellIndex],
                        mesh.FaceStartX[faceIndex],
                        mesh.FaceStartY[faceIndex],
                        mesh.FaceEndX[faceIndex],
                        mesh.FaceEndY[faceIndex]);

                    if (distance < minimumDistance)
                    {
                        minimumDistance = distance;
                        nearestZoneIndex = zone.ZoneIndex;
                        nearestBodyId = zone.BodyId;
                    }
                }
            }

            if (!double.IsFinite(minimumDistance) || minimumDistance <= 0.0 || nearestZoneIndex < 0)
            {
                throw new InvalidOperationException($"Failed to compute a positive wall distance for cell {cellIndex}.");
            }

            distanceToWall[cellIndex] = minimumDistance;
            nearestWallZoneIndices[cellIndex] = nearestZoneIndex;
            nearestBodyIds[cellIndex] = nearestBodyId;
        }

        return new WallDistanceField(distanceToWall, nearestWallZoneIndices, nearestBodyIds);
    }

    private static double DistancePointToSegment(
        double pointX,
        double pointY,
        double startX,
        double startY,
        double endX,
        double endY)
    {
        var segmentX = endX - startX;
        var segmentY = endY - startY;
        var segmentLengthSquared = (segmentX * segmentX) + (segmentY * segmentY);
        if (segmentLengthSquared <= 0.0)
        {
            return Math.Sqrt(((pointX - startX) * (pointX - startX)) + ((pointY - startY) * (pointY - startY)));
        }

        var projection = (((pointX - startX) * segmentX) + ((pointY - startY) * segmentY)) / segmentLengthSquared;
        var clampedProjection = Math.Clamp(projection, 0.0, 1.0);
        var closestX = startX + (clampedProjection * segmentX);
        var closestY = startY + (clampedProjection * segmentY);
        var dx = pointX - closestX;
        var dy = pointY - closestY;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }
}
