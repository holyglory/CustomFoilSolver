using System.Globalization;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.Cartesian;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Layers;
using CustomFoilSolver.Meshing.Refinement;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;
using NetTopologySuite.Geometries;
using NetTopologySuite.Triangulate;

namespace CustomFoilSolver.Meshing.BodyFitted;

internal sealed class BodyFittedHybridMesher
{
    private const double CoordinateTolerance = 1.0e-9;
    private static readonly GeometryFactory GeometryFactory = new();

    public SolverMesh Generate(
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizing,
        BoundaryLayerCollarPlan collarPlan,
        WakeStripPlan wakePlan,
        MeshRecipeMetadata recipe,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(surfaces);
        ArgumentNullException.ThrowIfNull(sizing);
        ArgumentNullException.ThrowIfNull(collarPlan);
        ArgumentNullException.ThrowIfNull(wakePlan);
        ArgumentNullException.ThrowIfNull(recipe);

        var domain = new FarfieldDomainBuilder().Build(surfaces, sizing);
        var collarsByBody = collarPlan.Collars.ToDictionary(collar => collar.BodyId, StringComparer.Ordinal);
        var wakesByBody = wakePlan.Strips.ToDictionary(strip => strip.BodyId, StringComparer.Ordinal);

        var bodyGrids = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .Select(chain =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return BuildBodyGrid(chain, sizing, collarsByBody[chain.BodyId], wakesByBody[chain.BodyId]);
            })
            .ToArray();
        var wakeMeshes = bodyGrids
            .Select(BuildWakeStripMesh)
            .ToArray();
        var outerCoreTransitions = wakeMeshes
            .Select(wakeMesh => BuildOuterCoreTransitionMesh(wakeMesh, sizing))
            .ToArray();

        var cellDefinitions = new List<CellDefinition>();
        foreach (var bodyGrid in bodyGrids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            cellDefinitions.AddRange(BuildBoundaryLayerCells(bodyGrid));
        }
        foreach (var wakeMesh in wakeMeshes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            cellDefinitions.AddRange(wakeMesh.Cells);
        }
        foreach (var transition in outerCoreTransitions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            cellDefinitions.AddRange(transition.Cells);
        }

        cellDefinitions.AddRange(BuildOuterCoreCells(domain, bodyGrids, outerCoreTransitions, sizing, cancellationToken));
        return AssembleMesh(bodyGrids, cellDefinitions, domain, recipe);
    }

    private static BodyLayerGrid BuildBodyGrid(
        SectionSurfaceChain chain,
        MeshSizingField sizing,
        BoundaryLayerCollar collar,
        WakeStripRule wake)
    {
        var targetPointCount = ResolveBodyPointCount(chain, sizing);
        var bodyRing = RedistributeClosedLoop(chain, sizing, targetPointCount);
        var offsetDirections = BuildOffsetDirections(bodyRing);
        var appliedDistances = BuildAppliedLayerDistances(collar);
        var baseRingPoints = new SolverPoint[bodyRing.Count];
        for (var index = 0; index < bodyRing.Count; index++)
        {
            baseRingPoints[index] = new SolverPoint(bodyRing[index].X, bodyRing[index].Y);
        }

        var rings = new List<RingDefinition>(appliedDistances.Count + 1)
        {
            new(baseRingPoints, 0.0),
        };
        var minimumResolvedSpacing = Math.Max(
            sizing.WallSpacing.FirstLayerHeight,
            sizing.Surface.SurfaceCellSize * 0.02);
        var previousRing = baseRingPoints;

        foreach (var distance in appliedDistances)
        {
            var offsetPoints = BuildOffsetRing(bodyRing, offsetDirections, distance);
            var isFinalDistance = Math.Abs(distance - appliedDistances[^1]) <= CoordinateTolerance;
            if (!isFinalDistance && !IsRingDistinctEnough(previousRing, offsetPoints, minimumResolvedSpacing))
            {
                continue;
            }

            rings.Add(new RingDefinition(offsetPoints, distance));
            previousRing = offsetPoints;
        }

        var fallbackDistance = Math.Max(appliedDistances[^1], minimumResolvedSpacing);
        if (rings.Count == 1)
        {
            rings.Add(new RingDefinition(BuildOffsetRing(bodyRing, offsetDirections, fallbackDistance), fallbackDistance));
        }
        else if (!IsRingDistinctEnough(rings[^2].Points, rings[^1].Points, minimumResolvedSpacing))
        {
            rings[^1] = new RingDefinition(BuildOffsetRing(bodyRing, offsetDirections, fallbackDistance), fallbackDistance);
        }

        return new BodyLayerGrid(
            chain.BodyId,
            chain.DisplayName,
            chain.InputOrder,
            wake,
            rings);
    }

    private static int ResolveBodyPointCount(SectionSurfaceChain chain, MeshSizingField sizing)
    {
        var target = Math.Max(chain.Loop.Count, sizing.TargetSurfacePointsPerBody);
        return Math.Clamp(target, 72, 720);
    }

    private static IReadOnlyList<SectionPoint> RedistributeClosedLoop(
        SectionSurfaceChain chain,
        MeshSizingField sizing,
        int targetPointCount)
    {
        var uniqueLoop = chain.Loop[^1].Equals(chain.Loop[0])
            ? chain.Loop.Take(chain.Loop.Count - 1).ToArray()
            : chain.Loop.ToArray();
        var segments = chain.Segments.ToArray();
        var cumulativeWeighted = new double[segments.Length + 1];
        for (var index = 0; index < segments.Length; index++)
        {
            cumulativeWeighted[index + 1] = cumulativeWeighted[index] + (segments[index].Length * ResolveSegmentWeight(segments[index], sizing));
        }

        var totalWeightedLength = cumulativeWeighted[^1];
        var redistributed = new SectionPoint[targetPointCount];
        for (var sampleIndex = 0; sampleIndex < targetPointCount; sampleIndex++)
        {
            var targetLength = totalWeightedLength * sampleIndex / targetPointCount;
            var segmentIndex = FindWeightedSegmentIndex(cumulativeWeighted, targetLength);
            var segment = segments[segmentIndex];
            var localWeightedLength = cumulativeWeighted[segmentIndex + 1] - cumulativeWeighted[segmentIndex];
            var localInterpolation = localWeightedLength <= CoordinateTolerance
                ? 0.0
                : (targetLength - cumulativeWeighted[segmentIndex]) / localWeightedLength;
            redistributed[sampleIndex] = new SectionPoint(
                Lerp(segment.Start.X, segment.End.X, localInterpolation),
                Lerp(segment.Start.Y, segment.End.Y, localInterpolation));
        }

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
            return Math.Max(1.0, (sizing.Surface.SurfaceCellSize / sizing.Surface.TrailingEdgeCellSize) * 1.75);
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

    private static IReadOnlyList<double> BuildAppliedLayerDistances(BoundaryLayerCollar collar)
    {
        var distances = new List<double>(collar.LayerCount);
        var growthFactor = collar.GrowthFactor;
        var cumulative = 0.0;
        var step = collar.FirstLayerHeight;
        for (var layerIndex = 0; layerIndex < collar.LayerCount; layerIndex++)
        {
            cumulative += step;
            distances.Add(Math.Min(cumulative, collar.AppliedThickness));
            step *= growthFactor;
        }

        if (distances.Count == 0 || Math.Abs(distances[^1] - collar.AppliedThickness) > CoordinateTolerance)
        {
            distances.Add(collar.AppliedThickness);
        }

        return distances
            .DistinctBy(distance => Math.Round(distance, 12))
            .OrderBy(distance => distance)
            .ToArray();
    }

    private static IReadOnlyList<SolverPoint> BuildOffsetDirections(IReadOnlyList<SectionPoint> baseRing)
    {
        var loopOrientation = Math.Sign(ComputeSignedArea(baseRing));
        var orientationSign = loopOrientation >= 0.0 ? 1.0 : -1.0;
        var directions = new SolverPoint[baseRing.Count];

        for (var index = 0; index < baseRing.Count; index++)
        {
            var previous = baseRing[(index + baseRing.Count - 1) % baseRing.Count];
            var current = baseRing[index];
            var next = baseRing[(index + 1) % baseRing.Count];

            var previousNormal = ComputeOutwardUnitNormal(previous, current, orientationSign);
            var nextNormal = ComputeOutwardUnitNormal(current, next, orientationSign);
            var blendedX = previousNormal.X + nextNormal.X;
            var blendedY = previousNormal.Y + nextNormal.Y;
            var magnitude = Math.Sqrt((blendedX * blendedX) + (blendedY * blendedY));
            if (magnitude <= CoordinateTolerance)
            {
                directions[index] = previousNormal;
                continue;
            }

            directions[index] = new SolverPoint(blendedX / magnitude, blendedY / magnitude);
        }

        return directions;
    }

    private static SolverPoint[] BuildOffsetRing(
        IReadOnlyList<SectionPoint> baseRing,
        IReadOnlyList<SolverPoint> offsetDirections,
        double offsetDistance)
    {
        var offsetLoop = baseRing
            .Select((point, index) => new SolverPoint(
                point.X + (offsetDirections[index].X * offsetDistance),
                point.Y + (offsetDirections[index].Y * offsetDistance)))
            .ToArray();
        if (CreatesValidPolygon(offsetLoop) && Math.Sign(ComputeSignedArea(offsetLoop)) == Math.Sign(ComputeSignedArea(baseRing)))
        {
            return offsetLoop;
        }

        var outerLoop = BuildBufferedOffsetLoop(baseRing, offsetDistance);
        var alignedLoop = AlignLoopToReference(outerLoop, baseRing);
        return RedistributeClosedSolverLoop(alignedLoop, baseRing.Count);
    }

    private static SolverPoint[] BuildOffsetLoop(IReadOnlyList<SolverPoint> baseLoop, double offsetDistance)
    {
        var offsetDirections = BuildOffsetDirections(baseLoop);
        var trialOffset = offsetDistance;
        for (var attempt = 0; attempt < 6; attempt++)
        {
            var offsetLoop = baseLoop
                .Select((point, index) => new SolverPoint(
                    point.X + (offsetDirections[index].X * trialOffset),
                    point.Y + (offsetDirections[index].Y * trialOffset)))
                .ToArray();
            if (CreatesValidPolygon(offsetLoop) && Math.Sign(ComputeSignedArea(offsetLoop)) == Math.Sign(ComputeSignedArea(baseLoop)))
            {
                return offsetLoop;
            }

            trialOffset *= 0.5;
        }

        throw new InvalidOperationException("Failed to generate a valid outer-core transition loop.");
    }

    private static IReadOnlyList<SolverPoint> BuildBufferedOffsetLoop(IReadOnlyList<SectionPoint> baseRing, double offsetDistance)
    {
        var polygon = GeometryFactory.CreatePolygon(ToCoordinates(baseRing, close: true));
        var buffered = polygon.Buffer(offsetDistance);
        var outerLoop = EnumeratePolygons(buffered)
            .OrderByDescending(candidate => Math.Abs(candidate.Area))
            .FirstOrDefault();
        if (outerLoop is null || outerLoop.ExteriorRing.Coordinates.Length < 4)
        {
            throw new InvalidOperationException("Failed to generate a valid body-fitted layer envelope.");
        }

        return outerLoop.ExteriorRing.Coordinates
            .Take(outerLoop.ExteriorRing.Coordinates.Length - 1)
            .Select(point => new SolverPoint(point.X, point.Y))
            .ToArray();
    }

    private static SolverPoint ComputeOutwardUnitNormal(SectionPoint start, SectionPoint end, double orientationSign)
    {
        return ComputeOutwardUnitNormal(
            new SolverPoint(start.X, start.Y),
            new SolverPoint(end.X, end.Y),
            orientationSign);
    }

    private static SolverPoint ComputeOutwardUnitNormal(SolverPoint start, SolverPoint end, double orientationSign)
    {
        var tangentX = end.X - start.X;
        var tangentY = end.Y - start.Y;
        var tangentMagnitude = Math.Sqrt((tangentX * tangentX) + (tangentY * tangentY));
        if (tangentMagnitude <= CoordinateTolerance)
        {
            return new SolverPoint(0.0, 0.0);
        }

        tangentX /= tangentMagnitude;
        tangentY /= tangentMagnitude;

        return orientationSign >= 0.0
            ? new SolverPoint(tangentY, -tangentX)
            : new SolverPoint(-tangentY, tangentX);
    }

    private static IReadOnlyList<SolverPoint> BuildOffsetDirections(IReadOnlyList<SolverPoint> baseLoop)
    {
        var loopOrientation = Math.Sign(ComputeSignedArea(baseLoop));
        var orientationSign = loopOrientation >= 0.0 ? 1.0 : -1.0;
        var directions = new SolverPoint[baseLoop.Count];
        for (var index = 0; index < baseLoop.Count; index++)
        {
            var previous = baseLoop[(index + baseLoop.Count - 1) % baseLoop.Count];
            var current = baseLoop[index];
            var next = baseLoop[(index + 1) % baseLoop.Count];
            var previousNormal = ComputeOutwardUnitNormal(previous, current, orientationSign);
            var nextNormal = ComputeOutwardUnitNormal(current, next, orientationSign);
            directions[index] = Normalize(new SolverPoint(
                previousNormal.X + nextNormal.X,
                previousNormal.Y + nextNormal.Y));
            if (Math.Abs(directions[index].X) <= CoordinateTolerance && Math.Abs(directions[index].Y) <= CoordinateTolerance)
            {
                directions[index] = previousNormal;
            }
        }

        return directions;
    }

    private static SolverPoint Normalize(SolverPoint vector)
    {
        var magnitude = Math.Sqrt((vector.X * vector.X) + (vector.Y * vector.Y));
        if (magnitude <= CoordinateTolerance)
        {
            return new SolverPoint(0.0, 0.0);
        }

        return new SolverPoint(vector.X / magnitude, vector.Y / magnitude);
    }

    private static IReadOnlyList<SolverPoint> AlignLoopToReference(
        IReadOnlyList<SolverPoint> loop,
        IReadOnlyList<SectionPoint> referenceLoop)
    {
        var working = loop.ToArray();
        if (Math.Sign(ComputeSignedArea(working)) != Math.Sign(ComputeSignedArea(referenceLoop)))
        {
            Array.Reverse(working);
        }

        var startIndex = Enumerable.Range(0, working.Length)
            .OrderBy(index => DistanceSquared(working[index].X, working[index].Y, referenceLoop[0].X, referenceLoop[0].Y))
            .First();
        return Enumerable.Range(0, working.Length)
            .Select(index => working[(startIndex + index) % working.Length])
            .ToArray();
    }

    private static IReadOnlyList<SolverPoint> AlignLoopToReference(
        IReadOnlyList<SolverPoint> loop,
        IReadOnlyList<SolverPoint> referenceLoop)
    {
        var working = loop.ToArray();
        if (Math.Sign(ComputeSignedArea(working)) != Math.Sign(ComputeSignedArea(referenceLoop)))
        {
            Array.Reverse(working);
        }

        var startIndex = Enumerable.Range(0, working.Length)
            .OrderBy(index => DistanceSquared(working[index].X, working[index].Y, referenceLoop[0].X, referenceLoop[0].Y))
            .First();
        return Enumerable.Range(0, working.Length)
            .Select(index => working[(startIndex + index) % working.Length])
            .ToArray();
    }

    private static SolverPoint[] RedistributeClosedSolverLoop(IReadOnlyList<SolverPoint> loop, int targetPointCount)
    {
        var cumulativeLength = new double[loop.Count + 1];
        for (var index = 0; index < loop.Count; index++)
        {
            var next = loop[(index + 1) % loop.Count];
            cumulativeLength[index + 1] = cumulativeLength[index] + Math.Sqrt(DistanceSquared(loop[index].X, loop[index].Y, next.X, next.Y));
        }

        var totalLength = cumulativeLength[^1];
        if (totalLength <= CoordinateTolerance)
        {
            return loop.ToArray();
        }

        var redistributed = new SolverPoint[targetPointCount];
        for (var sampleIndex = 0; sampleIndex < targetPointCount; sampleIndex++)
        {
            var targetLength = totalLength * sampleIndex / targetPointCount;
            var segmentIndex = FindWeightedSegmentIndex(cumulativeLength, targetLength);
            var segmentStart = loop[segmentIndex];
            var segmentEnd = loop[(segmentIndex + 1) % loop.Count];
            var segmentLength = cumulativeLength[segmentIndex + 1] - cumulativeLength[segmentIndex];
            var interpolation = segmentLength <= CoordinateTolerance
                ? 0.0
                : (targetLength - cumulativeLength[segmentIndex]) / segmentLength;
            redistributed[sampleIndex] = new SolverPoint(
                Lerp(segmentStart.X, segmentEnd.X, interpolation),
                Lerp(segmentStart.Y, segmentEnd.Y, interpolation));
        }

        return redistributed;
    }

    private static bool CreatesValidPolygon(IReadOnlyList<SolverPoint> loop)
    {
        if (loop.Count < 3)
        {
            return false;
        }

        var polygon = GeometryFactory.CreatePolygon(ToCoordinates(loop, close: true));
        return polygon.IsValid && polygon.Area > CoordinateTolerance;
    }

    private static bool IsRingDistinctEnough(
        IReadOnlyList<SolverPoint> previousRing,
        IReadOnlyList<SolverPoint> candidateRing,
        double minimumSpacing)
    {
        var maximumDisplacement = 0.0;
        for (var index = 0; index < previousRing.Count; index++)
        {
            var displacement = Math.Sqrt(DistanceSquared(
                previousRing[index].X,
                previousRing[index].Y,
                candidateRing[index].X,
                candidateRing[index].Y));
            maximumDisplacement = Math.Max(maximumDisplacement, displacement);
        }

        return maximumDisplacement >= minimumSpacing;
    }

    private static IReadOnlyList<CellDefinition> BuildBoundaryLayerCells(BodyLayerGrid bodyGrid)
    {
        var cells = new List<CellDefinition>();
        for (var layerIndex = 0; layerIndex < bodyGrid.Rings.Count - 1; layerIndex++)
        {
            var inner = bodyGrid.Rings[layerIndex].Points;
            var outer = bodyGrid.Rings[layerIndex + 1].Points;
            for (var pointIndex = 0; pointIndex < inner.Count; pointIndex++)
            {
                var nextIndex = (pointIndex + 1) % inner.Count;
                cells.Add(new CellDefinition(
                    SolverCellType.BoundaryLayer,
                    [
                        inner[pointIndex],
                        inner[nextIndex],
                        outer[nextIndex],
                        outer[pointIndex],
                    ],
                    [
                        layerIndex == 0 ? BoundaryDescriptor.Wall(bodyGrid.BodyId) : null,
                        null,
                        null,
                        null,
                    ]));
            }
        }

        return cells;
    }

    private static WakeStripMesh BuildWakeStripMesh(BodyLayerGrid bodyGrid)
    {
        var outerRing = bodyGrid.Rings[^1].Points;
        var upperStart = outerRing[0];
        var lowerStart = outerRing[^1];
        var startX = Math.Max(Math.Max(upperStart.X, lowerStart.X), bodyGrid.Wake.Origin.X);
        var rampLength = Math.Max(bodyGrid.Wake.StreamwiseCellSize * 3.0, Math.Min(bodyGrid.Wake.Length * 0.18, bodyGrid.Wake.Length));
        var upperTargetY = bodyGrid.Wake.Origin.Y + bodyGrid.Wake.HalfWidth;
        var lowerTargetY = bodyGrid.Wake.Origin.Y - bodyGrid.Wake.HalfWidth;
        var xStations = BuildWakeXStations(startX, bodyGrid.Wake.Length, bodyGrid.Wake.StreamwiseCellSize);
        var rowCount = Math.Clamp(
            (int)Math.Ceiling((upperTargetY - lowerTargetY) / Math.Max(bodyGrid.Wake.CrossStreamCellSize, CoordinateTolerance)),
            8,
            48);
        var stationColumns = new List<SolverPoint[]>(xStations.Count)
        {
            BuildWakeColumn(upperStart, lowerStart, rowCount),
        };
        for (var columnIndex = 1; columnIndex < xStations.Count; columnIndex++)
        {
            var x = xStations[columnIndex];
            var ramp = Math.Clamp((x - startX) / Math.Max(rampLength, CoordinateTolerance), 0.0, 1.0);
            stationColumns.Add(BuildWakeColumn(
                new SolverPoint(x, Lerp(upperStart.Y, upperTargetY, ramp)),
                new SolverPoint(x, Lerp(lowerStart.Y, lowerTargetY, ramp)),
                rowCount));
        }

        var cells = new List<CellDefinition>((stationColumns.Count - 1) * rowCount);
        for (var columnIndex = 0; columnIndex < stationColumns.Count - 1; columnIndex++)
        {
            for (var rowIndex = 0; rowIndex < rowCount; rowIndex++)
            {
                cells.Add(new CellDefinition(
                    SolverCellType.Fluid,
                    [
                        stationColumns[columnIndex][rowIndex],
                        stationColumns[columnIndex + 1][rowIndex],
                        stationColumns[columnIndex + 1][rowIndex + 1],
                        stationColumns[columnIndex][rowIndex + 1],
                    ],
                    [null, null, null, null]));
            }
        }

        var holeLoop = outerRing
            .Concat(stationColumns.Skip(1).Select(column => column[^1]))
            .Concat(stationColumns.Skip(1).Select(column => column[0]).Reverse())
            .ToArray();

        return new WakeStripMesh(bodyGrid.BodyId, holeLoop, cells);
    }

    private static OuterCoreTransitionMesh BuildOuterCoreTransitionMesh(WakeStripMesh wakeMesh, MeshSizingField sizing)
    {
        var transitionOffset = Math.Max(sizing.BaseCellSize * 2.0, sizing.Wake.CrossStreamCellSize * 1.5);
        var outerLoop = BuildOffsetLoop(wakeMesh.HoleLoop, transitionOffset);
        var cells = new List<CellDefinition>(wakeMesh.HoleLoop.Count);
        for (var pointIndex = 0; pointIndex < wakeMesh.HoleLoop.Count; pointIndex++)
        {
            var nextIndex = (pointIndex + 1) % wakeMesh.HoleLoop.Count;
            cells.Add(new CellDefinition(
                SolverCellType.Fluid,
                [
                    wakeMesh.HoleLoop[pointIndex],
                    wakeMesh.HoleLoop[nextIndex],
                    outerLoop[nextIndex],
                    outerLoop[pointIndex],
                ],
                [null, null, null, null]));
        }

        return new OuterCoreTransitionMesh(wakeMesh.BodyId, outerLoop, cells);
    }

    private static IReadOnlyList<double> BuildWakeXStations(double startX, double length, double initialStep)
    {
        var stations = new List<double> { startX };
        var maxX = startX + length;
        var currentX = startX;
        var step = initialStep;
        var maximumStep = initialStep * 8.0;
        while (currentX < maxX - CoordinateTolerance)
        {
            currentX = Math.Min(maxX, currentX + step);
            stations.Add(currentX);
            step = Math.Min(maximumStep, step * 1.025);
        }

        return stations;
    }

    private static SolverPoint[] BuildWakeColumn(SolverPoint upper, SolverPoint lower, int rowCount)
    {
        var points = new SolverPoint[rowCount + 1];
        for (var rowIndex = 0; rowIndex <= rowCount; rowIndex++)
        {
            var interpolation = rowIndex / (double)rowCount;
            points[rowIndex] = new SolverPoint(
                Lerp(upper.X, lower.X, interpolation),
                Lerp(upper.Y, lower.Y, interpolation));
        }

        return points;
    }

    private static IReadOnlyList<CellDefinition> BuildOuterCoreCells(
        FarfieldDomain domain,
        IReadOnlyList<BodyLayerGrid> bodyGrids,
        IReadOnlyList<OuterCoreTransitionMesh> outerCoreTransitions,
        MeshSizingField sizing,
        CancellationToken cancellationToken)
    {
        var corePolygon = CreateOuterCorePolygon(domain, bodyGrids, outerCoreTransitions);
        var triangulationTolerance = Math.Max(
            CoordinateTolerance,
            Math.Min(sizing.BaseCellSize, sizing.Wake.StreamwiseCellSize) * 1.0e-3);
        var builder = new ConformingDelaunayTriangulationBuilder
        {
            Constraints = corePolygon.Boundary,
            Tolerance = triangulationTolerance,
        };
        var sites = CreateOuterCoreSites(domain, outerCoreTransitions, sizing, corePolygon, cancellationToken);
        builder.SetSites(GeometryFactory.CreateMultiPointFromCoords(sites.ToArray()));

        var triangles = builder.GetTriangles(GeometryFactory);
        var cells = new List<CellDefinition>();
        for (var geometryIndex = 0; geometryIndex < triangles.NumGeometries; geometryIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (triangles.GetGeometryN(geometryIndex) is not Polygon polygon)
            {
                continue;
            }

            var trianglePoints = polygon.ExteriorRing.Coordinates
                .Take(polygon.ExteriorRing.Coordinates.Length - 1)
                .Select(coordinate => new SolverPoint(coordinate.X, coordinate.Y))
                .Distinct()
                .ToArray();
            if (trianglePoints.Length != 3 || Math.Abs(ComputeSignedArea(trianglePoints)) <= CoordinateTolerance)
            {
                continue;
            }

            var centroid = polygon.Centroid;
            if (!corePolygon.Covers(centroid))
            {
                continue;
            }

            var edgeBoundaries = new BoundaryDescriptor?[trianglePoints.Length];
            for (var edgeIndex = 0; edgeIndex < trianglePoints.Length; edgeIndex++)
            {
                var start = trianglePoints[edgeIndex];
                var end = trianglePoints[(edgeIndex + 1) % trianglePoints.Length];
                edgeBoundaries[edgeIndex] = TryCreateFarfieldBoundaryDescriptor(start, end, domain);
            }

            cells.Add(new CellDefinition(
                SolverCellType.Fluid,
                trianglePoints,
                edgeBoundaries));
        }

        return AgglomerateOuterCoreCells(cells, sizing);
    }

    private static Polygon CreateOuterCorePolygon(
        FarfieldDomain domain,
        IReadOnlyList<BodyLayerGrid> bodyGrids,
        IReadOnlyList<OuterCoreTransitionMesh> outerCoreTransitions)
    {
        var shell = GeometryFactory.CreateLinearRing(
        [
            new Coordinate(domain.MinX, domain.MinY),
            new Coordinate(domain.MaxX, domain.MinY),
            new Coordinate(domain.MaxX, domain.MaxY),
            new Coordinate(domain.MinX, domain.MaxY),
            new Coordinate(domain.MinX, domain.MinY),
        ]);
        var transitionsByBody = outerCoreTransitions.ToDictionary(mesh => mesh.BodyId, StringComparer.Ordinal);
        var holes = bodyGrids
            .Select(bodyGrid =>
            {
                var holeLoop = transitionsByBody.TryGetValue(bodyGrid.BodyId, out var transition)
                    ? transition.OuterLoop
                    : bodyGrid.Rings[^1].Points;
                return GeometryFactory.CreateLinearRing(ToCoordinates(holeLoop, close: true));
            })
            .ToArray();

        return GeometryFactory.CreatePolygon(shell, holes);
    }

    private static IReadOnlyList<Coordinate> CreateOuterCoreSites(
        FarfieldDomain domain,
        IReadOnlyList<OuterCoreTransitionMesh> outerCoreTransitions,
        MeshSizingField sizing,
        Polygon corePolygon,
        CancellationToken cancellationToken)
    {
        var sites = new List<Coordinate>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var transition in outerCoreTransitions)
        {
            foreach (var point in transition.OuterLoop)
            {
                TryAddSite(sites, seen, corePolygon, point.X, point.Y);
            }

            AddHoleBufferSites(sites, seen, corePolygon, transition.OuterLoop, sizing.BaseCellSize * 1.2);
        }

        var backgroundSpacing = Math.Max(sizing.BaseCellSize * 2.8, sizing.Wake.CrossStreamCellSize * 2.0);
        for (var y = domain.MinY + backgroundSpacing; y < domain.MaxY; y += backgroundSpacing)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rowOffset = (((int)Math.Round((y - domain.MinY) / backgroundSpacing, MidpointRounding.AwayFromZero)) & 1) == 0
                ? 0.0
                : backgroundSpacing * 0.5;
            for (var x = domain.MinX + backgroundSpacing + rowOffset; x < domain.MaxX; x += backgroundSpacing)
            {
                TryAddSite(sites, seen, corePolygon, x, y);
            }
        }

        return sites;
    }

    private static void AddHoleBufferSites(
        ICollection<Coordinate> sites,
        ISet<string> seen,
        Polygon corePolygon,
        IReadOnlyList<SolverPoint> holeLoop,
        double offsetDistance)
    {
        var orientationSign = Math.Sign(ComputeSignedArea(holeLoop));
        for (var index = 0; index < holeLoop.Count; index++)
        {
            var previous = holeLoop[(index + holeLoop.Count - 1) % holeLoop.Count];
            var start = holeLoop[index];
            var end = holeLoop[(index + 1) % holeLoop.Count];

            var vertexDirection = ComputeOutwardUnitNormal(previous, start, orientationSign);
            var nextDirection = ComputeOutwardUnitNormal(start, end, orientationSign);
            var blendedVertexDirection = Normalize(new SolverPoint(
                vertexDirection.X + nextDirection.X,
                vertexDirection.Y + nextDirection.Y));
            TryAddSite(
                sites,
                seen,
                corePolygon,
                start.X + (blendedVertexDirection.X * offsetDistance),
                start.Y + (blendedVertexDirection.Y * offsetDistance));

            var midpoint = new SolverPoint(
                0.5 * (start.X + end.X),
                0.5 * (start.Y + end.Y));
            var midpointDirection = ComputeOutwardUnitNormal(start, end, orientationSign);
            TryAddSite(
                sites,
                seen,
                corePolygon,
                midpoint.X + (midpointDirection.X * offsetDistance),
                midpoint.Y + (midpointDirection.Y * offsetDistance));
        }
    }

    private static void TryAddSite(
        ICollection<Coordinate> sites,
        ISet<string> seen,
        Polygon corePolygon,
        double x,
        double y)
    {
        var key = string.Create(
            CultureInfo.InvariantCulture,
            $"{Math.Round(x, 12):G17},{Math.Round(y, 12):G17}");
        if (!seen.Add(key))
        {
            return;
        }

        var point = GeometryFactory.CreatePoint(new Coordinate(x, y));
        if (!corePolygon.Covers(point))
        {
            return;
        }

        sites.Add(point.Coordinate);
    }

    private static IReadOnlyList<CellDefinition> AgglomerateOuterCoreCells(IReadOnlyList<CellDefinition> cells, MeshSizingField sizing)
    {
        var working = cells.ToList();
        var maximumMergeEdgeLength = Math.Max(sizing.BaseCellSize * 12.0, sizing.Wake.CrossStreamCellSize * 6.0);
        for (var pass = 0; pass < 2; pass++)
        {
            var analyses = working
                .Select(AnalyzeCellDefinition)
                .ToArray();
            var edgeMap = BuildCellEdgeMap(working);
            var consumed = new bool[working.Count];
            var mergedAny = false;
            var next = new List<CellDefinition>(working.Count);

            var candidates = Enumerable.Range(0, working.Count)
                .Where(index => working[index].Points.Count == 3
                    && analyses[index].MaximumEdgeLength <= maximumMergeEdgeLength
                    && (analyses[index].MinimumCornerAngleDegrees < 12.0 || analyses[index].AspectRatio > 30.0))
                .OrderBy(index => analyses[index].MinimumCornerAngleDegrees)
                .ThenByDescending(index => analyses[index].AspectRatio)
                .ToArray();

            foreach (var candidateIndex in candidates)
            {
                if (consumed[candidateIndex])
                {
                    continue;
                }

                var merged = TryMergeCandidate(candidateIndex, working, analyses, edgeMap, consumed, maximumMergeEdgeLength);
                if (merged is null)
                {
                    continue;
                }

                consumed[candidateIndex] = true;
                consumed[merged.RightCellIndex] = true;
                next.Add(merged.MergedCell);
                mergedAny = true;
            }

            for (var cellIndex = 0; cellIndex < working.Count; cellIndex++)
            {
                if (!consumed[cellIndex])
                {
                    next.Add(working[cellIndex]);
                }
            }

            if (!mergedAny)
            {
                return working;
            }

            working = next;
        }

        return working;
    }

    private static MergedCellCandidate? TryMergeCandidate(
        int candidateIndex,
        IReadOnlyList<CellDefinition> cells,
        IReadOnlyList<CellDefinitionAnalysis> analyses,
        IReadOnlyDictionary<string, IReadOnlyList<CellEdgeReference>> edgeMap,
        IReadOnlyList<bool> consumed,
        double maximumMergeEdgeLength)
    {
        var candidate = cells[candidateIndex];
        MergedCellCandidate? best = null;
        for (var edgeIndex = 0; edgeIndex < candidate.Points.Count; edgeIndex++)
        {
            var key = CreateUndirectedKey(candidate.Points[edgeIndex], candidate.Points[(edgeIndex + 1) % candidate.Points.Count]);
            if (!edgeMap.TryGetValue(key, out var references) || references.Count != 2)
            {
                continue;
            }

            var neighborReference = references.Single(reference => reference.CellIndex != candidateIndex);
            if (consumed[neighborReference.CellIndex])
            {
                continue;
            }

            var neighbor = cells[neighborReference.CellIndex];
            if (neighbor.Points.Count != 3)
            {
                continue;
            }
            if (analyses[neighborReference.CellIndex].MaximumEdgeLength > maximumMergeEdgeLength)
            {
                continue;
            }

            var mergedCell = TryBuildMergedCell(candidate, neighbor);
            if (mergedCell is null)
            {
                continue;
            }

            var mergedAnalysis = AnalyzeCellDefinition(mergedCell);
            if (mergedAnalysis.MaximumEdgeLength > maximumMergeEdgeLength)
            {
                continue;
            }
            var baselineAngle = Math.Min(analyses[candidateIndex].MinimumCornerAngleDegrees, analyses[neighborReference.CellIndex].MinimumCornerAngleDegrees);
            if (mergedAnalysis.MinimumCornerAngleDegrees <= baselineAngle + 0.01)
            {
                continue;
            }

            if (best is null
                || mergedAnalysis.MinimumCornerAngleDegrees > best.Analysis.MinimumCornerAngleDegrees
                || (Math.Abs(mergedAnalysis.MinimumCornerAngleDegrees - best.Analysis.MinimumCornerAngleDegrees) <= CoordinateTolerance
                    && mergedAnalysis.AspectRatio < best.Analysis.AspectRatio))
            {
                best = new MergedCellCandidate(neighborReference.CellIndex, mergedCell, mergedAnalysis);
            }
        }

        return best;
    }

    private static CellDefinition? TryBuildMergedCell(CellDefinition left, CellDefinition right)
    {
        var mergedPoints = left.Points
            .Concat(right.Points)
            .Distinct()
            .ToArray();
        if (mergedPoints.Length != 4)
        {
            return null;
        }

        var centroid = new SolverPoint(
            mergedPoints.Average(point => point.X),
            mergedPoints.Average(point => point.Y));
        var orderedPoints = mergedPoints
            .OrderBy(point => Math.Atan2(point.Y - centroid.Y, point.X - centroid.X))
            .ToArray();
        if (!CreatesValidPolygon(orderedPoints))
        {
            return null;
        }

        var boundaryDescriptors = new BoundaryDescriptor?[orderedPoints.Length];
        for (var edgeIndex = 0; edgeIndex < orderedPoints.Length; edgeIndex++)
        {
            var start = orderedPoints[edgeIndex];
            var end = orderedPoints[(edgeIndex + 1) % orderedPoints.Length];
            boundaryDescriptors[edgeIndex] = TryResolveBoundaryDescriptor(left, start, end)
                ?? TryResolveBoundaryDescriptor(right, start, end);
        }

        return new CellDefinition(SolverCellType.Fluid, orderedPoints, boundaryDescriptors);
    }

    private static BoundaryDescriptor? TryResolveBoundaryDescriptor(CellDefinition cell, SolverPoint start, SolverPoint end)
    {
        var edgeKey = CreateUndirectedKey(start, end);
        for (var edgeIndex = 0; edgeIndex < cell.Points.Count; edgeIndex++)
        {
            var cellStart = cell.Points[edgeIndex];
            var cellEnd = cell.Points[(edgeIndex + 1) % cell.Points.Count];
            if (CreateUndirectedKey(cellStart, cellEnd) == edgeKey)
            {
                return cell.EdgeBoundaries[edgeIndex];
            }
        }

        return null;
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<CellEdgeReference>> BuildCellEdgeMap(IReadOnlyList<CellDefinition> cells)
    {
        var map = new Dictionary<string, List<CellEdgeReference>>(StringComparer.Ordinal);
        for (var cellIndex = 0; cellIndex < cells.Count; cellIndex++)
        {
            var cell = cells[cellIndex];
            for (var edgeIndex = 0; edgeIndex < cell.Points.Count; edgeIndex++)
            {
                var key = CreateUndirectedKey(cell.Points[edgeIndex], cell.Points[(edgeIndex + 1) % cell.Points.Count]);
                if (!map.TryGetValue(key, out var references))
                {
                    references = [];
                    map[key] = references;
                }

                references.Add(new CellEdgeReference(cellIndex, edgeIndex));
            }
        }

        return map.ToDictionary(entry => entry.Key, entry => (IReadOnlyList<CellEdgeReference>)entry.Value);
    }

    private static CellDefinitionAnalysis AnalyzeCellDefinition(CellDefinition cell)
    {
        var minX = cell.Points.Min(point => point.X);
        var maxX = cell.Points.Max(point => point.X);
        var minY = cell.Points.Min(point => point.Y);
        var maxY = cell.Points.Max(point => point.Y);
        var width = Math.Max(maxX - minX, CoordinateTolerance);
        var height = Math.Max(maxY - minY, CoordinateTolerance);
        var maximumEdgeLength = Enumerable.Range(0, cell.Points.Count)
            .Select(index =>
            {
                var next = cell.Points[(index + 1) % cell.Points.Count];
                return Math.Sqrt(DistanceSquared(cell.Points[index].X, cell.Points[index].Y, next.X, next.Y));
            })
            .Max();
        var minimumAngle = cell.Points
            .Select((point, index) => MeasureInteriorAngleDegrees(
                cell.Points[(index + cell.Points.Count - 1) % cell.Points.Count],
                point,
                cell.Points[(index + 1) % cell.Points.Count]))
            .Min();
        return new CellDefinitionAnalysis(minimumAngle, Math.Max(width, height) / Math.Min(width, height), maximumEdgeLength);
    }

    private static SolverMesh AssembleMesh(
        IReadOnlyList<BodyLayerGrid> bodyGrids,
        IReadOnlyList<CellDefinition> cellDefinitions,
        FarfieldDomain domain,
        MeshRecipeMetadata recipe)
    {
        var faces = new List<SolverFace>();
        var cells = new List<SolverCell>(cellDefinitions.Count);
        var sharedFaces = new Dictionary<string, int>(StringComparer.Ordinal);
        var boundaryBuckets = new Dictionary<string, BoundaryBucket>(StringComparer.Ordinal);

        foreach (var body in bodyGrids)
        {
            var segmentId = "body-" + body.BodyId;
            boundaryBuckets[segmentId] = new BoundaryBucket(segmentId, SolverBoundaryType.Wall, body.BodyId);
        }

        foreach (var farfieldSegmentId in FarfieldSegmentIds.All)
        {
            boundaryBuckets[farfieldSegmentId] = new BoundaryBucket(farfieldSegmentId, SolverBoundaryType.Farfield, null);
        }

        for (var cellId = 0; cellId < cellDefinitions.Count; cellId++)
        {
            var definition = cellDefinitions[cellId];
            var faceIds = new List<int>(definition.Points.Count);
            for (var edgeIndex = 0; edgeIndex < definition.Points.Count; edgeIndex++)
            {
                var start = definition.Points[edgeIndex];
                var end = definition.Points[(edgeIndex + 1) % definition.Points.Count];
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

                var descriptor = definition.EdgeBoundaries[edgeIndex];
                var boundarySegmentId = descriptor?.SegmentId;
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
            bodyGrids
                .OrderBy(body => body.InputOrder)
                .ThenBy(body => body.BodyId, StringComparer.Ordinal)
                .Select(body => new SolverBodyIdentity(body.BodyId, body.DisplayName, body.InputOrder))
                .ToArray(),
            recipe);
    }

    private static BoundaryDescriptor? TryCreateFarfieldBoundaryDescriptor(
        SolverPoint start,
        SolverPoint end,
        FarfieldDomain domain)
    {
        if (Near(start.X, domain.MinX) && Near(end.X, domain.MinX))
        {
            return BoundaryDescriptor.Farfield(FarfieldSegmentIds.Left);
        }

        if (Near(start.X, domain.MaxX) && Near(end.X, domain.MaxX))
        {
            return BoundaryDescriptor.Farfield(FarfieldSegmentIds.Right);
        }

        if (Near(start.Y, domain.MinY) && Near(end.Y, domain.MinY))
        {
            return BoundaryDescriptor.Farfield(FarfieldSegmentIds.Bottom);
        }

        if (Near(start.Y, domain.MaxY) && Near(end.Y, domain.MaxY))
        {
            return BoundaryDescriptor.Farfield(FarfieldSegmentIds.Top);
        }

        return null;
    }

    private static Coordinate[] ToCoordinates(IReadOnlyList<SolverPoint> points, bool close)
    {
        var coordinates = points
            .Select(point => new Coordinate(point.X, point.Y))
            .ToList();
        if (close)
        {
            coordinates.Add(new Coordinate(points[0].X, points[0].Y));
        }

        return coordinates.ToArray();
    }

    private static Coordinate[] ToCoordinates(IReadOnlyList<SectionPoint> points, bool close)
    {
        var coordinates = points
            .Select(point => new Coordinate(point.X, point.Y))
            .ToList();
        if (close)
        {
            coordinates.Add(new Coordinate(points[0].X, points[0].Y));
        }

        return coordinates.ToArray();
    }

    private static SolverPoint ComputeCentroid(IReadOnlyList<SectionPoint> points)
    {
        var areaAccumulator = 0.0;
        var centroidX = 0.0;
        var centroidY = 0.0;
        for (var index = 0; index < points.Count; index++)
        {
            var next = points[(index + 1) % points.Count];
            var cross = (points[index].X * next.Y) - (next.X * points[index].Y);
            areaAccumulator += cross;
            centroidX += (points[index].X + next.X) * cross;
            centroidY += (points[index].Y + next.Y) * cross;
        }

        if (Math.Abs(areaAccumulator) <= CoordinateTolerance)
        {
            return new SolverPoint(
                points.Average(point => point.X),
                points.Average(point => point.Y));
        }

        var factor = 1.0 / (3.0 * areaAccumulator);
        return new SolverPoint(centroidX * factor, centroidY * factor);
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

    private static double ComputeSignedArea(IReadOnlyList<SectionPoint> points)
    {
        var area = 0.0;
        for (var index = 0; index < points.Count; index++)
        {
            var next = points[(index + 1) % points.Count];
            area += (points[index].X * next.Y) - (next.X * points[index].Y);
        }

        return 0.5 * area;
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

    private static double DistanceSquared(double leftX, double leftY, double rightX, double rightY)
    {
        var deltaX = leftX - rightX;
        var deltaY = leftY - rightY;
        return (deltaX * deltaX) + (deltaY * deltaY);
    }

    private static double MeasureInteriorAngleDegrees(SolverPoint previous, SolverPoint current, SolverPoint next)
    {
        var leftX = previous.X - current.X;
        var leftY = previous.Y - current.Y;
        var rightX = next.X - current.X;
        var rightY = next.Y - current.Y;
        var denominator = Math.Max(
            CoordinateTolerance,
            Math.Sqrt((leftX * leftX) + (leftY * leftY)) * Math.Sqrt((rightX * rightX) + (rightY * rightY)));
        var cosine = Math.Clamp(((leftX * rightX) + (leftY * rightY)) / denominator, -1.0, 1.0);
        return Math.Acos(cosine) * (180.0 / Math.PI);
    }

    private static double Lerp(double start, double end, double interpolation)
    {
        return start + ((end - start) * interpolation);
    }

    private static bool Near(double left, double right)
    {
        return Math.Abs(left - right) <= 1.0e-9 * Math.Max(1.0, Math.Max(Math.Abs(left), Math.Abs(right)));
    }

    private static IEnumerable<Polygon> EnumeratePolygons(NetTopologySuite.Geometries.Geometry geometry)
    {
        if (geometry is Polygon polygon)
        {
            yield return polygon;
            yield break;
        }

        if (geometry is MultiPolygon multiPolygon)
        {
            for (var index = 0; index < multiPolygon.NumGeometries; index++)
            {
                if (multiPolygon.GetGeometryN(index) is Polygon member)
                {
                    yield return member;
                }
            }
        }
    }

    private sealed record RingDefinition(IReadOnlyList<SolverPoint> Points, double OffsetDistance);

    private sealed record BodyLayerGrid(
        string BodyId,
        string DisplayName,
        int InputOrder,
        WakeStripRule Wake,
        IReadOnlyList<RingDefinition> Rings);

    private sealed record WakeStripMesh(
        string BodyId,
        IReadOnlyList<SolverPoint> HoleLoop,
        IReadOnlyList<CellDefinition> Cells);

    private sealed record OuterCoreTransitionMesh(
        string BodyId,
        IReadOnlyList<SolverPoint> OuterLoop,
        IReadOnlyList<CellDefinition> Cells);

    private sealed record CellEdgeReference(int CellIndex, int EdgeIndex);

    private sealed record CellDefinitionAnalysis(double MinimumCornerAngleDegrees, double AspectRatio, double MaximumEdgeLength);

    private sealed record MergedCellCandidate(
        int RightCellIndex,
        CellDefinition MergedCell,
        CellDefinitionAnalysis Analysis);

    private sealed record CellDefinition(
        SolverCellType CellType,
        IReadOnlyList<SolverPoint> Points,
        IReadOnlyList<BoundaryDescriptor?> EdgeBoundaries);

    private sealed record BoundaryDescriptor(string SegmentId, SolverBoundaryType BoundaryType, string? BodyId)
    {
        public static BoundaryDescriptor Wall(string bodyId) => new("body-" + bodyId, SolverBoundaryType.Wall, bodyId);

        public static BoundaryDescriptor Farfield(string segmentId) => new(segmentId, SolverBoundaryType.Farfield, null);
    }

    private sealed class BoundaryBucket(string segmentId, SolverBoundaryType boundaryType, string? bodyId)
    {
        public string SegmentId { get; } = segmentId;

        public SolverBoundaryType BoundaryType { get; } = boundaryType;

        public string? BodyId { get; } = bodyId;

        public List<int> FaceIds { get; } = [];
    }

    private static class FarfieldSegmentIds
    {
        public const string Left = "farfield-left";
        public const string Right = "farfield-right";
        public const string Bottom = "farfield-bottom";
        public const string Top = "farfield-top";

        public static IReadOnlyList<string> All { get; } = [Left, Right, Bottom, Top];
    }
}
