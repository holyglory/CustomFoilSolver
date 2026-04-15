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
    private const double AgglomerationCornerAngleThresholdDegrees = 7.5;
    private const double AgglomerationFillRatioThreshold = 0.35;
    private const double AgglomerationAspectRatioThreshold = 18.0;
    private const double WallAgglomerationCornerAngleThresholdDegrees = 5.5;
    private const double WallAgglomerationFillRatioThreshold = 0.18;
    private const double WallAgglomerationAspectRatioThreshold = 8.0;
    private const int MaximumWallAgglomeratedBackgroundCellCount = 2;
    private const double MaximumWallAgglomeratedAspectRatio = 5.5;
    private const double MaximumWallAgglomeratedSpanGrowthFactor = 1.28;
    private const double PreClipRefinementCornerAngleThresholdDegrees = 8.0;
    private const double PreClipRefinementFillRatioThreshold = 0.14;
    private static readonly GeometryFactory GeometryFactory = new();

    public CutCellClipResult Clip(
        CartesianBackgroundGrid backgroundGrid,
        SectionSurfaceDiscretization surfaces,
        CancellationToken cancellationToken = default,
        IProgress<CutCellClipProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(backgroundGrid);
        ArgumentNullException.ThrowIfNull(surfaces);

        cancellationToken.ThrowIfCancellationRequested();
        ReportProgress(progress, 0.05, "Building the foil clipping context.");
        var clippingContext = BuildClippingContext(surfaces);
        cancellationToken.ThrowIfCancellationRequested();
        ReportProgress(progress, 0.18, "Creating polygon cells from the Cartesian background grid.");
        var polygonCells = CreatePolygonCells(backgroundGrid, clippingContext);
        ReportProgress(
            progress,
            0.26,
            string.Create(CultureInfo.InvariantCulture, $"Created {polygonCells.Count} polygon cells before agglomeration."),
            polygonCells.Count);
        cancellationToken.ThrowIfCancellationRequested();
        ReportProgress(progress, 0.34, "Agglomerating poor-quality cut cells before face extraction.", polygonCells.Count);
        var agglomeratedCells = AgglomeratePoorQualityCutCells(polygonCells, cancellationToken, progress);
        var orderedCells = agglomeratedCells
            .OrderBy(cell => cell.PrimaryBackgroundCellId)
            .ThenBy(cell => cell.CellType)
            .ThenBy(cell => cell.DeterministicKey, StringComparer.Ordinal)
            .ThenBy(cell => cell.Polygon.Centroid.X)
            .ThenBy(cell => cell.Polygon.Centroid.Y)
            .ToArray();
        ReportProgress(progress, 0.44, string.Create(
            CultureInfo.InvariantCulture,
            $"Extracting faces and cells from {orderedCells.Length} clipped polygons."), orderedCells.Length);

        var edgeCollection = CollectPolygonEdges(
            orderedCells,
            backgroundGrid.Domain,
            clippingContext.Chains,
            clippingContext.BodyPolygons,
            cancellationToken,
            progress);
        var faceBuild = BuildFacesFromPolygonEdges(edgeCollection, orderedCells);
        var faces = faceBuild.Faces;
        var cells = faceBuild.Cells;
        var boundaryBuckets = faceBuild.BoundaryBuckets;

        cancellationToken.ThrowIfCancellationRequested();
        ReportProgress(progress, 0.90, "Repairing orphan wall faces on clipped cut cells.", orderedCells.Length);
        RepairOrphanCutCellWallFaces(cells, faces, boundaryBuckets);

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
        ReportProgress(progress, 0.97, "Finalizing clipped boundaries and deterministic mesh signature.", cells.Count);

        return new CutCellClipResult(
            cells,
            faces,
            boundaries,
            clippingContext.Bodies,
            CreateSignature(cells, faces, boundaries, clippingContext.Bodies));
    }

    private static void ReportProgress(
        IProgress<CutCellClipProgress>? progress,
        double fractionComplete,
        string message,
        int? currentCellCount = null)
    {
        progress?.Report(new CutCellClipProgress(fractionComplete, message, currentCellCount));
    }

    private static IReadOnlyList<PolygonEdgeRecord> CollectPolygonEdges(
        IReadOnlyList<PolygonCell> orderedCells,
        FarfieldDomain domain,
        IReadOnlyList<SectionSurfaceChain> chains,
        IReadOnlyDictionary<string, Polygon> bodyPolygons,
        CancellationToken cancellationToken,
        IProgress<CutCellClipProgress>? progress)
    {
        var edges = new List<PolygonEdgeRecord>(orderedCells.Count * 6);
        for (var cellId = 0; cellId < orderedCells.Count; cellId++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (cellId == 0 || cellId == orderedCells.Count - 1 || cellId % 256 == 0)
            {
                var fraction = 0.44 + (0.34 * ((cellId + 1.0) / Math.Max(orderedCells.Count, 1)));
                ReportProgress(
                    progress,
                    fraction,
                    string.Create(CultureInfo.InvariantCulture, $"Tracing clipped polygon {cellId + 1} of {orderedCells.Count}."),
                    orderedCells.Count);
            }

            var polygonCell = orderedCells[cellId];
            var coordinates = polygonCell.Polygon.ExteriorRing.Coordinates;
            for (var edgeIndex = 0; edgeIndex < coordinates.Length - 1; edgeIndex++)
            {
                var start = new SolverPoint(coordinates[edgeIndex].X, coordinates[edgeIndex].Y);
                var end = new SolverPoint(coordinates[edgeIndex + 1].X, coordinates[edgeIndex + 1].Y);
                edges.Add(new PolygonEdgeRecord(
                    cellId,
                    edgeIndex,
                    start,
                    end,
                    ResolveBoundary(start, end, domain, chains, bodyPolygons)));
            }
        }

        return edges;
    }

    private static FaceBuildResult BuildFacesFromPolygonEdges(
        IReadOnlyList<PolygonEdgeRecord> edges,
        IReadOnlyList<PolygonCell> orderedCells)
    {
        var faces = new List<SolverFace>(edges.Count);
        var boundaryBuckets = new Dictionary<string, BoundaryBucket>(StringComparer.Ordinal);
        var cellFaceIds = Enumerable.Range(0, orderedCells.Count)
            .Select(_ => new SortedDictionary<int, List<int>>())
            .ToArray();

        foreach (var boundaryEdge in edges.Where(edge => edge.Boundary is not null && !IsAxisAligned(edge.Start, edge.End)))
        {
            var faceId = faces.Count;
            var boundary = boundaryEdge.Boundary!;
            faces.Add(new SolverFace(
                faceId,
                boundaryEdge.Start,
                boundaryEdge.End,
                boundaryEdge.CellId,
                null,
                boundary.SegmentId));
            AddCellFaceIds(cellFaceIds[boundaryEdge.CellId], boundaryEdge.EdgeIndex, [faceId]);
            if (!boundaryBuckets.TryGetValue(boundary.SegmentId, out var bucket))
            {
                bucket = new BoundaryBucket(boundary.SegmentId, boundary.BoundaryType, boundary.BodyId);
                boundaryBuckets.Add(boundary.SegmentId, bucket);
            }

            bucket.FaceIds.Add(faceId);
        }

        var interiorBuckets = edges
            .Where(edge => IsAxisAligned(edge.Start, edge.End))
            .GroupBy(CreateInteriorBucketKey, StringComparer.Ordinal);

        foreach (var bucket in interiorBuckets)
        {
            var records = bucket.ToArray();
            var axisValues = records
                .SelectMany(record => new[] { GetAxisStart(record), GetAxisEnd(record) })
                .Distinct()
                .Order()
                .ToArray();
            for (var index = 0; index < axisValues.Length - 1; index++)
            {
                var segmentStart = axisValues[index];
                var segmentEnd = axisValues[index + 1];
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
                var boundary = covering
                    .Select(record => record.Boundary)
                    .FirstOrDefault(candidate => candidate is not null);
                var leftCellId = uniqueCellIds[0];
                var rightCellId = uniqueCellIds.Length > 1
                    ? uniqueCellIds[^1]
                    : (int?)null;
                var faceId = faces.Count;
                faces.Add(new SolverFace(faceId, start, end, leftCellId, rightCellId, uniqueCellIds.Length > 1 ? null : boundary?.SegmentId));

                foreach (var coveringEdge in covering)
                {
                    AddCellFaceIds(cellFaceIds[coveringEdge.CellId], coveringEdge.EdgeIndex, [faceId]);
                }

                if (uniqueCellIds.Length == 1 && boundary is not null)
                {
                    if (!boundaryBuckets.TryGetValue(boundary.SegmentId, out var bucketBoundary))
                    {
                        bucketBoundary = new BoundaryBucket(boundary.SegmentId, boundary.BoundaryType, boundary.BodyId);
                        boundaryBuckets.Add(boundary.SegmentId, bucketBoundary);
                    }

                    bucketBoundary.FaceIds.Add(faceId);
                }
            }
        }

        var cells = orderedCells
            .Select((cell, cellIndex) => new SolverCell(
                cellIndex,
                cellFaceIds[cellIndex]
                    .OrderBy(entry => entry.Key)
                    .SelectMany(entry => entry.Value)
                    .ToArray(),
                cell.CellType))
            .ToArray();

        return new FaceBuildResult(faces, cells, boundaryBuckets);
    }

    private static void AddCellFaceIds(
        IDictionary<int, List<int>> faceMap,
        int edgeIndex,
        IReadOnlyList<int> faceIds)
    {
        if (!faceMap.TryGetValue(edgeIndex, out var existing))
        {
            existing = [];
            faceMap.Add(edgeIndex, existing);
        }

        foreach (var faceId in faceIds)
        {
            if (!existing.Contains(faceId))
            {
                existing.Add(faceId);
            }
        }
    }

    private static string CreateInteriorBucketKey(PolygonEdgeRecord edge)
    {
        if (IsVertical(edge.Start, edge.End))
        {
            return string.Create(CultureInfo.InvariantCulture, $"V:{Math.Round(edge.Start.X, 12):G17}");
        }

        return string.Create(CultureInfo.InvariantCulture, $"H:{Math.Round(edge.Start.Y, 12):G17}");
    }

    private static double GetAxisStart(PolygonEdgeRecord edge)
    {
        return IsVertical(edge.Start, edge.End)
            ? Math.Min(edge.Start.Y, edge.End.Y)
            : Math.Min(edge.Start.X, edge.End.X);
    }

    private static double GetAxisEnd(PolygonEdgeRecord edge)
    {
        return IsVertical(edge.Start, edge.End)
            ? Math.Max(edge.Start.Y, edge.End.Y)
            : Math.Max(edge.Start.X, edge.End.X);
    }

    private static bool CoversAtomicSegment(
        PolygonEdgeRecord edge,
        double segmentStart,
        double segmentEnd)
    {
        var edgeStart = GetAxisStart(edge);
        var edgeEnd = GetAxisEnd(edge);
        return edgeStart <= segmentStart + CoordinateTolerance
            && edgeEnd >= segmentEnd - CoordinateTolerance;
    }

    private static (SolverPoint Start, SolverPoint End) CreateAtomicSegment(
        string bucketKey,
        double segmentStart,
        double segmentEnd)
    {
        if (bucketKey.StartsWith("V:", StringComparison.Ordinal))
        {
            var x = double.Parse(bucketKey["V:".Length..], CultureInfo.InvariantCulture);
            return (new SolverPoint(x, segmentStart), new SolverPoint(x, segmentEnd));
        }

        var y = double.Parse(bucketKey["H:".Length..], CultureInfo.InvariantCulture);
        return (new SolverPoint(segmentStart, y), new SolverPoint(segmentEnd, y));
    }

    private static bool IsAxisAligned(SolverPoint start, SolverPoint end)
    {
        return IsVertical(start, end) || IsHorizontal(start, end);
    }

    private static void RepairOrphanCutCellWallFaces(
        IReadOnlyList<SolverCell> cells,
        IList<SolverFace> faces,
        IDictionary<string, BoundaryBucket> boundaryBuckets)
    {
        foreach (var cell in cells.Where(cell => cell.CellType == SolverCellType.CutCell))
        {
            var cellFaces = cell.FaceIds
                .Select(faceId => faces[faceId])
                .ToArray();
            var orphanFaces = cellFaces
                .Where(face => face.RightCellId is null && string.IsNullOrWhiteSpace(face.BoundarySegmentId))
                .ToArray();
            if (orphanFaces.Length == 0)
            {
                continue;
            }

            var wallBodyIds = cellFaces
                .Where(face => face.RightCellId is null
                    && face.BoundarySegmentId is not null
                    && face.BoundarySegmentId.StartsWith("body-", StringComparison.Ordinal))
                .Select(face => face.BoundarySegmentId!["body-".Length..])
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (wallBodyIds.Length != 1)
            {
                continue;
            }

            var bodyId = wallBodyIds[0];
            var segmentId = $"body-{bodyId}";
            if (!boundaryBuckets.TryGetValue(segmentId, out var bucket))
            {
                bucket = new BoundaryBucket(segmentId, SolverBoundaryType.Wall, bodyId);
                boundaryBuckets.Add(segmentId, bucket);
            }

            foreach (var orphanFace in orphanFaces)
            {
                faces[orphanFace.Id] = new SolverFace(
                    orphanFace.Id,
                    orphanFace.Start,
                    orphanFace.End,
                    orphanFace.LeftCellId,
                    orphanFace.RightCellId,
                    segmentId);
                if (!bucket.FaceIds.Contains(orphanFace.Id))
                {
                    bucket.FaceIds.Add(orphanFace.Id);
                }
            }
        }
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

    public IReadOnlyList<int> CollectBodyIntersectingOversizeCandidateIds(
        CartesianBackgroundGrid backgroundGrid,
        SectionSurfaceDiscretization surfaces,
        double targetMaximumWidth,
        double targetMaximumHeight,
        double maximumComparableSizeRatio)
    {
        ArgumentNullException.ThrowIfNull(backgroundGrid);
        ArgumentNullException.ThrowIfNull(surfaces);

        var clippingContext = BuildClippingContext(surfaces);
        var backgroundCellsById = backgroundGrid.Cells.ToDictionary(cell => cell.Id);
        var widthThreshold = Math.Max(CoordinateTolerance, targetMaximumWidth * maximumComparableSizeRatio);
        var heightThreshold = Math.Max(CoordinateTolerance, targetMaximumHeight * maximumComparableSizeRatio);

        return CreatePolygonCells(backgroundGrid, clippingContext)
            .Where(cell => cell.CellType == SolverCellType.CutCell)
            .Where(cell =>
            {
                var backgroundCell = backgroundCellsById[cell.PrimaryBackgroundCellId];
                var width = backgroundCell.MaxX - backgroundCell.MinX;
                var height = backgroundCell.MaxY - backgroundCell.MinY;
                return width > widthThreshold || height > heightThreshold;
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

                var normalizedPolygon = NormalizePolygon(polygon);
                var cellType = cellPolygon.EqualsTopologically(normalizedPolygon)
                    ? SolverCellType.Fluid
                    : SolverCellType.CutCell;
                polygonCells.Add(new PolygonCell(
                    [backgroundCell.Id],
                    cellType,
                    normalizedPolygon,
                    cellType == SolverCellType.CutCell
                        && TouchesAnyBodyBoundary(normalizedPolygon, clippingContext.BodyPolygons)));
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

    private static IReadOnlyList<PolygonCell> AgglomeratePoorQualityCutCells(
        IReadOnlyList<PolygonCell> polygonCells,
        CancellationToken cancellationToken,
        IProgress<CutCellClipProgress>? progress)
    {
        var workingCells = polygonCells
            .Select(cell => new PolygonCell([cell.PrimaryBackgroundCellId], cell.CellType, cell.Polygon, cell.TouchesWall))
            .ToList();
        var madeProgress = true;
        var passCount = 0;

        while (madeProgress)
        {
            cancellationToken.ThrowIfCancellationRequested();
            passCount += 1;
            madeProgress = false;
            if (passCount == 1 || passCount % 16 == 0)
            {
                ReportProgress(
                    progress,
                    0.38,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"Agglomeration pass {passCount}: evaluating {workingCells.Count} clipped cells."),
                    workingCells.Count);
            }

            var sharedEdges = BuildSharedEdgeMap(workingCells);
            for (var cellIndex = 0; cellIndex < workingCells.Count; cellIndex++)
            {
                if (cellIndex % 256 == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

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
                if (passCount == 1 || passCount % 8 == 0)
                {
                    ReportProgress(
                        progress,
                        0.41,
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"Agglomeration pass {passCount}: working set reduced to {workingCells.Count} clipped cells."),
                        workingCells.Count);
                }
                break;
            }
        }

        ReportProgress(
            progress,
            0.43,
            string.Create(
                CultureInfo.InvariantCulture,
                $"Agglomeration finished with {workingCells.Count} clipped cells after {passCount} passes."),
            workingCells.Count);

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
        if (cell.CellType != SolverCellType.CutCell)
        {
            return false;
        }

        var analysis = AnalyzePolygon(cell.Polygon);
        if (cell.TouchesWall)
        {
            return analysis.MinimumCornerAngleDegrees <= WallAgglomerationCornerAngleThresholdDegrees
                || analysis.BoundingBoxFillRatio <= WallAgglomerationFillRatioThreshold
                || analysis.BoundingBoxAspectRatio >= WallAgglomerationAspectRatioThreshold;
        }

        return analysis.MinimumCornerAngleDegrees <= AgglomerationCornerAngleThresholdDegrees
            || analysis.BoundingBoxFillRatio <= AgglomerationFillRatioThreshold
            || analysis.BoundingBoxAspectRatio >= AgglomerationAspectRatioThreshold;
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
                    ? CreateAgglomerationCandidate(
                        NeighborCellIndex: neighborReference.CellIndex,
                        SharedEdgeLength: targetReference.Length,
                        MergedPolygon: polygon,
                        Analysis: AnalyzePolygon(polygon),
                        NeighborCellType: neighborCell.CellType)
                    : null;
            })
            .Where(candidate => candidate is not null)
            .Cast<AgglomerationCandidate>()
            .Where(candidate => CanAgglomerateCandidate(
                targetCell,
                workingCells[candidate.NeighborCellIndex],
                candidate))
            .OrderByDescending(candidate => ComputeAgglomerationScore(candidate.Analysis))
            .ThenByDescending(candidate => candidate.SharedEdgeLength)
            .ThenBy(candidate => candidate.NeighborCellType)
            .ThenBy(candidate => workingCells[candidate.NeighborCellIndex].DeterministicKey, StringComparer.Ordinal)
            .ToArray();

        var selected = candidateMerges
            .FirstOrDefault(candidate => ImprovesAgglomerationQuality(targetAnalysis, candidate.Analysis));
        if (selected is null && targetAnalysis.BoundingBoxFillRatio < 0.45)
        {
            selected = candidateMerges
                .FirstOrDefault(candidate =>
                    candidate.Analysis.BoundingBoxFillRatio > targetAnalysis.BoundingBoxFillRatio + 1.0e-9
                    && candidate.Analysis.MinimumCornerAngleDegrees >= targetAnalysis.MinimumCornerAngleDegrees - 0.5
                    && candidate.Analysis.BoundingBoxAspectRatio <= targetAnalysis.BoundingBoxAspectRatio * 1.2);
        }

        if (selected is null && targetAnalysis.BoundingBoxAspectRatio > AgglomerationAspectRatioThreshold)
        {
            selected = candidateMerges
                .FirstOrDefault(candidate =>
                    candidate.Analysis.BoundingBoxAspectRatio < targetAnalysis.BoundingBoxAspectRatio * 0.92
                    && candidate.Analysis.MinimumCornerAngleDegrees >= targetAnalysis.MinimumCornerAngleDegrees - 0.75);
        }

        if (selected is null && targetAnalysis.MinimumCornerAngleDegrees <= AgglomerationCornerAngleThresholdDegrees)
        {
            selected = candidateMerges
                .FirstOrDefault(candidate =>
                    candidate.Analysis.MinimumCornerAngleDegrees >= targetAnalysis.MinimumCornerAngleDegrees - 0.25
                    && candidate.Analysis.BoundingBoxFillRatio >= targetAnalysis.BoundingBoxFillRatio - 0.05);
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
            selected.MergedPolygon,
            targetCell.TouchesWall || neighborCell.TouchesWall);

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

    private static AgglomerationCandidate CreateAgglomerationCandidate(
        int NeighborCellIndex,
        double SharedEdgeLength,
        Polygon MergedPolygon,
        PolygonAnalysis Analysis,
        SolverCellType NeighborCellType)
    {
        var normalizedPolygon = NormalizePolygon(MergedPolygon);
        return new AgglomerationCandidate(
            NeighborCellIndex,
            SharedEdgeLength,
            normalizedPolygon,
            AnalyzePolygon(normalizedPolygon),
            NeighborCellType);
    }

    private static bool CanAgglomerateCandidate(
        PolygonCell targetCell,
        PolygonCell neighborCell,
        AgglomerationCandidate candidate)
    {
        if (!targetCell.TouchesWall && !neighborCell.TouchesWall)
        {
            return true;
        }

        var mergedBackgroundCellCount = targetCell.BackgroundCellIds
            .Concat(neighborCell.BackgroundCellIds)
            .Distinct()
            .Count();
        if (mergedBackgroundCellCount > MaximumWallAgglomeratedBackgroundCellCount)
        {
            return false;
        }

        if (candidate.Analysis.BoundingBoxAspectRatio > MaximumWallAgglomeratedAspectRatio)
        {
            return false;
        }

        var targetAnalysis = AnalyzePolygon(targetCell.Polygon);
        var neighborAnalysis = AnalyzePolygon(neighborCell.Polygon);
        var mergedSpan = MeasureBoundingBoxSpan(candidate.MergedPolygon);
        var targetSpan = MeasureBoundingBoxSpan(targetCell.Polygon);
        var neighborSpan = MeasureBoundingBoxSpan(neighborCell.Polygon);
        var allowedWidth = Math.Max(targetSpan.Width, neighborSpan.Width) * MaximumWallAgglomeratedSpanGrowthFactor;
        var allowedHeight = Math.Max(targetSpan.Height, neighborSpan.Height) * MaximumWallAgglomeratedSpanGrowthFactor;
        if (mergedSpan.Width > allowedWidth || mergedSpan.Height > allowedHeight)
        {
            return false;
        }

        var significantlyImprovesWallGeometry =
            (targetAnalysis.MinimumCornerAngleDegrees <= WallAgglomerationCornerAngleThresholdDegrees
                && candidate.Analysis.MinimumCornerAngleDegrees >= targetAnalysis.MinimumCornerAngleDegrees + 0.60
                && candidate.Analysis.BoundingBoxAspectRatio <= Math.Max(targetAnalysis.BoundingBoxAspectRatio, neighborAnalysis.BoundingBoxAspectRatio) * 1.05)
            || candidate.Analysis.MinimumCornerAngleDegrees >= Math.Max(targetAnalysis.MinimumCornerAngleDegrees, neighborAnalysis.MinimumCornerAngleDegrees) + 1.25
            || candidate.Analysis.BoundingBoxFillRatio >= Math.Max(targetAnalysis.BoundingBoxFillRatio, neighborAnalysis.BoundingBoxFillRatio) + 0.08
            || candidate.Analysis.BoundingBoxAspectRatio <= Math.Min(targetAnalysis.BoundingBoxAspectRatio, neighborAnalysis.BoundingBoxAspectRatio) * 0.82;

        return significantlyImprovesWallGeometry;
    }

    private static Polygon NormalizePolygon(Polygon polygon)
    {
        var coordinates = polygon.ExteriorRing.Coordinates;
        var uniqueCoordinates = coordinates.Length > 1 && coordinates[0].Equals2D(coordinates[^1])
            ? coordinates.Take(coordinates.Length - 1).ToList()
            : coordinates.ToList();
        if (uniqueCoordinates.Count < 4)
        {
            return polygon;
        }

        var minX = uniqueCoordinates.Min(coordinate => coordinate.X);
        var maxX = uniqueCoordinates.Max(coordinate => coordinate.X);
        var minY = uniqueCoordinates.Min(coordinate => coordinate.Y);
        var maxY = uniqueCoordinates.Max(coordinate => coordinate.Y);
        var localScale = Math.Max(
            CoordinateTolerance * 100.0,
            Math.Min(maxX - minX, maxY - minY) * 0.35);
        var removed = false;

        for (var iteration = 0; iteration < uniqueCoordinates.Count; iteration++)
        {
            var removedThisPass = false;
            for (var index = 0; index < uniqueCoordinates.Count; index++)
            {
                if (uniqueCoordinates.Count < 4)
                {
                    break;
                }

                var previous = uniqueCoordinates[(index + uniqueCoordinates.Count - 1) % uniqueCoordinates.Count];
                var current = uniqueCoordinates[index];
                var next = uniqueCoordinates[(index + 1) % uniqueCoordinates.Count];
                var leftLength = Distance(previous, current);
                var rightLength = Distance(current, next);
                var angle = MeasureInteriorAngleDegrees(previous, current, next);
                var tinyCusp = Math.Min(leftLength, rightLength) <= localScale
                    && angle <= 8.0;
                var tinyCollinearSegment = Math.Max(leftLength, rightLength) <= localScale * 0.35
                    || angle >= 179.5;
                if (!tinyCusp && !tinyCollinearSegment)
                {
                    continue;
                }

                uniqueCoordinates.RemoveAt(index);
                removed = true;
                removedThisPass = true;
                break;
            }

            if (!removedThisPass)
            {
                break;
            }
        }

        if (!removed || uniqueCoordinates.Count < 3)
        {
            return polygon;
        }

        var normalized = GeometryFactory.CreatePolygon(
            uniqueCoordinates
                .Append(uniqueCoordinates[0])
                .ToArray());
        if (!normalized.IsValid || normalized.Area <= CoordinateTolerance)
        {
            return polygon;
        }

        return normalized;
    }

    private static bool TouchesAnyBodyBoundary(
        Polygon polygon,
        IReadOnlyDictionary<string, Polygon> bodyPolygons)
    {
        foreach (var bodyPolygon in bodyPolygons.Values)
        {
            if (polygon.Boundary.Distance(bodyPolygon.Boundary) <= CoordinateTolerance * 20.0)
            {
                return true;
            }
        }

        return false;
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
        var line = GeometryFactory.CreateLineString(
            [
                new Coordinate(start.X, start.Y),
                new Coordinate(end.X, end.Y),
            ]);
        var segmentLength = Distance(start, end);
        foreach (var chain in chains)
        {
            var polygon = bodyPolygons[chain.BodyId];
            var wallTolerance = Math.Max(CoordinateTolerance * 10.0, segmentLength * 0.25);
            var endpointTolerance = Math.Max(CoordinateTolerance * 10.0, segmentLength * 2.0);
            var startDistance = polygon.Boundary.Distance(GeometryFactory.CreatePoint(new Coordinate(start.X, start.Y)));
            var endDistance = polygon.Boundary.Distance(GeometryFactory.CreatePoint(new Coordinate(end.X, end.Y)));
            if (polygon.Boundary.Distance(GeometryFactory.CreatePoint(midPoint)) <= wallTolerance
                || polygon.Boundary.Distance(line) <= wallTolerance
                || (startDistance <= endpointTolerance && endDistance <= endpointTolerance))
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
            Math.Abs(polygon.Area) / boundingBoxArea,
            Math.Max(maxX - minX, maxY - minY) / Math.Max(CoordinateTolerance, Math.Min(maxX - minX, maxY - minY)));
    }

    private static bool ImprovesAgglomerationQuality(PolygonAnalysis baseline, PolygonAnalysis candidate)
    {
        var improvesAngle = candidate.MinimumCornerAngleDegrees > baseline.MinimumCornerAngleDegrees + 1.0e-9
            && candidate.BoundingBoxAspectRatio <= baseline.BoundingBoxAspectRatio * 1.1;
        var improvesFill = candidate.BoundingBoxFillRatio > baseline.BoundingBoxFillRatio + 0.03
            && candidate.MinimumCornerAngleDegrees >= baseline.MinimumCornerAngleDegrees - 0.5;
        var improvesAspect = candidate.BoundingBoxAspectRatio < baseline.BoundingBoxAspectRatio * 0.92
            && candidate.MinimumCornerAngleDegrees >= baseline.MinimumCornerAngleDegrees - 0.75;
        return improvesAngle || improvesFill || improvesAspect;
    }

    private static double ComputeAgglomerationScore(PolygonAnalysis analysis)
    {
        return (analysis.MinimumCornerAngleDegrees * 8.0)
            + (analysis.BoundingBoxFillRatio * 40.0)
            - Math.Min(analysis.BoundingBoxAspectRatio, 250.0);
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

    private static double Distance(Coordinate start, Coordinate end)
    {
        return Magnitude(end.X - start.X, end.Y - start.Y);
    }

    private static double Distance(SolverPoint start, SolverPoint end)
    {
        return Magnitude(end.X - start.X, end.Y - start.Y);
    }

    private static BoundingBoxSpan MeasureBoundingBoxSpan(Polygon polygon)
    {
        var envelope = polygon.EnvelopeInternal;
        return new BoundingBoxSpan(
            envelope.MaxX - envelope.MinX,
            envelope.MaxY - envelope.MinY);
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
        Polygon Polygon,
        bool TouchesWall)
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
        double BoundingBoxFillRatio,
        double BoundingBoxAspectRatio);

    private sealed record BoundingBoxSpan(double Width, double Height);

    private sealed record AgglomerationCandidate(
        int NeighborCellIndex,
        double SharedEdgeLength,
        Polygon MergedPolygon,
        PolygonAnalysis Analysis,
        SolverCellType NeighborCellType);

    private sealed record BoundaryDescriptor(string SegmentId, SolverBoundaryType BoundaryType, string? BodyId);

    private sealed record PolygonEdgeRecord(
        int CellId,
        int EdgeIndex,
        SolverPoint Start,
        SolverPoint End,
        BoundaryDescriptor? Boundary);

    private sealed record FaceBuildResult(
        List<SolverFace> Faces,
        IReadOnlyList<SolverCell> Cells,
        Dictionary<string, BoundaryBucket> BoundaryBuckets);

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
