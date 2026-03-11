using CustomFoilSolver.Meshing.Domain;

namespace CustomFoilSolver.Numerics.Mesh;

public sealed class ControlVolumeMesh
{
    private ControlVolumeMesh(
        int[] originalCellIds,
        SolverCellType[] cellTypes,
        int[] cellFaceOffsets,
        int[] cellFaceIndices,
        double[] cellCenterX,
        double[] cellCenterY,
        double[] cellArea,
        int[] originalFaceIds,
        int[] faceLeftCellIndices,
        int[] faceRightCellIndices,
        int[] faceBoundaryZoneIndices,
        double[] faceStartX,
        double[] faceStartY,
        double[] faceEndX,
        double[] faceEndY,
        double[] faceCenterX,
        double[] faceCenterY,
        double[] faceNormalX,
        double[] faceNormalY,
        double[] faceLength,
        BoundaryZone[] boundaryZones,
        BodyReference[] bodyReferences)
    {
        OriginalCellIds = originalCellIds;
        CellTypes = cellTypes;
        CellFaceOffsets = cellFaceOffsets;
        CellFaceIndices = cellFaceIndices;
        CellCenterX = cellCenterX;
        CellCenterY = cellCenterY;
        CellArea = cellArea;
        OriginalFaceIds = originalFaceIds;
        FaceLeftCellIndices = faceLeftCellIndices;
        FaceRightCellIndices = faceRightCellIndices;
        FaceBoundaryZoneIndices = faceBoundaryZoneIndices;
        FaceStartX = faceStartX;
        FaceStartY = faceStartY;
        FaceEndX = faceEndX;
        FaceEndY = faceEndY;
        FaceCenterX = faceCenterX;
        FaceCenterY = faceCenterY;
        FaceNormalX = faceNormalX;
        FaceNormalY = faceNormalY;
        FaceLength = faceLength;
        BoundaryZones = boundaryZones;
        BodyReferences = bodyReferences;
    }

    public int CellCount => OriginalCellIds.Count;

    public int FaceCount => OriginalFaceIds.Count;

    public int BoundaryZoneCount => BoundaryZones.Count;

    public IReadOnlyList<int> OriginalCellIds { get; }

    public IReadOnlyList<SolverCellType> CellTypes { get; }

    public IReadOnlyList<int> CellFaceOffsets { get; }

    public IReadOnlyList<int> CellFaceIndices { get; }

    public IReadOnlyList<double> CellCenterX { get; }

    public IReadOnlyList<double> CellCenterY { get; }

    public IReadOnlyList<double> CellArea { get; }

    public IReadOnlyList<int> OriginalFaceIds { get; }

    public IReadOnlyList<int> FaceLeftCellIndices { get; }

    public IReadOnlyList<int> FaceRightCellIndices { get; }

    public IReadOnlyList<int> FaceBoundaryZoneIndices { get; }

    public IReadOnlyList<double> FaceStartX { get; }

    public IReadOnlyList<double> FaceStartY { get; }

    public IReadOnlyList<double> FaceEndX { get; }

    public IReadOnlyList<double> FaceEndY { get; }

    public IReadOnlyList<double> FaceCenterX { get; }

    public IReadOnlyList<double> FaceCenterY { get; }

    public IReadOnlyList<double> FaceNormalX { get; }

    public IReadOnlyList<double> FaceNormalY { get; }

    public IReadOnlyList<double> FaceLength { get; }

    public IReadOnlyList<BoundaryZone> BoundaryZones { get; }

    public IReadOnlyList<BodyReference> BodyReferences { get; }

    public static ControlVolumeMesh FromSolverMesh(SolverMesh solverMesh)
    {
        ArgumentNullException.ThrowIfNull(solverMesh);

        var orderedCells = solverMesh.Cells
            .OrderBy(cell => cell.Id)
            .ToArray();
        var orderedFaces = solverMesh.Faces
            .OrderBy(face => face.Id)
            .ToArray();
        var cellIndexById = orderedCells
            .Select((cell, index) => (cell.Id, index))
            .ToDictionary(entry => entry.Id, entry => entry.index);
        var faceIndexById = orderedFaces
            .Select((face, index) => (face.Id, index))
            .ToDictionary(entry => entry.Id, entry => entry.index);

        EnsureDenseIds(orderedCells.Select(cell => cell.Id), "Cell");
        EnsureDenseIds(orderedFaces.Select(face => face.Id), "Face");

        var orderedBoundaries = solverMesh.Boundaries
            .OrderBy(boundary => boundary.FaceIds.Min(faceId => faceIndexById[faceId]))
            .ThenBy(boundary => boundary.SegmentId, StringComparer.Ordinal)
            .ToArray();
        var bodyReferences = solverMesh.BodyIdentities
            .OrderBy(body => body.InputOrder)
            .ThenBy(body => body.BodyId, StringComparer.Ordinal)
            .Select(body => new BodyReference(body.BodyId, body.DisplayName, body.InputOrder))
            .ToArray();

        var boundaryZones = new BoundaryZone[orderedBoundaries.Length];
        var faceBoundaryZoneIndices = Enumerable.Repeat(-1, orderedFaces.Length).ToArray();
        for (var zoneIndex = 0; zoneIndex < orderedBoundaries.Length; zoneIndex++)
        {
            var boundary = orderedBoundaries[zoneIndex];
            var orderedBoundaryFaceIndices = boundary.FaceIds
                .Select(faceId => faceIndexById[faceId])
                .OrderBy(faceIndex => faceIndex)
                .ToArray();

            boundaryZones[zoneIndex] = new BoundaryZone(
                zoneIndex,
                boundary.SegmentId,
                boundary.BoundaryType,
                boundary.BodyId,
                orderedBoundaryFaceIndices);

            foreach (var faceIndex in orderedBoundaryFaceIndices)
            {
                faceBoundaryZoneIndices[faceIndex] = zoneIndex;
            }
        }

        var cellFaceOffsets = new int[orderedCells.Length + 1];
        var cellFaceIndices = new List<int>(orderedCells.Sum(cell => cell.FaceIds.Count));
        var cellCenterX = new double[orderedCells.Length];
        var cellCenterY = new double[orderedCells.Length];
        var cellArea = new double[orderedCells.Length];
        var cellTypes = new SolverCellType[orderedCells.Length];
        var originalCellIds = new int[orderedCells.Length];

        for (var cellIndex = 0; cellIndex < orderedCells.Length; cellIndex++)
        {
            var cell = orderedCells[cellIndex];
            originalCellIds[cellIndex] = cell.Id;
            cellTypes[cellIndex] = cell.CellType;
            cellFaceOffsets[cellIndex] = cellFaceIndices.Count;

            foreach (var faceId in cell.FaceIds)
            {
                cellFaceIndices.Add(faceIndexById[faceId]);
            }

            var polygon = BuildCellPolygon(cell, orderedFaces);
            var signedArea = ComputeSignedArea(polygon);
            if (Math.Abs(signedArea) <= 1.0e-12 || !double.IsFinite(signedArea))
            {
                throw new InvalidOperationException($"Cell {cell.Id} produced a degenerate area in the control-volume topology.");
            }

            cellArea[cellIndex] = Math.Abs(signedArea);
            var centroid = ComputeCentroid(polygon, signedArea);
            cellCenterX[cellIndex] = centroid.X;
            cellCenterY[cellIndex] = centroid.Y;
        }

        cellFaceOffsets[^1] = cellFaceIndices.Count;

        var originalFaceIds = new int[orderedFaces.Length];
        var faceLeftCellIndices = new int[orderedFaces.Length];
        var faceRightCellIndices = new int[orderedFaces.Length];
        var faceStartX = new double[orderedFaces.Length];
        var faceStartY = new double[orderedFaces.Length];
        var faceEndX = new double[orderedFaces.Length];
        var faceEndY = new double[orderedFaces.Length];
        var faceCenterX = new double[orderedFaces.Length];
        var faceCenterY = new double[orderedFaces.Length];
        var faceNormalX = new double[orderedFaces.Length];
        var faceNormalY = new double[orderedFaces.Length];
        var faceLength = new double[orderedFaces.Length];

        for (var faceIndex = 0; faceIndex < orderedFaces.Length; faceIndex++)
        {
            var face = orderedFaces[faceIndex];
            originalFaceIds[faceIndex] = face.Id;
            faceLeftCellIndices[faceIndex] = cellIndexById[face.LeftCellId];
            faceRightCellIndices[faceIndex] = face.RightCellId is int rightCellId
                ? cellIndexById[rightCellId]
                : -1;
            faceStartX[faceIndex] = face.Start.X;
            faceStartY[faceIndex] = face.Start.Y;
            faceEndX[faceIndex] = face.End.X;
            faceEndY[faceIndex] = face.End.Y;
            faceCenterX[faceIndex] = 0.5 * (face.Start.X + face.End.X);
            faceCenterY[faceIndex] = 0.5 * (face.Start.Y + face.End.Y);

            var dx = face.End.X - face.Start.X;
            var dy = face.End.Y - face.Start.Y;
            var length = Math.Sqrt((dx * dx) + (dy * dy));
            if (length <= 0.0 || !double.IsFinite(length))
            {
                throw new InvalidOperationException($"Face {face.Id} has invalid geometric length.");
            }

            faceLength[faceIndex] = length;

            var normalX = dy / length;
            var normalY = -dx / length;
            var referenceX = faceRightCellIndices[faceIndex] >= 0
                ? cellCenterX[faceRightCellIndices[faceIndex]] - cellCenterX[faceLeftCellIndices[faceIndex]]
                : faceCenterX[faceIndex] - cellCenterX[faceLeftCellIndices[faceIndex]];
            var referenceY = faceRightCellIndices[faceIndex] >= 0
                ? cellCenterY[faceRightCellIndices[faceIndex]] - cellCenterY[faceLeftCellIndices[faceIndex]]
                : faceCenterY[faceIndex] - cellCenterY[faceLeftCellIndices[faceIndex]];

            if ((normalX * referenceX) + (normalY * referenceY) < 0.0)
            {
                normalX = -normalX;
                normalY = -normalY;
            }

            faceNormalX[faceIndex] = normalX;
            faceNormalY[faceIndex] = normalY;
        }

        return new ControlVolumeMesh(
            originalCellIds,
            cellTypes,
            cellFaceOffsets,
            cellFaceIndices.ToArray(),
            cellCenterX,
            cellCenterY,
            cellArea,
            originalFaceIds,
            faceLeftCellIndices,
            faceRightCellIndices,
            faceBoundaryZoneIndices,
            faceStartX,
            faceStartY,
            faceEndX,
            faceEndY,
            faceCenterX,
            faceCenterY,
            faceNormalX,
            faceNormalY,
            faceLength,
            boundaryZones,
            bodyReferences);
    }

    public ReadOnlySpan<int> GetCellFaces(int cellIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cellIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(cellIndex, CellCount);

        var start = CellFaceOffsets[cellIndex];
        return ((int[])CellFaceIndices).AsSpan(start, CellFaceOffsets[cellIndex + 1] - start);
    }

    private static void EnsureDenseIds(IEnumerable<int> ids, string label)
    {
        var orderedIds = ids.OrderBy(id => id).ToArray();
        for (var index = 0; index < orderedIds.Length; index++)
        {
            if (orderedIds[index] != index)
            {
                throw new InvalidOperationException($"{label} ids must be dense and zero-based before converting to ControlVolumeMesh.");
            }
        }
    }

    private static SolverPoint[] BuildCellPolygon(SolverCell cell, IReadOnlyList<SolverFace> orderedFaces)
    {
        var polygon = new SolverPoint[cell.FaceIds.Count];
        for (var index = 0; index < cell.FaceIds.Count; index++)
        {
            var face = orderedFaces[cell.FaceIds[index]];
            polygon[index] = face.LeftCellId == cell.Id
                ? face.Start
                : face.End;
        }

        return polygon;
    }

    private static double ComputeSignedArea(IReadOnlyList<SolverPoint> polygon)
    {
        var twiceArea = 0.0;
        for (var index = 0; index < polygon.Count; index++)
        {
            var current = polygon[index];
            var next = polygon[(index + 1) % polygon.Count];
            twiceArea += (current.X * next.Y) - (next.X * current.Y);
        }

        return 0.5 * twiceArea;
    }

    private static SolverPoint ComputeCentroid(IReadOnlyList<SolverPoint> polygon, double signedArea)
    {
        var scale = 1.0 / (6.0 * signedArea);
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

        return new SolverPoint(centroidX * scale, centroidY * scale);
    }

    public sealed record BoundaryZone(
        int ZoneIndex,
        string SegmentId,
        SolverBoundaryType BoundaryType,
        string? BodyId,
        IReadOnlyList<int> FaceIndices)
    {
        public int ZoneIndex { get; } = ZoneIndex >= 0
            ? ZoneIndex
            : throw new ArgumentOutOfRangeException(nameof(ZoneIndex), "Boundary zone index must be zero or greater.");

        public string SegmentId { get; } = string.IsNullOrWhiteSpace(SegmentId)
            ? throw new ArgumentException("Boundary zone segment id is required.", nameof(SegmentId))
            : SegmentId;

        public SolverBoundaryType BoundaryType { get; } = Enum.IsDefined(BoundaryType)
            ? BoundaryType
            : throw new ArgumentOutOfRangeException(nameof(BoundaryType), "Boundary zone type must be a known enum value.");

        public IReadOnlyList<int> FaceIndices { get; } = FaceIndices is { Count: > 0 }
            ? FaceIndices
            : throw new ArgumentException("Boundary zone must reference at least one face.", nameof(FaceIndices));
    }

    public sealed record BodyReference(string BodyId, string DisplayName, int InputOrder)
    {
        public string BodyId { get; } = string.IsNullOrWhiteSpace(BodyId)
            ? throw new ArgumentException("Body id is required.", nameof(BodyId))
            : BodyId;

        public string DisplayName { get; } = string.IsNullOrWhiteSpace(DisplayName)
            ? throw new ArgumentException("Body display name is required.", nameof(DisplayName))
            : DisplayName;

        public int InputOrder { get; } = InputOrder >= 0
            ? InputOrder
            : throw new ArgumentOutOfRangeException(nameof(InputOrder), "Body input order must be zero or greater.");
    }
}
