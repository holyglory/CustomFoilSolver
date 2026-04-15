using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Numerics.Mesh;

namespace CustomFoilSolver.Numerics.Operators;

internal sealed class FiniteVolumeTopology
{
    private FiniteVolumeTopology(
        ControlVolumeMesh mesh,
        IReadOnlyList<Neighbor>[] neighbors,
        IReadOnlyList<BoundaryFace>[] boundaryFaces,
        double[] characteristicLengths)
    {
        Mesh = mesh;
        Neighbors = neighbors;
        BoundaryFaces = boundaryFaces;
        CharacteristicLengths = characteristicLengths;
    }

    public ControlVolumeMesh Mesh { get; }

    public IReadOnlyList<Neighbor>[] Neighbors { get; }

    public IReadOnlyList<BoundaryFace>[] BoundaryFaces { get; }

    public IReadOnlyList<double> CharacteristicLengths { get; }

    public static FiniteVolumeTopology Build(ControlVolumeMesh mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);

        var neighbors = new IReadOnlyList<Neighbor>[mesh.CellCount];
        var boundaryFaces = new IReadOnlyList<BoundaryFace>[mesh.CellCount];
        var characteristicLengths = new double[mesh.CellCount];

        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            var cellNeighbors = new List<Neighbor>();
            var cellBoundaryFaces = new List<BoundaryFace>();
            characteristicLengths[cellIndex] = Math.Max(Math.Sqrt(mesh.CellArea[cellIndex]), 1.0e-9);

            foreach (var faceIndex in mesh.GetCellFaces(cellIndex))
            {
                var leftCellIndex = mesh.FaceLeftCellIndices[faceIndex];
                var rightCellIndex = mesh.FaceRightCellIndices[faceIndex];

                if (rightCellIndex >= 0)
                {
                    var neighborCellIndex = leftCellIndex == cellIndex ? rightCellIndex : leftCellIndex;
                    var deltaX = mesh.CellCenterX[neighborCellIndex] - mesh.CellCenterX[cellIndex];
                    var deltaY = mesh.CellCenterY[neighborCellIndex] - mesh.CellCenterY[cellIndex];
                    var centerDistance = Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY));
                    var normalDistance = Math.Abs((deltaX * mesh.FaceNormalX[faceIndex]) + (deltaY * mesh.FaceNormalY[faceIndex]));
                    cellNeighbors.Add(new Neighbor(
                        neighborCellIndex,
                        faceIndex,
                        deltaX,
                        deltaY,
                        Math.Max(centerDistance, 1.0e-9),
                        Math.Max(normalDistance, 1.0e-9)));
                    continue;
                }

                var zoneIndex = mesh.FaceBoundaryZoneIndices[faceIndex];
                var zone = mesh.BoundaryZones[zoneIndex];
                var boundaryDeltaX = mesh.FaceCenterX[faceIndex] - mesh.CellCenterX[cellIndex];
                var boundaryDeltaY = mesh.FaceCenterY[faceIndex] - mesh.CellCenterY[cellIndex];
                var boundaryDistance = Math.Sqrt((boundaryDeltaX * boundaryDeltaX) + (boundaryDeltaY * boundaryDeltaY));
                var boundaryNormalDistance = Math.Abs(
                    (boundaryDeltaX * mesh.FaceNormalX[faceIndex]) + (boundaryDeltaY * mesh.FaceNormalY[faceIndex]));

                cellBoundaryFaces.Add(new BoundaryFace(
                    faceIndex,
                    zone.ZoneIndex,
                    zone.BoundaryType,
                    boundaryDeltaX,
                    boundaryDeltaY,
                    Math.Max(boundaryDistance, 1.0e-9),
                    Math.Max(boundaryNormalDistance, 1.0e-9)));
            }

            neighbors[cellIndex] = cellNeighbors;
            boundaryFaces[cellIndex] = cellBoundaryFaces;
        }

        return new FiniteVolumeTopology(mesh, neighbors, boundaryFaces, characteristicLengths);
    }

    internal readonly record struct Neighbor(
        int CellIndex,
        int FaceIndex,
        double DeltaX,
        double DeltaY,
        double CenterDistance,
        double NormalDistance);

    internal readonly record struct BoundaryFace(
        int FaceIndex,
        int ZoneIndex,
        SolverBoundaryType BoundaryType,
        double DeltaX,
        double DeltaY,
        double CenterDistance,
        double NormalDistance);
}
