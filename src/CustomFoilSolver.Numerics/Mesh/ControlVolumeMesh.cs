using System.Globalization;
using CustomFoilSolver.Meshing.Domain;

namespace CustomFoilSolver.Numerics.Mesh;

public sealed class ControlVolumeMesh
{
    private const string GeneratedFarfieldBoundarySegmentId = "__generated_farfield_unclassified__";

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

    public static ControlVolumeMesh FromSolverMesh(
        SolverMesh solverMesh,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solverMesh);
        cancellationToken.ThrowIfCancellationRequested();

        var orderedCells = solverMesh.Cells
            .OrderBy(cell => cell.Id)
            .ToArray();
        var orderedFaces = solverMesh.Faces
            .OrderBy(face => face.Id)
            .ToArray();
        var facesById = orderedFaces.ToDictionary(face => face.Id);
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

        var boundaryZones = new List<BoundaryZone>(orderedBoundaries.Length + 1);
        var faceBoundaryZoneIndices = Enumerable.Repeat(-1, orderedFaces.Length).ToArray();
        for (var zoneIndex = 0; zoneIndex < orderedBoundaries.Length; zoneIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var boundary = orderedBoundaries[zoneIndex];
            var orderedBoundaryFaceIndices = boundary.FaceIds
                .Select(faceId => faceIndexById[faceId])
                .OrderBy(faceIndex => faceIndex)
                .ToArray();

            boundaryZones.Add(new BoundaryZone(
                zoneIndex,
                boundary.SegmentId,
                boundary.BoundaryType,
                boundary.BodyId,
                orderedBoundaryFaceIndices));

            foreach (var faceIndex in orderedBoundaryFaceIndices)
            {
                faceBoundaryZoneIndices[faceIndex] = zoneIndex;
            }
        }

        var unclassifiedBoundaryFaceIndices = orderedFaces
            .Select((face, index) => (Face: face, Index: index))
            .Where(entry => entry.Face.RightCellId is null && faceBoundaryZoneIndices[entry.Index] < 0)
            .Select(entry => entry.Index)
            .ToArray();
        if (unclassifiedBoundaryFaceIndices.Length > 0)
        {
            var generatedZoneIndex = boundaryZones.Count;
            boundaryZones.Add(new BoundaryZone(
                generatedZoneIndex,
                GeneratedFarfieldBoundarySegmentId,
                SolverBoundaryType.Farfield,
                null,
                unclassifiedBoundaryFaceIndices));

            foreach (var faceIndex in unclassifiedBoundaryFaceIndices)
            {
                faceBoundaryZoneIndices[faceIndex] = generatedZoneIndex;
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
            cancellationToken.ThrowIfCancellationRequested();
            var cell = orderedCells[cellIndex];
            originalCellIds[cellIndex] = cell.Id;
            cellTypes[cellIndex] = cell.CellType;
            cellFaceOffsets[cellIndex] = cellFaceIndices.Count;

            foreach (var faceId in cell.FaceIds)
            {
                cellFaceIndices.Add(faceIndexById[faceId]);
            }

            var polygon = SolverCellGeometry.BuildOrderedPolygon(cell, facesById);
            var signedArea = SolverCellGeometry.ComputeSignedArea(polygon);

            if (Math.Abs(signedArea) <= 1.0e-12 || !double.IsFinite(signedArea))
            {
                throw new InvalidOperationException(
                    $"Cell {cell.Id} produced a degenerate area in the control-volume topology. Face ids: {string.Join(",", cell.FaceIds)}. Polygon: {FormatPolygon(polygon)}.");
            }

            cellArea[cellIndex] = Math.Abs(signedArea);
            var centroid = SolverCellGeometry.ComputeCentroid(polygon);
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
            cancellationToken.ThrowIfCancellationRequested();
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
            boundaryZones.ToArray(),
            bodyReferences);
    }

    public ReadOnlySpan<int> GetCellFaces(int cellIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cellIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(cellIndex, CellCount);

        var start = CellFaceOffsets[cellIndex];
        return ((int[])CellFaceIndices).AsSpan(start, CellFaceOffsets[cellIndex + 1] - start);
    }

    public IReadOnlyList<WallSurface> GetWallSurfaces()
    {
        var bodyReferenceById = BodyReferences.ToDictionary(reference => reference.BodyId, StringComparer.Ordinal);

        return BoundaryZones
            .Where(zone => zone.BoundaryType == SolverBoundaryType.Wall && !string.IsNullOrWhiteSpace(zone.BodyId))
            .GroupBy(zone => zone.BodyId!, StringComparer.Ordinal)
            .Select(group =>
            {
                var bodyId = group.Key;
                var faceIndices = group
                    .SelectMany(zone => zone.FaceIndices)
                    .Distinct()
                    .ToArray();
                if (faceIndices.Length == 0)
                {
                    throw new InvalidOperationException($"Wall surface '{bodyId}' did not contain any faces.");
                }

                if (!bodyReferenceById.TryGetValue(bodyId, out var bodyReference))
                {
                    bodyReference = new BodyReference(bodyId, bodyId, int.MaxValue);
                }

                return new WallSurface(
                    bodyReference.BodyId,
                    bodyReference.DisplayName,
                    bodyReference.InputOrder,
                    CreateOrderedWallFaceLoop(faceIndices));
            })
            .OrderBy(surface => surface.InputOrder)
            .ThenBy(surface => surface.BodyId, StringComparer.Ordinal)
            .ToArray();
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

    private static string FormatPolygon(IReadOnlyList<SolverPoint> polygon)
    {
        return string.Join(
            " -> ",
            polygon.Select(point => string.Create(
                CultureInfo.InvariantCulture,
                $"({point.X:G17},{point.Y:G17})")));
    }

    private int[] CreateOrderedWallFaceLoop(IReadOnlyCollection<int> faceIndices)
    {
        if (faceIndices.Count == 1)
        {
            return faceIndices.OrderBy(faceIndex => faceIndex).ToArray();
        }

        var faceEndpoints = faceIndices.ToDictionary(
            faceIndex => faceIndex,
            faceIndex => (
                StartKey: CreatePointKey(FaceStartX[faceIndex], FaceStartY[faceIndex]),
                EndKey: CreatePointKey(FaceEndX[faceIndex], FaceEndY[faceIndex])));
        var nodeToFaces = new Dictionary<string, List<int>>(StringComparer.Ordinal);

        foreach (var faceIndex in faceIndices)
        {
            var endpoints = faceEndpoints[faceIndex];
            AddFace(nodeToFaces, endpoints.StartKey, faceIndex);
            AddFace(nodeToFaces, endpoints.EndKey, faceIndex);
        }

        var startNodeKey = nodeToFaces.Keys
            .OrderBy(key => key, StringComparer.Ordinal)
            .First();
        string? bestSignature = null;
        int[]? bestFaceOrder = null;

        foreach (var startFaceIndex in nodeToFaces[startNodeKey].OrderBy(faceIndex => faceIndex))
        {
            if (!TryTraverseWallLoop(
                    startNodeKey,
                    startFaceIndex,
                    nodeToFaces,
                    faceEndpoints,
                    faceIndices.Count,
                    out var candidateFaceOrder,
                    out var candidateSignature))
            {
                continue;
            }

            if (bestFaceOrder is null || string.CompareOrdinal(candidateSignature, bestSignature) < 0)
            {
                bestFaceOrder = candidateFaceOrder;
                bestSignature = candidateSignature;
            }
        }

        return bestFaceOrder ?? CreateGeometricWallFaceOrder(faceIndices);
    }

    private bool TryTraverseWallLoop(
        string startNodeKey,
        int startFaceIndex,
        IReadOnlyDictionary<string, List<int>> nodeToFaces,
        IReadOnlyDictionary<int, (string StartKey, string EndKey)> faceEndpoints,
        int expectedFaceCount,
        out int[] orderedFaceIndices,
        out string signature)
    {
        var ordered = new List<int>(expectedFaceCount);
        var sampleKeys = new List<string>(expectedFaceCount);
        var visited = new HashSet<int>();
        var currentNodeKey = startNodeKey;
        var currentFaceIndex = startFaceIndex;

        while (true)
        {
            if (!visited.Add(currentFaceIndex))
            {
                orderedFaceIndices = [];
                signature = string.Empty;
                return false;
            }

            ordered.Add(currentFaceIndex);
            sampleKeys.Add(CreatePointKey(FaceCenterX[currentFaceIndex], FaceCenterY[currentFaceIndex]));

            var endpoints = faceEndpoints[currentFaceIndex];
            var nextNodeKey = GetOppositeEndpoint(endpoints, currentNodeKey);

            if (ordered.Count == expectedFaceCount)
            {
                if (!string.Equals(nextNodeKey, startNodeKey, StringComparison.Ordinal))
                {
                    orderedFaceIndices = [];
                    signature = string.Empty;
                    return false;
                }

                orderedFaceIndices = ordered.ToArray();
                signature = string.Join("|", sampleKeys);
                return true;
            }

            var nextFaceIndices = nodeToFaces[nextNodeKey]
                .Where(faceIndex => !visited.Contains(faceIndex))
                .OrderBy(faceIndex => faceIndex)
                .ToArray();
            if (nextFaceIndices.Length == 0)
            {
                orderedFaceIndices = [];
                signature = string.Empty;
                return false;
            }

            currentNodeKey = nextNodeKey;
            currentFaceIndex = nextFaceIndices[0];
        }
    }

    private static string GetOppositeEndpoint((string StartKey, string EndKey) endpoints, string currentNodeKey)
    {
        if (string.Equals(endpoints.StartKey, currentNodeKey, StringComparison.Ordinal))
        {
            return endpoints.EndKey;
        }

        if (string.Equals(endpoints.EndKey, currentNodeKey, StringComparison.Ordinal))
        {
            return endpoints.StartKey;
        }

        throw new InvalidOperationException("Wall-surface traversal encountered a face that did not connect to the current node.");
    }

    private static void AddFace(IDictionary<string, List<int>> nodeToFaces, string nodeKey, int faceIndex)
    {
        if (!nodeToFaces.TryGetValue(nodeKey, out var bucket))
        {
            bucket = [];
            nodeToFaces.Add(nodeKey, bucket);
        }

        bucket.Add(faceIndex);
    }

    private int[] CreateGeometricWallFaceOrder(IReadOnlyCollection<int> faceIndices)
    {
        var centroidX = faceIndices.Average(faceIndex => FaceCenterX[faceIndex]);
        var centroidY = faceIndices.Average(faceIndex => FaceCenterY[faceIndex]);
        var ordered = faceIndices
            .Select(faceIndex => new
            {
                FaceIndex = faceIndex,
                Angle = Math.Atan2(FaceCenterY[faceIndex] - centroidY, FaceCenterX[faceIndex] - centroidX),
                Radius = Math.Sqrt(
                    Math.Pow(FaceCenterX[faceIndex] - centroidX, 2.0)
                    + Math.Pow(FaceCenterY[faceIndex] - centroidY, 2.0)),
                Key = CreatePointKey(FaceCenterX[faceIndex], FaceCenterY[faceIndex]),
            })
            .OrderBy(entry => entry.Angle)
            .ThenBy(entry => entry.Radius)
            .ThenBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => entry.FaceIndex)
            .ToArray();
        var startOffset = Enumerable.Range(0, ordered.Length)
            .OrderBy(index => CreatePointKey(FaceCenterX[ordered[index]], FaceCenterY[ordered[index]]), StringComparer.Ordinal)
            .ThenBy(index => ordered[index])
            .First();
        if (startOffset == 0)
        {
            return ordered;
        }

        var rotated = new int[ordered.Length];
        for (var index = 0; index < ordered.Length; index++)
        {
            rotated[index] = ordered[(index + startOffset) % ordered.Length];
        }

        return rotated;
    }

    private static string CreatePointKey(double x, double y)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{Math.Round(x, 12):G17},{Math.Round(y, 12):G17}");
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

    public sealed record WallSurface(
        string BodyId,
        string DisplayName,
        int InputOrder,
        IReadOnlyList<int> OrderedFaceIndices)
    {
        public string BodyId { get; } = string.IsNullOrWhiteSpace(BodyId)
            ? throw new ArgumentException("Wall surface body id is required.", nameof(BodyId))
            : BodyId;

        public string DisplayName { get; } = string.IsNullOrWhiteSpace(DisplayName)
            ? throw new ArgumentException("Wall surface display name is required.", nameof(DisplayName))
            : DisplayName;

        public int InputOrder { get; } = InputOrder >= 0
            ? InputOrder
            : throw new ArgumentOutOfRangeException(nameof(InputOrder), "Wall surface input order must be zero or greater.");

        public IReadOnlyList<int> OrderedFaceIndices { get; } = OrderedFaceIndices is { Count: > 0 }
            ? OrderedFaceIndices
            : throw new ArgumentException("Wall surface must reference at least one face.", nameof(OrderedFaceIndices));
    }
}
