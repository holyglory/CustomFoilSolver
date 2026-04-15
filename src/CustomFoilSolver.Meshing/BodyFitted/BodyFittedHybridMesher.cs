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
using NetTopologySuite.Index.Strtree;
using NetTopologySuite.Triangulate;

namespace CustomFoilSolver.Meshing.BodyFitted;

internal enum BodyFittedOuterCoreMode
{
    ConstrainedAnnulus,
    ConformingCoverage,
}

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
        BodyFittedOuterCoreMode outerCoreMode = BodyFittedOuterCoreMode.ConstrainedAnnulus,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(surfaces);
        ArgumentNullException.ThrowIfNull(sizing);
        ArgumentNullException.ThrowIfNull(collarPlan);
        ArgumentNullException.ThrowIfNull(wakePlan);
        ArgumentNullException.ThrowIfNull(recipe);

        var domain = new FarfieldDomainBuilder().Build(surfaces, sizing, wakePlan);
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
        var wakeMeshes = outerCoreMode == BodyFittedOuterCoreMode.ConformingCoverage
            ? bodyGrids.Select(BuildLegacyWakeStripMesh).ToArray()
            : bodyGrids.Select(BuildWakeStripMesh).ToArray();
        var outerCoreTransitions = outerCoreMode == BodyFittedOuterCoreMode.ConformingCoverage
            ? wakeMeshes.Select(wakeMesh => BuildLegacyOuterCoreTransitionMesh(wakeMesh, sizing)).ToArray()
            : wakeMeshes.Select(wakeMesh => BuildOuterCoreTransitionMesh(wakeMesh, sizing, domain)).ToArray();

        var cellDefinitions = new List<CellDefinition>();
        foreach (var bodyGrid in bodyGrids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            cellDefinitions.AddRange(AgglomerateBoundaryLayerCells(BuildBoundaryLayerCells(bodyGrid), sizing));
        }
        foreach (var wakeMesh in wakeMeshes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            cellDefinitions.AddRange(wakeMesh.Cells);
        }
        var transitionAndCoreCells = new List<CellDefinition>();
        foreach (var transition in outerCoreTransitions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            transitionAndCoreCells.AddRange(transition.Cells);
        }

        transitionAndCoreCells.AddRange(BuildOuterCoreCells(domain, bodyGrids, outerCoreTransitions, sizing, outerCoreMode, cancellationToken));
        var conformedTransitionAndCoreCells = EnsureConformingBoundaryInterfaces(
            outerCoreMode == BodyFittedOuterCoreMode.ConformingCoverage
                ? transitionAndCoreCells
                : RepairFluidOrthogonality(transitionAndCoreCells, sizing),
            BuildOuterCoreBoundaryChains(domain, outerCoreTransitions, sizing));
        var finalizedTransitionAndCoreCells = outerCoreMode == BodyFittedOuterCoreMode.ConformingCoverage
            ? conformedTransitionAndCoreCells
            : RepairFluidOrthogonality(
                AgglomerateOuterCoreCells(conformedTransitionAndCoreCells, sizing),
                sizing);
        cellDefinitions.AddRange(finalizedTransitionAndCoreCells);
        return AssembleMesh(bodyGrids, cellDefinitions, domain, recipe);
    }

    private static BodyLayerGrid BuildBodyGrid(
        SectionSurfaceChain chain,
        MeshSizingField sizing,
        BoundaryLayerCollar collar,
        WakeStripRule wake)
    {
        var targetPointCount = ResolveBodyPointCount(chain, sizing);
        var bodyRing = RestoreCollapsedBodySpanResolution(
            CoarsenBoundaryLayerCollapseSpans(
                CoarsenTrailingEdgeShoulderBand(
                    RedistributeClosedLoop(chain, sizing, targetPointCount),
                    sizing),
                sizing,
                collar),
            sizing);
        var (upperWakeShoulderIndex, lowerWakeShoulderIndex) = ResolveWakeShoulderIndices(bodyRing, sizing);
        var offsetDirections = BuildOffsetDirections(bodyRing, upperWakeShoulderIndex, lowerWakeShoulderIndex);
        var appliedDistances = BuildAppliedLayerDistances(collar);
        var openBodyRing = ExtractWakeOpenCurve(bodyRing, upperWakeShoulderIndex, lowerWakeShoulderIndex);
        var baseRingPoints = new SolverPoint[openBodyRing.Count];
        for (var index = 0; index < openBodyRing.Count; index++)
        {
            baseRingPoints[index] = new SolverPoint(openBodyRing[index].X, openBodyRing[index].Y);
        }

        var rawRings = new List<RingDefinition>(appliedDistances.Count + 1)
        {
            new(
                baseRingPoints,
                0.0,
                [baseRingPoints[0], baseRingPoints[^1]],
                baseRingPoints[0],
                baseRingPoints[^1]),
        };
        var minimumResolvedSpacing = Math.Max(
            sizing.WallSpacing.FirstLayerHeight,
            sizing.Surface.SurfaceCellSize * 0.02);
        var previousRing = baseRingPoints;

        foreach (var distance in appliedDistances)
        {
            var offsetPoints = ExtractWakeOpenCurve(
                BuildOffsetRing(bodyRing, offsetDirections, distance),
                upperWakeShoulderIndex,
                lowerWakeShoulderIndex);
            var isFinalDistance = Math.Abs(distance - appliedDistances[^1]) <= CoordinateTolerance;
            if (!isFinalDistance && !IsRingDistinctEnough(previousRing, offsetPoints, minimumResolvedSpacing))
            {
                continue;
            }

            rawRings.Add(new RingDefinition(
                offsetPoints,
                distance,
                [offsetPoints[0], offsetPoints[^1]],
                offsetPoints[0],
                offsetPoints[^1]));
            previousRing = offsetPoints;
        }

        var fallbackDistance = Math.Max(appliedDistances[^1], minimumResolvedSpacing);
        if (rawRings.Count == 1)
        {
            var fallbackRing = ExtractWakeOpenCurve(
                BuildOffsetRing(bodyRing, offsetDirections, fallbackDistance),
                upperWakeShoulderIndex,
                lowerWakeShoulderIndex);
            rawRings.Add(new RingDefinition(
                fallbackRing,
                fallbackDistance,
                [fallbackRing[0], fallbackRing[^1]],
                fallbackRing[0],
                fallbackRing[^1]));
        }
        else if (!IsRingDistinctEnough(rawRings[^2].Points, rawRings[^1].Points, minimumResolvedSpacing))
        {
            var fallbackRing = ExtractWakeOpenCurve(
                BuildOffsetRing(bodyRing, offsetDirections, fallbackDistance),
                upperWakeShoulderIndex,
                lowerWakeShoulderIndex);
            rawRings[^1] = new RingDefinition(
                fallbackRing,
                fallbackDistance,
                [fallbackRing[0], fallbackRing[^1]],
                fallbackRing[0],
                fallbackRing[^1]);
        }

        var wakeBaseX = ResolveWakeBaseX(rawRings, wake);
        var wakeConnectorLength = ResolveWakeConnectorLength(rawRings, sizing, wake);
        var rings = BuildWakeConnectedRings(rawRings, wake, wakeBaseX, wakeConnectorLength, minimumResolvedSpacing);

        var provisionalGrid = new BodyLayerGrid(
            chain.BodyId,
            chain.DisplayName,
            chain.InputOrder,
            wake,
            rings,
            0,
            baseRingPoints.Length - 1,
            []);
        return provisionalGrid with
        {
            SurfaceSpans = BuildBoundaryLayerSurfaceSpans(provisionalGrid),
        };
    }

    private static (int UpperIndex, int LowerIndex) ResolveWakeShoulderIndices(
        IReadOnlyList<SectionPoint> bodyRing,
        MeshSizingField sizing)
    {
        var minimumArcDistance = Math.Max(
            sizing.Surface.TrailingEdgeCellSize * 2.0,
            sizing.Wake.CrossStreamCellSize * 0.75);
        var targetChordwiseSetback = Math.Max(
            0.06,
            Math.Max(
                sizing.Surface.TrailingEdgeCellSize * 8.0,
                Math.Max(
                    sizing.Wake.CrossStreamCellSize * 2.0,
                    sizing.Surface.TrailingEdgeRadius * 1.25)));
        var minimumShoulderGap = Math.Max(
            sizing.Surface.TrailingEdgeCellSize,
            Math.Max(
                sizing.WallSpacing.FirstLayerHeight * 64.0,
                sizing.Wake.CrossStreamCellSize * 0.25));
        var trailingEdgeX = bodyRing.Max(point => point.X);
        var shoulderXLimit = trailingEdgeX - targetChordwiseSetback;

        var upperIndex = 0;
        var traversedDistance = 0.0;
        while (upperIndex < bodyRing.Count - 2)
        {
            traversedDistance += Math.Sqrt(DistanceSquared(
                bodyRing[upperIndex].X,
                bodyRing[upperIndex].Y,
                bodyRing[upperIndex + 1].X,
                bodyRing[upperIndex + 1].Y));
            upperIndex++;

            if (traversedDistance >= minimumArcDistance
                && bodyRing[upperIndex].X <= shoulderXLimit + CoordinateTolerance)
            {
                break;
            }
        }

        var lowerIndex = bodyRing.Count - 1;
        traversedDistance = 0.0;
        while (lowerIndex > upperIndex + 1)
        {
            traversedDistance += Math.Sqrt(DistanceSquared(
                bodyRing[lowerIndex].X,
                bodyRing[lowerIndex].Y,
                bodyRing[lowerIndex - 1].X,
                bodyRing[lowerIndex - 1].Y));
            lowerIndex--;

            if (traversedDistance >= minimumArcDistance
                && bodyRing[lowerIndex].X <= shoulderXLimit + CoordinateTolerance)
            {
                break;
            }
        }

        while (lowerIndex > upperIndex + 1
            && Math.Sqrt(DistanceSquared(
                bodyRing[upperIndex].X,
                bodyRing[upperIndex].Y,
                bodyRing[lowerIndex].X,
                bodyRing[lowerIndex].Y)) < minimumShoulderGap)
        {
            if (upperIndex < bodyRing.Count - 2)
            {
                upperIndex++;
            }

            if (lowerIndex > upperIndex + 1)
            {
                lowerIndex--;
            }
        }

        return (upperIndex, lowerIndex);
    }

    private static IReadOnlyList<SectionPoint> CoarsenTrailingEdgeShoulderBand(
        IReadOnlyList<SectionPoint> bodyRing,
        MeshSizingField sizing)
    {
        if (bodyRing.Count < 24)
        {
            return bodyRing.ToArray();
        }

        var (upperBandEnd, lowerBandStart) = ResolveWakeShoulderIndices(bodyRing, sizing);
        var minimumSpacing = Math.Max(
            sizing.Surface.TrailingEdgeCellSize * 0.25,
            sizing.WallSpacing.FirstLayerHeight * 64.0);
        var upper = new List<SectionPoint> { bodyRing[0] };
        for (var index = 1; index <= upperBandEnd; index++)
        {
            if (index == upperBandEnd
                || Math.Sqrt(DistanceSquared(
                    upper[^1].X,
                    upper[^1].Y,
                    bodyRing[index].X,
                    bodyRing[index].Y)) >= minimumSpacing)
            {
                upper.Add(bodyRing[index]);
            }
        }

        var lower = new List<SectionPoint> { bodyRing[^1] };
        for (var index = bodyRing.Count - 2; index >= lowerBandStart; index--)
        {
            if (index == lowerBandStart
                || Math.Sqrt(DistanceSquared(
                    lower[^1].X,
                    lower[^1].Y,
                    bodyRing[index].X,
                    bodyRing[index].Y)) >= minimumSpacing)
            {
                lower.Add(bodyRing[index]);
            }
        }

        lower.Reverse();
        var coarsened = upper
            .Concat(bodyRing.Skip(upperBandEnd + 1).Take(Math.Max(0, lowerBandStart - upperBandEnd - 1)))
            .Concat(lower)
            .ToArray();

        return coarsened.Length >= 16 && CreatesValidPolygon(coarsened)
            ? coarsened
            : bodyRing.ToArray();
    }

    private static IReadOnlyList<SectionPoint> ExtractWakeOpenCurve(
        IReadOnlyList<SectionPoint> bodyRing,
        int upperWakeShoulderIndex,
        int lowerWakeShoulderIndex)
    {
        return bodyRing
            .Skip(upperWakeShoulderIndex)
            .Take((lowerWakeShoulderIndex - upperWakeShoulderIndex) + 1)
            .ToArray();
    }

    private static SolverPoint[] ExtractWakeOpenCurve(
        IReadOnlyList<SolverPoint> ring,
        int upperWakeShoulderIndex,
        int lowerWakeShoulderIndex)
    {
        return ring
            .Skip(upperWakeShoulderIndex)
            .Take((lowerWakeShoulderIndex - upperWakeShoulderIndex) + 1)
            .ToArray();
    }

    private static IReadOnlyList<SectionPoint> CoarsenBoundaryLayerCollapseSpans(
        IReadOnlyList<SectionPoint> bodyRing,
        MeshSizingField sizing,
        BoundaryLayerCollar collar)
    {
        if (bodyRing.Count < 24)
        {
            return bodyRing.ToArray();
        }

        var working = bodyRing.ToList();
        var probeDistances = BuildBoundaryLayerProbeDistances(collar, sizing);
        for (var pass = 0; pass < 96 && working.Count >= 24; pass++)
        {
            var (upperWakeShoulderIndex, lowerWakeShoulderIndex) = ResolveWakeShoulderIndices(working, sizing);
            var directions = BuildOffsetDirections(working, upperWakeShoulderIndex, lowerWakeShoulderIndex);
            var collapseCandidate = FindBoundaryLayerCollapseCandidate(working, directions, probeDistances);
            if (collapseCandidate is null)
            {
                break;
            }

            if (collapseCandidate.Value.RemoveIndex <= 0 || collapseCandidate.Value.RemoveIndex >= working.Count - 1)
            {
                break;
            }

            working.RemoveAt(collapseCandidate.Value.RemoveIndex);
        }

        return working.ToArray();
    }

    private static IReadOnlyList<SectionPoint> RestoreCollapsedBodySpanResolution(
        IReadOnlyList<SectionPoint> bodyRing,
        MeshSizingField sizing)
    {
        if (bodyRing.Count < 3)
        {
            return bodyRing.ToArray();
        }

        var minX = bodyRing.Min(point => point.X);
        var maxX = bodyRing.Max(point => point.X);
        var referenceChord = Math.Max(maxX - minX, CoordinateTolerance);
        var restored = new List<SectionPoint>(bodyRing.Count * 2);
        for (var index = 0; index < bodyRing.Count; index++)
        {
            var start = bodyRing[index];
            var end = bodyRing[(index + 1) % bodyRing.Count];
            restored.Add(start);

            var midpointX = 0.5 * (start.X + end.X);
            var maximumSpan = ResolveMaximumBodySpanLength(midpointX, minX, referenceChord, sizing);
            var spanLength = Math.Sqrt(DistanceSquared(start.X, start.Y, end.X, end.Y));
            var segmentCount = Math.Max(1, (int)Math.Ceiling(spanLength / Math.Max(maximumSpan, CoordinateTolerance)));
            for (var segmentIndex = 1; segmentIndex < segmentCount; segmentIndex++)
            {
                var interpolation = segmentIndex / (double)segmentCount;
                restored.Add(new SectionPoint(
                    Lerp(start.X, end.X, interpolation),
                    Lerp(start.Y, end.Y, interpolation)));
            }
        }

        return restored.ToArray();
    }

    private static double ResolveMaximumBodySpanLength(
        double x,
        double minX,
        double referenceChord,
        MeshSizingField sizing)
    {
        var normalizedX = Math.Clamp((x - minX) / referenceChord, 0.0, 1.0);
        var baselineLimit = Math.Max(
            sizing.Surface.SurfaceCellSize * 3.0,
            sizing.WallSpacing.FirstLayerHeight * 128.0);
        if (normalizedX <= 0.20)
        {
            return Math.Max(
                sizing.Surface.LeadingEdgeCellSize * 2.5,
                baselineLimit * 0.75);
        }

        if (normalizedX >= 0.82)
        {
            return Math.Max(
                sizing.Surface.TrailingEdgeCellSize * 2.0,
                baselineLimit * 0.75);
        }

        return baselineLimit;
    }

    private static IReadOnlyList<double> BuildBoundaryLayerProbeDistances(
        BoundaryLayerCollar collar,
        MeshSizingField sizing)
    {
        var appliedDistances = BuildAppliedLayerDistances(collar);
        var probeDistances = appliedDistances
            .Take(Math.Min(4, appliedDistances.Count))
            .ToList();
        var shoulderProbeDistance = Math.Min(
            collar.AppliedThickness,
            Math.Max(
                collar.FirstLayerHeight * 8.0,
                sizing.Surface.TrailingEdgeCellSize * 0.35));
        if (shoulderProbeDistance > probeDistances[0] + CoordinateTolerance)
        {
            probeDistances.Add(shoulderProbeDistance);
        }

        return probeDistances
            .DistinctBy(distance => Math.Round(distance, 12))
            .OrderBy(distance => distance)
            .ToArray();
    }

    private static (int RemoveIndex, double MinimumCornerAngleDegrees)? FindBoundaryLayerCollapseCandidate(
        IReadOnlyList<SectionPoint> bodyRing,
        IReadOnlyList<SolverPoint> directions,
        IReadOnlyList<double> probeDistances)
    {
        (int RemoveIndex, double MinimumCornerAngleDegrees)? worst = null;
        for (var index = 0; index < bodyRing.Count - 1; index++)
        {
            var removeIndex = index + 1 < bodyRing.Count - 1
                ? index + 1
                : index;
            if (removeIndex <= 0 || removeIndex >= bodyRing.Count - 1)
            {
                continue;
            }

            var start = new SolverPoint(bodyRing[index].X, bodyRing[index].Y);
            var end = new SolverPoint(bodyRing[index + 1].X, bodyRing[index + 1].Y);
            var minimumCornerAngle = double.MaxValue;
            foreach (var probeDistance in probeDistances)
            {
                var quad = new[]
                {
                    start,
                    end,
                    new SolverPoint(
                        end.X + (directions[index + 1].X * probeDistance),
                        end.Y + (directions[index + 1].Y * probeDistance)),
                    new SolverPoint(
                        start.X + (directions[index].X * probeDistance),
                        start.Y + (directions[index].Y * probeDistance)),
                };
                if (!CreatesValidPolygon(quad))
                {
                    minimumCornerAngle = 0.0;
                    break;
                }

                minimumCornerAngle = Math.Min(
                    minimumCornerAngle,
                    SolverCellGeometry.MeasureMinimumCornerAngleDegrees(quad));
            }

            if (minimumCornerAngle > 6.0)
            {
                continue;
            }

            if (worst is null || minimumCornerAngle < worst.Value.MinimumCornerAngleDegrees)
            {
                worst = (removeIndex, minimumCornerAngle);
            }
        }

        return worst;
    }

    private static IReadOnlyList<RingDefinition> BuildWakeConnectedRings(
        IReadOnlyList<RingDefinition> rings,
        WakeStripRule wake,
        double wakeBaseX,
        double wakeConnectorLength,
        double minimumWakeGap)
    {
        var outerOffset = Math.Max(rings[^1].OffsetDistance, minimumWakeGap);
        var minimumHalfGap = Math.Max(minimumWakeGap * 2.0, wake.TrailingEdgeThickness * 0.75);
        var wakeRowCount = ResolveWakeRowCount(wake);
        var closureRowCount = wakeRowCount;
        var connected = new RingDefinition[rings.Count];

        for (var ringIndex = 0; ringIndex < rings.Count; ringIndex++)
        {
            var ring = rings[ringIndex];
            var normalizedOffset = outerOffset <= CoordinateTolerance
                ? 1.0
                : Math.Clamp(ring.OffsetDistance / outerOffset, 0.0, 1.0);
            var expansion = 0.08 + (0.50 * Math.Sqrt(normalizedOffset));
            var wakeX = wakeBaseX + (wakeConnectorLength * (0.20 + (0.80 * Math.Sqrt(normalizedOffset))));
            var upperTargetY = wake.Origin.Y + wake.HalfWidth;
            var lowerTargetY = wake.Origin.Y - wake.HalfWidth;
            var upperWakePoint = new SolverPoint(
                wakeX,
                Lerp(ring.ClosureColumn[0].Y, upperTargetY, expansion));
            var lowerWakePoint = new SolverPoint(
                wakeX,
                Lerp(ring.ClosureColumn[^1].Y, lowerTargetY, expansion));

            if ((upperWakePoint.Y - lowerWakePoint.Y) < minimumHalfGap)
            {
                var centerY = 0.5 * (upperWakePoint.Y + lowerWakePoint.Y);
                upperWakePoint = new SolverPoint(upperWakePoint.X, centerY + (0.5 * minimumHalfGap));
                lowerWakePoint = new SolverPoint(lowerWakePoint.X, centerY - (0.5 * minimumHalfGap));
            }

            var shoulderX = Math.Max(ring.ClosureColumn[0].X, ring.ClosureColumn[^1].X);
            var closureExpansion = ringIndex == 0
                ? 0.0
                : 0.22 * Math.Sqrt(normalizedOffset);
            var targetClosureX = Lerp(shoulderX, upperWakePoint.X, closureExpansion);
            var availableConnectorLength = Math.Max(upperWakePoint.X - shoulderX, 0.0);
            var minimumClosureOffset = Math.Min(
                availableConnectorLength * 0.55,
                Math.Max(
                    wake.StreamwiseCellSize * 0.35,
                    minimumWakeGap * 0.75));
            var closureX = availableConnectorLength <= CoordinateTolerance
                ? shoulderX
                : Math.Clamp(
                    Math.Max(targetClosureX, shoulderX + minimumClosureOffset),
                    shoulderX,
                    upperWakePoint.X - Math.Min(minimumWakeGap * 0.20, availableConnectorLength * 0.20));

            connected[ringIndex] = ring with
            {
                ClosureColumn = BuildVerticalClosureColumn(
                    closureX,
                    ring.ClosureColumn[0].Y,
                    ring.ClosureColumn[^1].Y,
                    closureRowCount),
                UpperWakePoint = upperWakePoint,
                LowerWakePoint = lowerWakePoint,
            };
        }

        return connected;
    }

    private static double ResolveWakeBaseX(
        IReadOnlyList<RingDefinition> rings,
        WakeStripRule wake)
    {
        var outerRing = rings[^1].Points;
        return Math.Max(
            Math.Max(rings[^1].ClosureColumn[0].X, rings[^1].ClosureColumn[^1].X),
            wake.Origin.X);
    }

    private static double ResolveWakeConnectorLength(
        IReadOnlyList<RingDefinition> rings,
        MeshSizingField sizing,
        WakeStripRule wake)
    {
        return Math.Max(
            wake.StreamwiseCellSize,
            Math.Max(
                sizing.Surface.TrailingEdgeCellSize,
                rings[^1].OffsetDistance * 0.75));
    }

    private static int ResolveWakeRowCount(WakeStripRule wake)
    {
        return Math.Clamp(
            (int)Math.Ceiling((wake.HalfWidth * 2.0) / Math.Max(wake.CrossStreamCellSize, CoordinateTolerance)),
            8,
            48);
    }

    private static int ResolveClosureRowCount(
        SolverPoint upper,
        SolverPoint lower,
        WakeStripRule wake,
        int maximumRowCount)
    {
        var gap = Math.Sqrt(DistanceSquared(upper.X, upper.Y, lower.X, lower.Y));
        var targetRowHeight = Math.Max(
            wake.CrossStreamCellSize * 0.75,
            Math.Max(
                wake.TrailingEdgeThickness * 1.5,
                wake.HalfWidth * 0.05));
        return Math.Clamp(
            (int)Math.Ceiling(gap / Math.Max(targetRowHeight, CoordinateTolerance)),
            1,
            maximumRowCount);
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

    private static IReadOnlyList<SolverPoint> BuildOffsetDirections(
        IReadOnlyList<SectionPoint> baseRing,
        int upperWakeShoulderIndex,
        int lowerWakeShoulderIndex)
    {
        var loopOrientation = Math.Sign(ComputeSignedArea(baseRing));
        var orientationSign = loopOrientation >= 0.0 ? 1.0 : -1.0;
        var directions = new SolverPoint[baseRing.Count];

        for (var index = 0; index < baseRing.Count; index++)
        {
            var previous = baseRing[(index + baseRing.Count - 1) % baseRing.Count];
            var current = baseRing[index];
            var next = baseRing[(index + 1) % baseRing.Count];

            if (index <= upperWakeShoulderIndex)
            {
                directions[index] = ComputeOutwardUnitNormal(current, next, orientationSign);
                continue;
            }

            if (index >= lowerWakeShoulderIndex)
            {
                directions[index] = ComputeOutwardUnitNormal(previous, current, orientationSign);
                continue;
            }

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
        var projectedLoop = ProjectBufferedOffsetLoop(baseRing, offsetDirections, outerLoop);
        if (CreatesValidPolygon(projectedLoop) && Math.Sign(ComputeSignedArea(projectedLoop)) == Math.Sign(ComputeSignedArea(baseRing)))
        {
            return projectedLoop;
        }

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

    private static SolverPoint[] ProjectBufferedOffsetLoop(
        IReadOnlyList<SectionPoint> baseRing,
        IReadOnlyList<SolverPoint> offsetDirections,
        IReadOnlyList<SolverPoint> bufferedLoop)
    {
        var projected = new SolverPoint[baseRing.Count];
        for (var index = 0; index < baseRing.Count; index++)
        {
            var origin = new SolverPoint(baseRing[index].X, baseRing[index].Y);
            var direction = Normalize(offsetDirections[index]);
            projected[index] = TryProjectPointToLoop(origin, direction, bufferedLoop, out var projectedPoint)
                ? projectedPoint
                : FindNearestPointOnLoop(origin, bufferedLoop);
        }

        return projected;
    }

    private static bool TryProjectPointToLoop(
        SolverPoint origin,
        SolverPoint direction,
        IReadOnlyList<SolverPoint> loop,
        out SolverPoint projected)
    {
        projected = origin;
        if ((Math.Abs(direction.X) <= CoordinateTolerance && Math.Abs(direction.Y) <= CoordinateTolerance) || loop.Count < 2)
        {
            return false;
        }

        var bestDistance = double.PositiveInfinity;
        for (var index = 0; index < loop.Count; index++)
        {
            var start = loop[index];
            var end = loop[(index + 1) % loop.Count];
            if (!TryIntersectRayWithSegment(origin, direction, start, end, out var candidate, out var rayDistance))
            {
                continue;
            }

            if (rayDistance < bestDistance)
            {
                bestDistance = rayDistance;
                projected = candidate;
            }
        }

        return !double.IsPositiveInfinity(bestDistance);
    }

    private static bool TryIntersectRayWithSegment(
        SolverPoint origin,
        SolverPoint direction,
        SolverPoint segmentStart,
        SolverPoint segmentEnd,
        out SolverPoint intersection,
        out double rayDistance)
    {
        intersection = origin;
        rayDistance = double.PositiveInfinity;

        var segmentX = segmentEnd.X - segmentStart.X;
        var segmentY = segmentEnd.Y - segmentStart.Y;
        var denominator = Cross(direction.X, direction.Y, segmentX, segmentY);
        if (Math.Abs(denominator) <= CoordinateTolerance)
        {
            return false;
        }

        var diffX = segmentStart.X - origin.X;
        var diffY = segmentStart.Y - origin.Y;
        var t = Cross(diffX, diffY, segmentX, segmentY) / denominator;
        var u = Cross(diffX, diffY, direction.X, direction.Y) / denominator;
        if (t < -CoordinateTolerance || u < -CoordinateTolerance || u > 1.0 + CoordinateTolerance)
        {
            return false;
        }

        rayDistance = Math.Max(0.0, t);
        intersection = new SolverPoint(
            origin.X + (direction.X * rayDistance),
            origin.Y + (direction.Y * rayDistance));
        return true;
    }

    private static SolverPoint FindNearestPointOnLoop(SolverPoint origin, IReadOnlyList<SolverPoint> loop)
    {
        var bestDistance = double.PositiveInfinity;
        var bestPoint = loop[0];
        for (var index = 0; index < loop.Count; index++)
        {
            var start = loop[index];
            var end = loop[(index + 1) % loop.Count];
            var candidate = ClosestPointOnSegment(origin, start, end);
            var distanceSquared = DistanceSquared(origin.X, origin.Y, candidate.X, candidate.Y);
            if (distanceSquared < bestDistance)
            {
                bestDistance = distanceSquared;
                bestPoint = candidate;
            }
        }

        return bestPoint;
    }

    private static SolverPoint ClosestPointOnSegment(SolverPoint point, SolverPoint start, SolverPoint end)
    {
        var segmentX = end.X - start.X;
        var segmentY = end.Y - start.Y;
        var segmentLengthSquared = (segmentX * segmentX) + (segmentY * segmentY);
        if (segmentLengthSquared <= CoordinateTolerance)
        {
            return start;
        }

        var projection = ((point.X - start.X) * segmentX + (point.Y - start.Y) * segmentY) / segmentLengthSquared;
        var clamped = Math.Clamp(projection, 0.0, 1.0);
        return new SolverPoint(
            start.X + (segmentX * clamped),
            start.Y + (segmentY * clamped));
    }

    private static double Cross(double ax, double ay, double bx, double by)
    {
        return (ax * by) - (ay * bx);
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

    private static SolverPoint[] BuildOpenCurveOffsetDirections(IReadOnlyList<SolverPoint> curve)
    {
        var centroid = new SolverPoint(
            curve.Average(point => point.X),
            curve.Average(point => point.Y));
        var directions = new SolverPoint[curve.Count];
        for (var index = 0; index < curve.Count; index++)
        {
            var previous = curve[Math.Max(0, index - 1)];
            var next = curve[Math.Min(curve.Count - 1, index + 1)];
            if (index == 0)
            {
                previous = curve[0];
            }
            else if (index == curve.Count - 1)
            {
                next = curve[^1];
            }

            var tangent = Normalize(new SolverPoint(
                next.X - previous.X,
                next.Y - previous.Y));
            if (Math.Abs(tangent.X) <= CoordinateTolerance && Math.Abs(tangent.Y) <= CoordinateTolerance)
            {
                directions[index] = Normalize(new SolverPoint(
                    curve[index].X - centroid.X,
                    curve[index].Y - centroid.Y));
                continue;
            }

            var leftNormal = Normalize(new SolverPoint(-tangent.Y, tangent.X));
            var rightNormal = Normalize(new SolverPoint(tangent.Y, -tangent.X));
            var radial = Normalize(new SolverPoint(
                curve[index].X - centroid.X,
                curve[index].Y - centroid.Y));
            directions[index] = Dot(leftNormal, radial) >= Dot(rightNormal, radial)
                ? leftNormal
                : rightNormal;
        }

        return directions;
    }

    private static double Dot(SolverPoint left, SolverPoint right)
    {
        return (left.X * right.X) + (left.Y * right.Y);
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

    private static bool CreatesValidPolygon(IReadOnlyList<SectionPoint> loop)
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
        var tangentialSpans = bodyGrid.SurfaceSpans;
        for (var layerIndex = 0; layerIndex < bodyGrid.Rings.Count - 1; layerIndex++)
        {
            var inner = bodyGrid.Rings[layerIndex].Points;
            var outer = bodyGrid.Rings[layerIndex + 1].Points;
            foreach (var span in tangentialSpans)
            {
                var pointIndex = span.StartIndex;
                var nextIndex = span.EndIndex;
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

            var innerClosure = bodyGrid.Rings[layerIndex].ClosureColumn;
            var outerClosure = bodyGrid.Rings[layerIndex + 1].ClosureColumn;
            TryAddShoulderConnectorCell(
                cells,
                inner[0],
                outer[0],
                innerClosure[0],
                outerClosure[0]);
            TryAddShoulderConnectorCell(
                cells,
                inner[^1],
                outer[^1],
                innerClosure[^1],
                outerClosure[^1]);
            for (var rowIndex = 0; rowIndex < innerClosure.Count - 1; rowIndex++)
            {
                cells.Add(new CellDefinition(
                    SolverCellType.Fluid,
                    [
                        innerClosure[rowIndex],
                        outerClosure[rowIndex],
                        outerClosure[rowIndex + 1],
                        innerClosure[rowIndex + 1],
                    ],
                    [
                        null,
                        null,
                        null,
                        null,
                    ]));
            }
        }

        return cells;
    }

    private static void TryAddShoulderConnectorCell(
        ICollection<CellDefinition> cells,
        SolverPoint innerShoulder,
        SolverPoint outerShoulder,
        SolverPoint innerClosure,
        SolverPoint outerClosure)
    {
        var points = NormalizeCellPoints(
        [
            innerShoulder,
            innerClosure,
            outerClosure,
            outerShoulder,
        ]);
        if (!CreatesValidPolygon(points))
        {
            points = NormalizeCellPoints(
            [
                innerShoulder,
                outerShoulder,
                outerClosure,
                innerClosure,
            ]);
        }

        if (!CreatesValidPolygon(points))
        {
            return;
        }

        cells.Add(new CellDefinition(
            SolverCellType.Fluid,
            points,
            Enumerable.Repeat<BoundaryDescriptor?>(null, points.Length).ToArray()));
    }

    private static SolverPoint[] NormalizeCellPoints(IReadOnlyList<SolverPoint> points)
    {
        var normalized = new List<SolverPoint>(points.Count);
        foreach (var point in points)
        {
            if (normalized.Count == 0 || !PointsEqual(normalized[^1], point))
            {
                normalized.Add(point);
            }
        }

        if (normalized.Count > 1 && PointsEqual(normalized[0], normalized[^1]))
        {
            normalized.RemoveAt(normalized.Count - 1);
        }

        return normalized.ToArray();
    }

    private static CellDefinition NormalizeCellDefinition(CellDefinition cell)
    {
        var points = new List<SolverPoint>(cell.Points.Count);
        var boundaries = new List<BoundaryDescriptor?>(cell.EdgeBoundaries.Count);
        for (var edgeIndex = 0; edgeIndex < cell.Points.Count; edgeIndex++)
        {
            var start = cell.Points[edgeIndex];
            var end = cell.Points[(edgeIndex + 1) % cell.Points.Count];
            if (PointsEqual(start, end))
            {
                continue;
            }

            points.Add(start);
            boundaries.Add(cell.EdgeBoundaries[edgeIndex]);
        }

        if (points.Count < 3 || points.Count == cell.Points.Count)
        {
            return cell;
        }

        return new CellDefinition(cell.CellType, points, boundaries);
    }

    private static IReadOnlyList<CellDefinition> AgglomerateBoundaryLayerCells(
        IReadOnlyList<CellDefinition> cells,
        MeshSizingField sizing)
    {
        var working = cells.ToList();
        var maximumMergeEdgeLength = Math.Max(
            sizing.Surface.TrailingEdgeCellSize * 10.0,
            sizing.Surface.SurfaceCellSize * 2.0);

        for (var pass = 0; pass < 6; pass++)
        {
            var analyses = working
                .Select(AnalyzeCellDefinition)
                .ToArray();
            var edgeMap = BuildCellEdgeMap(working);
            var consumed = new bool[working.Count];
            var next = new List<CellDefinition>(working.Count);
            var mergedAny = false;

            var candidates = Enumerable.Range(0, working.Count)
                .Where(index => working[index].CellType == SolverCellType.BoundaryLayer
                    && !HasBoundaryType(working[index], SolverBoundaryType.Wall)
                    && analyses[index].MinimumCornerAngleDegrees < 6.0)
                .OrderBy(index => analyses[index].MinimumCornerAngleDegrees)
                .ToArray();

            foreach (var candidateIndex in candidates)
            {
                if (consumed[candidateIndex])
                {
                    continue;
                }

                var merged = TryMergeBoundaryLayerCandidate(candidateIndex, working, analyses, edgeMap, consumed, maximumMergeEdgeLength);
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

    private static IReadOnlyList<SurfaceSpan> BuildBoundaryLayerSurfaceSpans(BodyLayerGrid bodyGrid)
    {
        var points = bodyGrid.Rings[0].Points;
        var ringPoints = bodyGrid.Rings
            .Select(ring => ring.Points)
            .ToArray();
        var upperBandEnd = Math.Min(points.Count - 2, 8);
        var lowerBandStart = Math.Max(upperBandEnd + 1, points.Count - 9);
        var minimumTangentialSpan = Math.Max(
            bodyGrid.Wake.CrossStreamCellSize * 0.75,
            bodyGrid.Rings[^1].OffsetDistance * 0.20);
        var spans = new List<SurfaceSpan>();

        BuildSpanBand(spans, ringPoints, 0, upperBandEnd, minimumTangentialSpan);
        for (var index = upperBandEnd; index < lowerBandStart; index++)
        {
            spans.Add(new SurfaceSpan(index, index + 1));
        }
        BuildSpanBand(spans, ringPoints, lowerBandStart, points.Count - 1, minimumTangentialSpan);

        return spans;
    }

    private static void BuildSpanBand(
        ICollection<SurfaceSpan> spans,
        IReadOnlyList<IReadOnlyList<SolverPoint>> ringPoints,
        int startIndex,
        int endIndexInclusive,
        double minimumTangentialSpan)
    {
        var index = startIndex;
        while (index < endIndexInclusive)
        {
            var spanStart = index;
            var spanEnd = index + 1;
            while (spanEnd < endIndexInclusive
                && MeasureMinimumChordLength(ringPoints, spanStart, spanEnd) < minimumTangentialSpan)
            {
                spanEnd++;
            }

            spans.Add(new SurfaceSpan(spanStart, spanEnd));
            index = spanEnd;
        }
    }

    private static double MeasureMinimumChordLength(
        IReadOnlyList<IReadOnlyList<SolverPoint>> ringPoints,
        int startIndex,
        int endIndex)
    {
        var minimumLength = double.PositiveInfinity;
        foreach (var points in ringPoints)
        {
            minimumLength = Math.Min(
                minimumLength,
                Math.Sqrt(DistanceSquared(
                    points[startIndex].X,
                    points[startIndex].Y,
                    points[endIndex].X,
                    points[endIndex].Y)));
        }

        return minimumLength;
    }

    private static WakeStripMesh BuildWakeStripMesh(BodyLayerGrid bodyGrid)
    {
        var outerRing = bodyGrid.Rings[^1];
        var boundaryLayerInterface = BuildBoundaryLayerOuterInterfacePoints(bodyGrid);
        var upperStart = outerRing.UpperWakePoint;
        var lowerStart = outerRing.LowerWakePoint;
        var startX = upperStart.X;
        var rampLength = Math.Max(
            bodyGrid.Wake.StreamwiseCellSize * 4.0,
            Math.Min(
                1.25,
                Math.Max(
                    bodyGrid.Wake.Length * 0.06,
                    bodyGrid.Wake.CrossStreamCellSize * 12.0)));
        var upperTargetY = bodyGrid.Wake.Origin.Y + bodyGrid.Wake.HalfWidth;
        var lowerTargetY = bodyGrid.Wake.Origin.Y - bodyGrid.Wake.HalfWidth;
        var xStations = BuildWakeXStations(startX, bodyGrid.Wake.Length, bodyGrid.Wake.StreamwiseCellSize);
        var closureColumn = outerRing.ClosureColumn.ToArray();
        var rowCount = Math.Max(1, closureColumn.Length - 1);
        var starterColumns = BuildWakeStarterColumns(
            closureColumn[0],
            closureColumn[^1],
            upperStart,
            lowerStart,
            rowCount,
            bodyGrid.Wake);
        var stationColumns = new List<SolverPoint[]>(xStations.Count + starterColumns.Count)
        {
            closureColumn,
        };
        stationColumns.AddRange(starterColumns);
        for (var columnIndex = 1; columnIndex < xStations.Count; columnIndex++)
        {
            var x = xStations[columnIndex];
            var ramp = Math.Pow(
                Math.Clamp((x - startX) / Math.Max(rampLength, CoordinateTolerance), 0.0, 1.0),
                0.40);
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

        var lastColumn = stationColumns[^1];
        var lowerWakeBoundary = stationColumns
            .Skip(1)
            .Select(column => column[^1])
            .ToArray();
        var downstreamCap = lastColumn
            .Skip(1)
            .Take(Math.Max(0, lastColumn.Length - 2))
            .Reverse()
            .ToArray();
        var upperWakeBoundary = stationColumns
            .Skip(1)
            .Select(column => column[0])
            .Reverse()
            .ToArray();
        var holeLoop = new List<SolverPoint>(
            boundaryLayerInterface.Length
            + 2
            + lowerWakeBoundary.Length
            + downstreamCap.Length
            + upperWakeBoundary.Length);
        AppendDistinctPoints(holeLoop, boundaryLayerInterface);
        AppendDistinctPoints(holeLoop, [outerRing.ClosureColumn[^1]]);
        var lowerWakeBoundaryStartIndex = holeLoop.Count;
        AppendDistinctPoints(holeLoop, lowerWakeBoundary);
        var lowerWakeBoundaryCount = holeLoop.Count - lowerWakeBoundaryStartIndex;
        var downstreamCapStartIndex = holeLoop.Count;
        AppendDistinctPoints(holeLoop, downstreamCap);
        var downstreamCapCount = holeLoop.Count - downstreamCapStartIndex;
        var upperWakeBoundaryStartIndex = holeLoop.Count;
        AppendDistinctPoints(holeLoop, upperWakeBoundary);
        var upperWakeBoundaryCount = holeLoop.Count - upperWakeBoundaryStartIndex;
        AppendDistinctPoints(holeLoop, [outerRing.ClosureColumn[0]]);

        return new WakeStripMesh(
            bodyGrid.BodyId,
            holeLoop,
            cells,
            starterColumns.Count,
            lowerWakeBoundaryStartIndex,
            lowerWakeBoundaryCount,
            downstreamCapStartIndex,
            downstreamCapCount,
            upperWakeBoundaryStartIndex,
            upperWakeBoundaryCount);
    }

    private static IReadOnlyList<SolverPoint[]> BuildWakeStarterColumns(
        SolverPoint closureUpper,
        SolverPoint closureLower,
        SolverPoint wakeUpper,
        SolverPoint wakeLower,
        int rowCount,
        WakeStripRule wake)
    {
        var upperDistance = Math.Sqrt(DistanceSquared(
            closureUpper.X,
            closureUpper.Y,
            wakeUpper.X,
            wakeUpper.Y));
        var lowerDistance = Math.Sqrt(DistanceSquared(
            closureLower.X,
            closureLower.Y,
            wakeLower.X,
            wakeLower.Y));
        var starterDistance = Math.Max(upperDistance, lowerDistance);
        var referenceStep = Math.Max(
            wake.StreamwiseCellSize * 0.75,
            wake.CrossStreamCellSize * 1.25);
        var starterColumnCount = Math.Clamp(
            (int)Math.Ceiling(starterDistance / Math.Max(referenceStep, CoordinateTolerance)),
            3,
            16);
        var columns = new List<SolverPoint[]>(starterColumnCount);
        for (var step = 1; step <= starterColumnCount; step++)
        {
            var blend = step / (double)starterColumnCount;
            var xBlend = Math.Pow(blend, 1.45);
            var yBlend = Math.Pow(blend, 2.20);
            columns.Add(BuildWakeColumn(
                new SolverPoint(
                    Lerp(closureUpper.X, wakeUpper.X, xBlend),
                    Lerp(closureUpper.Y, wakeUpper.Y, yBlend)),
                new SolverPoint(
                    Lerp(closureLower.X, wakeLower.X, xBlend),
                    Lerp(closureLower.Y, wakeLower.Y, yBlend)),
                rowCount));
        }

        return columns;
    }

    private static WakeStripMesh BuildLegacyWakeStripMesh(BodyLayerGrid bodyGrid)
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

        var lowerWakeBoundary = stationColumns
            .Skip(1)
            .Select(column => column[^1])
            .ToArray();
        var upperWakeBoundary = stationColumns
            .Skip(1)
            .Select(column => column[0])
            .Reverse()
            .ToArray();
        var lowerWakeBoundaryStartIndex = outerRing.Count;
        var upperWakeBoundaryStartIndex = outerRing.Count + lowerWakeBoundary.Length;
        var holeLoop = outerRing
            .Concat(lowerWakeBoundary)
            .Concat(upperWakeBoundary)
            .ToArray();

        return new WakeStripMesh(
            bodyGrid.BodyId,
            holeLoop,
            cells,
            1,
            lowerWakeBoundaryStartIndex,
            lowerWakeBoundary.Length,
            upperWakeBoundaryStartIndex,
            0,
            upperWakeBoundaryStartIndex,
            upperWakeBoundary.Length);
    }

    private static SolverPoint[] BuildBoundaryLayerOuterInterfacePoints(BodyLayerGrid bodyGrid)
    {
        var outerRingPoints = bodyGrid.Rings[^1].Points;
        var interfacePoints = new List<SolverPoint>(bodyGrid.SurfaceSpans.Count + 1)
        {
            outerRingPoints[bodyGrid.SurfaceSpans[0].StartIndex],
        };

        foreach (var span in bodyGrid.SurfaceSpans)
        {
            var nextPoint = outerRingPoints[span.EndIndex];
            if (!interfacePoints[^1].Equals(nextPoint))
            {
                interfacePoints.Add(nextPoint);
            }
        }

        return interfacePoints.ToArray();
    }

    private static void AppendDistinctPoints(List<SolverPoint> points, IEnumerable<SolverPoint> candidates)
    {
        foreach (var candidate in candidates)
        {
            if (points.Count == 0 || !points[^1].Equals(candidate))
            {
                points.Add(candidate);
            }
        }
    }

    private static OuterCoreTransitionMesh BuildLegacyOuterCoreTransitionMesh(WakeStripMesh wakeMesh, MeshSizingField sizing)
    {
        var transitionOffset = Math.Max(sizing.BaseCellSize * 2.0, sizing.Wake.CrossStreamCellSize * 1.5);
        var outerLoop = BuildOffsetLoop(wakeMesh.HoleLoop, transitionOffset);
        var cells = BuildTransitionBandCells(wakeMesh.HoleLoop, outerLoop);
        return new OuterCoreTransitionMesh(
            wakeMesh.BodyId,
            outerLoop,
            cells,
            wakeMesh.LowerWakeBoundaryStartIndex,
            wakeMesh.LowerWakeBoundaryCount,
            wakeMesh.DownstreamCapStartIndex,
            wakeMesh.DownstreamCapCount,
            wakeMesh.UpperWakeBoundaryStartIndex,
            wakeMesh.UpperWakeBoundaryCount);
    }

    private static OuterCoreTransitionMesh BuildOuterCoreTransitionMesh(
        WakeStripMesh wakeMesh,
        MeshSizingField sizing,
        FarfieldDomain domain)
    {
        var transitionOffset = Math.Max(
            sizing.Wake.CrossStreamCellSize * 4.0,
            Math.Max(
                sizing.WallTransition.TargetThickness * 1.5,
                sizing.Surface.BandThickness * 0.35));
        var outerLoop = BuildSegmentAwareTransitionOuterLoop(wakeMesh, transitionOffset, domain);
        var cells = BuildTransitionBandCells(wakeMesh.HoleLoop, outerLoop);

        return new OuterCoreTransitionMesh(
            wakeMesh.BodyId,
            outerLoop,
            cells,
            wakeMesh.LowerWakeBoundaryStartIndex,
            wakeMesh.LowerWakeBoundaryCount,
            wakeMesh.DownstreamCapStartIndex,
            wakeMesh.DownstreamCapCount,
            wakeMesh.UpperWakeBoundaryStartIndex,
            wakeMesh.UpperWakeBoundaryCount);
    }

    private static SolverPoint[] BuildSegmentAwareTransitionOuterLoop(
        WakeStripMesh wakeMesh,
        double transitionOffset,
        FarfieldDomain domain)
    {
        var bodyBoundaryCount = wakeMesh.LowerWakeBoundaryStartIndex;
        if (bodyBoundaryCount < 3)
        {
            return AlignWakeFlankOuterLoop(
                BuildOffsetLoop(wakeMesh.HoleLoop, transitionOffset),
                wakeMesh,
                domain);
        }

        var directions = new SolverPoint[wakeMesh.HoleLoop.Count];
        var bodyBoundary = wakeMesh.HoleLoop
            .Take(bodyBoundaryCount)
            .ToArray();
        var bodyDirections = BuildOpenCurveOffsetDirections(bodyBoundary);
        Array.Copy(bodyDirections, directions, bodyDirections.Length);

        ApplyUniformDirection(
            directions,
            wakeMesh.LowerWakeBoundaryStartIndex,
            wakeMesh.LowerWakeBoundaryCount,
            new SolverPoint(0.0, -1.0));
        ApplyUniformDirection(
            directions,
            wakeMesh.DownstreamCapStartIndex,
            wakeMesh.DownstreamCapCount,
            new SolverPoint(1.0, 0.0));
        ApplyUniformDirection(
            directions,
            wakeMesh.UpperWakeBoundaryStartIndex,
            wakeMesh.UpperWakeBoundaryCount,
            new SolverPoint(0.0, 1.0));

        var shoulderBlendSpan = Math.Min(12, Math.Max(4, bodyBoundaryCount / 18));
        BlendDirectionRange(directions, 0, shoulderBlendSpan, new SolverPoint(0.0, 1.0));
        BlendDirectionRange(directions, bodyBoundaryCount - shoulderBlendSpan, shoulderBlendSpan, new SolverPoint(0.0, -1.0));

        var outerLoop = wakeMesh.HoleLoop
            .Select((point, index) => new SolverPoint(
                point.X + (directions[index].X * transitionOffset),
                point.Y + (directions[index].Y * transitionOffset)))
            .ToArray();

        if (!CreatesValidPolygon(outerLoop) || Math.Sign(ComputeSignedArea(outerLoop)) != Math.Sign(ComputeSignedArea(wakeMesh.HoleLoop)))
        {
            outerLoop = BuildOffsetLoop(wakeMesh.HoleLoop, transitionOffset);
        }

        return AlignWakeFlankOuterLoop(outerLoop, wakeMesh, domain);
    }

    private static List<CellDefinition> BuildTransitionBandCells(
        IReadOnlyList<SolverPoint> innerLoop,
        IReadOnlyList<SolverPoint> outerLoop)
    {
        var cells = new List<CellDefinition>(innerLoop.Count);
        for (var pointIndex = 0; pointIndex < innerLoop.Count; pointIndex++)
        {
            var nextIndex = (pointIndex + 1) % innerLoop.Count;
            cells.Add(new CellDefinition(
                SolverCellType.Fluid,
                [
                    innerLoop[pointIndex],
                    innerLoop[nextIndex],
                    outerLoop[nextIndex],
                    outerLoop[pointIndex],
                ],
                [null, null, null, null]));
        }

        return cells;
    }

    private static SolverPoint[] AlignWakeFlankOuterLoop(
        SolverPoint[] outerLoop,
        WakeStripMesh wakeMesh,
        FarfieldDomain domain)
    {
        var aligned = outerLoop.ToArray();
        AlignWakeBoundaryRange(
            aligned,
            wakeMesh.HoleLoop,
            wakeMesh.LowerWakeBoundaryStartIndex,
            wakeMesh.LowerWakeBoundaryCount,
            preserveStartCount: wakeMesh.StarterColumnCount,
            preserveEndCount: 1);
        AlignWakeBoundaryRange(
            aligned,
            wakeMesh.HoleLoop,
            wakeMesh.UpperWakeBoundaryStartIndex,
            wakeMesh.UpperWakeBoundaryCount,
            preserveStartCount: 1,
            preserveEndCount: wakeMesh.StarterColumnCount);
        AlignWakeExitRange(aligned, wakeMesh, domain);
        AlignWakeStarterShoulders(aligned, wakeMesh);

        return CreatesValidPolygon(aligned) ? aligned : outerLoop;
    }

    private static void AlignWakeStarterShoulders(SolverPoint[] outerLoop, WakeStripMesh wakeMesh)
    {
        var bodyBoundaryCount = wakeMesh.LowerWakeBoundaryStartIndex;
        if (bodyBoundaryCount < 6 || wakeMesh.LowerWakeBoundaryCount == 0 || wakeMesh.UpperWakeBoundaryCount == 0)
        {
            return;
        }

        var lowerWakeShoulderIndex = wakeMesh.LowerWakeBoundaryStartIndex;
        var upperWakeShoulderIndex = wakeMesh.UpperWakeBoundaryStartIndex + wakeMesh.UpperWakeBoundaryCount - 1;
        var centerY = 0.5 * (wakeMesh.HoleLoop[0].Y + wakeMesh.HoleLoop[bodyBoundaryCount - 1].Y);
        var starterX = 0.5 * (
            wakeMesh.HoleLoop[upperWakeShoulderIndex].X
            + wakeMesh.HoleLoop[lowerWakeShoulderIndex].X);
        var starterHalfWidth = Math.Max(
            Math.Abs(wakeMesh.HoleLoop[upperWakeShoulderIndex].Y - centerY),
            Math.Abs(wakeMesh.HoleLoop[lowerWakeShoulderIndex].Y - centerY));
        starterHalfWidth = Math.Max(starterHalfWidth, 0.08);
        var spanCount = Math.Min(14, Math.Max(4, bodyBoundaryCount / 12));

        for (var offset = 0; offset < spanCount; offset++)
        {
            var weight = 1.0 - (offset / (double)spanCount);
            var upperIndex = offset;
            var lowerIndex = bodyBoundaryCount - 1 - offset;
            outerLoop[upperIndex] = new SolverPoint(
                Lerp(outerLoop[upperIndex].X, starterX, weight * 0.70),
                Math.Max(outerLoop[upperIndex].Y, centerY + (starterHalfWidth * weight)));
            outerLoop[lowerIndex] = new SolverPoint(
                Lerp(outerLoop[lowerIndex].X, starterX, weight * 0.70),
                Math.Min(outerLoop[lowerIndex].Y, centerY - (starterHalfWidth * weight)));
        }
    }

    private static void AlignWakeExitRange(
        SolverPoint[] outerLoop,
        WakeStripMesh wakeMesh,
        FarfieldDomain domain)
    {
        if (wakeMesh.DownstreamCapCount == 0)
        {
            return;
        }

        var lowerExitIndex = wakeMesh.LowerWakeBoundaryStartIndex + wakeMesh.LowerWakeBoundaryCount - 1;
        var upperExitIndex = wakeMesh.UpperWakeBoundaryStartIndex;
        var downstreamIndices = Enumerable.Range(wakeMesh.DownstreamCapStartIndex, wakeMesh.DownstreamCapCount).ToArray();
        var downstreamOuterX = downstreamIndices
            .Append(lowerExitIndex)
            .Append(upperExitIndex)
            .Max(index => outerLoop[index].X);
        var exitX = Math.Max(
            wakeMesh.HoleLoop[lowerExitIndex].X,
            wakeMesh.HoleLoop[upperExitIndex].X);
        var downstreamClearance = domain.MaxX - exitX;
        var currentTransitionThickness = Math.Max(CoordinateTolerance, downstreamOuterX - exitX);
        if (downstreamClearance <= currentTransitionThickness * 4.0)
        {
            downstreamOuterX = exitX + (downstreamClearance * 0.85);
        }

        outerLoop[lowerExitIndex] = new SolverPoint(downstreamOuterX, wakeMesh.HoleLoop[lowerExitIndex].Y);
        foreach (var index in downstreamIndices)
        {
            outerLoop[index] = new SolverPoint(downstreamOuterX, wakeMesh.HoleLoop[index].Y);
        }

        outerLoop[upperExitIndex] = new SolverPoint(downstreamOuterX, wakeMesh.HoleLoop[upperExitIndex].Y);
    }

    private static void AlignWakeBoundaryRange(
        SolverPoint[] outerLoop,
        IReadOnlyList<SolverPoint> holeLoop,
        int startIndex,
        int count,
        int preserveStartCount,
        int preserveEndCount)
    {
        if (count < 3)
        {
            return;
        }

        preserveStartCount = Math.Clamp(preserveStartCount, 0, Math.Max(0, count - 2));
        preserveEndCount = Math.Clamp(preserveEndCount, 0, Math.Max(0, count - 2));
        if ((preserveStartCount + preserveEndCount) >= count - 1)
        {
            preserveStartCount = Math.Min(preserveStartCount, Math.Max(0, count - 3));
            preserveEndCount = Math.Min(preserveEndCount, Math.Max(0, count - preserveStartCount - 2));
        }

        var interiorStart = startIndex + preserveStartCount;
        var interiorEnd = startIndex + count - preserveEndCount - 1;
        if (interiorEnd <= interiorStart)
        {
            return;
        }

        var interiorIndices = Enumerable.Range(interiorStart, interiorEnd - interiorStart).ToArray();
        if (interiorIndices.Length == 0)
        {
            return;
        }

        var startBlendCount = preserveStartCount > 0
            ? Math.Min(3, interiorIndices.Length)
            : 0;
        var endBlendCount = preserveEndCount > 0
            ? Math.Min(3, Math.Max(0, interiorIndices.Length - startBlendCount))
            : 0;
        var coreStart = interiorStart + startBlendCount;
        var coreEnd = interiorEnd - endBlendCount;
        var coreIndices = coreEnd > coreStart
            ? Enumerable.Range(coreStart, coreEnd - coreStart).ToArray()
            : interiorIndices;
        var alignedY = coreIndices.Average(index => outerLoop[index].Y);

        foreach (var index in interiorIndices)
        {
            double blend;
            if (startBlendCount > 0 && index < coreStart)
            {
                blend = (index - interiorStart + 1) / (double)(startBlendCount + 1);
            }
            else if (endBlendCount > 0 && index >= coreEnd)
            {
                blend = (interiorEnd - index) / (double)(endBlendCount + 1);
            }
            else
            {
                blend = 1.0;
            }

            outerLoop[index] = new SolverPoint(
                holeLoop[index].X,
                Lerp(outerLoop[index].Y, alignedY, blend));
        }
    }

    private static void ApplyUniformDirection(
        SolverPoint[] directions,
        int startIndex,
        int count,
        SolverPoint direction)
    {
        var normalized = Normalize(direction);
        for (var index = startIndex; index < startIndex + count; index++)
        {
            directions[index] = normalized;
        }
    }

    private static void BlendDirectionRange(
        SolverPoint[] directions,
        int startIndex,
        int count,
        SolverPoint targetDirection)
    {
        if (count <= 0)
        {
            return;
        }

        var normalizedTarget = Normalize(targetDirection);
        for (var offset = 0; offset < count; offset++)
        {
            var index = startIndex + offset;
            var blend = 1.0 - (offset / (double)Math.Max(1, count));
            directions[index] = Normalize(new SolverPoint(
                Lerp(directions[index].X, normalizedTarget.X, blend * 0.70),
                Lerp(directions[index].Y, normalizedTarget.Y, blend * 0.70)));
        }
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
            var remaining = maxX - currentX;
            if (remaining <= step * 1.5)
            {
                currentX = maxX;
                stations.Add(currentX);
                break;
            }

            currentX += step;
            stations.Add(currentX);
            step = Math.Min(maximumStep, step * 1.025);
        }

        return stations;
    }

    private static SolverPoint[] BuildWakeColumn(
        SolverPoint upper,
        SolverPoint lower,
        int rowCount,
        double interpolationExponent = 1.0)
    {
        var points = new SolverPoint[rowCount + 1];
        for (var rowIndex = 0; rowIndex <= rowCount; rowIndex++)
        {
            var interpolation = InterpolateWakeRow(rowIndex / (double)rowCount, interpolationExponent);
            points[rowIndex] = new SolverPoint(
                Lerp(upper.X, lower.X, interpolation),
                Lerp(upper.Y, lower.Y, interpolation));
        }

        return points;
    }

    private static SolverPoint[] BuildVerticalClosureColumn(
        double x,
        double upperY,
        double lowerY,
        int rowCount,
        double interpolationExponent = 1.0)
    {
        var points = new SolverPoint[rowCount + 1];
        for (var rowIndex = 0; rowIndex <= rowCount; rowIndex++)
        {
            var interpolation = InterpolateWakeRow(rowIndex / (double)rowCount, interpolationExponent);
            points[rowIndex] = new SolverPoint(
                x,
                Lerp(upperY, lowerY, interpolation));
        }

        return points;
    }

    private static double InterpolateWakeRow(double t, double exponent)
    {
        if (Math.Abs(exponent - 1.0) <= CoordinateTolerance)
        {
            return t;
        }

        if (t <= 0.5)
        {
            return 0.5 * Math.Pow(t / 0.5, exponent);
        }

        return 1.0 - (0.5 * Math.Pow((1.0 - t) / 0.5, exponent));
    }

    private static IReadOnlyList<CellDefinition> BuildOuterCoreCells(
        FarfieldDomain domain,
        IReadOnlyList<BodyLayerGrid> bodyGrids,
        IReadOnlyList<OuterCoreTransitionMesh> outerCoreTransitions,
        MeshSizingField sizing,
        BodyFittedOuterCoreMode outerCoreMode,
        CancellationToken cancellationToken)
    {
        if (outerCoreMode == BodyFittedOuterCoreMode.ConformingCoverage)
        {
            return BuildLegacyOuterCoreCells(domain, bodyGrids, outerCoreTransitions, sizing, cancellationToken);
        }

        var corePolygon = CreateOuterCorePolygon(domain, bodyGrids, outerCoreTransitions, sizing);
        var conformedCells = BuildSparseConformingOuterCoreCells(
            domain,
            outerCoreTransitions,
            sizing,
            corePolygon,
            cancellationToken);
        if (conformedCells.Count > 0)
        {
            return AgglomerateOuterCoreCells(conformedCells, sizing);
        }

        var triangles = new NetTopologySuite.Triangulate.Polygon.ConstrainedDelaunayTriangulator(corePolygon)
            .GetResult();
        var fallbackCells = new List<CellDefinition>();
        foreach (var polygon in EnumeratePolygons(triangles))
        {
            cancellationToken.ThrowIfCancellationRequested();
            TryAddOuterCorePolygonCell(fallbackCells, polygon, domain);
        }

        return AgglomerateOuterCoreCells(fallbackCells, sizing);
    }

    private static IReadOnlyList<IReadOnlyList<SolverPoint>> BuildOuterCoreBoundaryChains(
        FarfieldDomain domain,
        IReadOnlyList<OuterCoreTransitionMesh> outerCoreTransitions,
        MeshSizingField sizing)
    {
        var shellSpacing = ResolveOuterCoreShellSpacing(domain, sizing);
        var shellCoordinates = BuildOuterCoreShellCoordinates(domain, shellSpacing);
        var shell = shellCoordinates
            .Take(shellCoordinates.Length - 1)
            .Select(coordinate => new SolverPoint(coordinate.X, coordinate.Y))
            .ToArray();

        var chains = new List<IReadOnlyList<SolverPoint>>(outerCoreTransitions.Count + 1)
        {
            shell,
        };
        chains.AddRange(outerCoreTransitions.Select(transition => transition.OuterLoop));
        return chains;
    }

    private static IReadOnlyList<CellDefinition> EnsureConformingBoundaryInterfaces(
        IReadOnlyList<CellDefinition> cells,
        IReadOnlyList<IReadOnlyList<SolverPoint>> boundaryChains)
    {
        if (cells.Count == 0 || boundaryChains.Count == 0)
        {
            return cells;
        }

        var pointIndex = BuildConformingPointIndex(cells, boundaryChains);
        var conformed = new List<CellDefinition>(cells.Count);
        foreach (var cell in cells)
        {
            conformed.Add(SplitCellEdgesAlongBoundaryChains(cell, pointIndex));
        }

        return conformed;
    }

    private static IReadOnlyList<CellDefinition> BuildLegacyOuterCoreCells(
        FarfieldDomain domain,
        IReadOnlyList<BodyLayerGrid> bodyGrids,
        IReadOnlyList<OuterCoreTransitionMesh> outerCoreTransitions,
        MeshSizingField sizing,
        CancellationToken cancellationToken)
    {
        var corePolygon = CreateLegacyOuterCorePolygon(domain, bodyGrids, outerCoreTransitions);
        var triangulationTolerance = Math.Max(
            CoordinateTolerance,
            Math.Min(sizing.BaseCellSize, sizing.Wake.StreamwiseCellSize) * 1.0e-3);
        var builder = new ConformingDelaunayTriangulationBuilder
        {
            Constraints = corePolygon.Boundary,
            Tolerance = triangulationTolerance,
        };
        var sites = CreateLegacyOuterCoreSites(domain, outerCoreTransitions, sizing, corePolygon, cancellationToken);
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

            var centroid = polygon.Centroid;
            if (!corePolygon.Covers(centroid))
            {
                continue;
            }

            TryAddOuterCorePolygonCell(cells, polygon, domain);
        }

        return AgglomerateOuterCoreCells(cells, sizing);
    }

    private static IReadOnlyList<CellDefinition> BuildShortOutletOuterCoreCells(
        FarfieldDomain domain,
        IReadOnlyList<OuterCoreTransitionMesh> outerCoreTransitions,
        MeshSizingField sizing,
        Polygon corePolygon,
        CancellationToken cancellationToken)
    {
        var triangulationTolerance = Math.Max(
            CoordinateTolerance,
            Math.Min(sizing.BaseCellSize, sizing.Wake.StreamwiseCellSize) * 1.0e-3);
        var builder = new ConformingDelaunayTriangulationBuilder
        {
            Constraints = corePolygon.Boundary,
            Tolerance = triangulationTolerance,
        };
        var sites = CreateOuterCoreSites(
            domain,
            outerCoreTransitions,
            sizing,
            corePolygon,
            cancellationToken);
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

            var centroid = polygon.Centroid;
            if (!corePolygon.Covers(centroid))
            {
                continue;
            }

            TryAddOuterCorePolygonCell(cells, polygon, domain);
        }

        return AgglomerateOuterCoreCells(cells, sizing);
    }

    private static IReadOnlyList<CellDefinition> BuildSparseConformingOuterCoreCells(
        FarfieldDomain domain,
        IReadOnlyList<OuterCoreTransitionMesh> outerCoreTransitions,
        MeshSizingField sizing,
        Polygon corePolygon,
        CancellationToken cancellationToken)
    {
        var triangulationTolerance = Math.Max(
            CoordinateTolerance,
            Math.Min(sizing.BaseCellSize, sizing.Wake.StreamwiseCellSize) * 1.0e-3);
        var builder = new ConformingDelaunayTriangulationBuilder
        {
            Constraints = corePolygon.Boundary,
            Tolerance = triangulationTolerance,
        };
        var sites = CreateSparseConformingOuterCoreSites(
            domain,
            outerCoreTransitions,
            sizing,
            corePolygon,
            cancellationToken);
        if (sites.Count == 0)
        {
            return [];
        }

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

            var centroid = polygon.Centroid;
            if (!corePolygon.Covers(centroid))
            {
                continue;
            }

            TryAddOuterCorePolygonCell(cells, polygon, domain);
        }

        return cells;
    }

    private static void TryAddOuterCorePolygonCell(
        ICollection<CellDefinition> cells,
        Polygon polygon,
        FarfieldDomain domain)
    {
        var polygonPoints = polygon.ExteriorRing.Coordinates
            .Take(polygon.ExteriorRing.Coordinates.Length - 1)
            .Select(coordinate => new SolverPoint(coordinate.X, coordinate.Y))
            .Distinct()
            .ToArray();
        if (polygonPoints.Length < 3 || Math.Abs(ComputeSignedArea(polygonPoints)) <= CoordinateTolerance)
        {
            return;
        }

        var edgeBoundaries = new BoundaryDescriptor?[polygonPoints.Length];
        for (var edgeIndex = 0; edgeIndex < polygonPoints.Length; edgeIndex++)
        {
            var start = polygonPoints[edgeIndex];
            var end = polygonPoints[(edgeIndex + 1) % polygonPoints.Length];
            edgeBoundaries[edgeIndex] = TryCreateFarfieldBoundaryDescriptor(start, end, domain);
        }

        cells.Add(new CellDefinition(
            SolverCellType.Fluid,
            polygonPoints,
            edgeBoundaries));
    }

    private static Polygon CreateOuterCorePolygon(
        FarfieldDomain domain,
        IReadOnlyList<BodyLayerGrid> bodyGrids,
        IReadOnlyList<OuterCoreTransitionMesh> outerCoreTransitions,
        MeshSizingField sizing)
    {
        var shellSpacing = ResolveOuterCoreShellSpacing(domain, sizing);
        var shellCoordinates = BuildOuterCoreShellCoordinates(domain, shellSpacing);
        var shell = GeometryFactory.CreateLinearRing(
            NormalizeRingOrientation(
                shellCoordinates,
                clockwise: false));
        var transitionsByBody = outerCoreTransitions.ToDictionary(mesh => mesh.BodyId, StringComparer.Ordinal);
        var holes = bodyGrids
            .Select(bodyGrid =>
            {
                var holeLoop = transitionsByBody.TryGetValue(bodyGrid.BodyId, out var transition)
                    ? transition.OuterLoop
                    : bodyGrid.Rings[^1].Points;
                return GeometryFactory.CreateLinearRing(
                    NormalizeRingOrientation(
                        ToCoordinates(holeLoop, close: true),
                        clockwise: true));
            })
            .ToArray();

        return GeometryFactory.CreatePolygon(shell, holes);
    }

    private static Polygon CreateLegacyOuterCorePolygon(
        FarfieldDomain domain,
        IReadOnlyList<BodyLayerGrid> bodyGrids,
        IReadOnlyList<OuterCoreTransitionMesh> outerCoreTransitions)
    {
        var shell = GeometryFactory.CreateLinearRing(
            NormalizeRingOrientation(
            [
                new Coordinate(domain.MinX, domain.MinY),
                new Coordinate(domain.MaxX, domain.MinY),
                new Coordinate(domain.MaxX, domain.MaxY),
                new Coordinate(domain.MinX, domain.MaxY),
                new Coordinate(domain.MinX, domain.MinY),
            ],
            clockwise: false));
        var transitionsByBody = outerCoreTransitions.ToDictionary(mesh => mesh.BodyId, StringComparer.Ordinal);
        var holes = bodyGrids
            .Select(bodyGrid =>
            {
                var holeLoop = transitionsByBody.TryGetValue(bodyGrid.BodyId, out var transition)
                    ? transition.OuterLoop
                    : bodyGrid.Rings[^1].Points;
                return GeometryFactory.CreateLinearRing(
                    NormalizeRingOrientation(
                        ToCoordinates(holeLoop, close: true),
                        clockwise: true));
            })
            .ToArray();

        return GeometryFactory.CreatePolygon(shell, holes);
    }

    private static Coordinate[] NormalizeRingOrientation(IReadOnlyList<Coordinate> coordinates, bool clockwise)
    {
        if (coordinates.Count < 4)
        {
            return coordinates.ToArray();
        }

        var signedArea = 0.0;
        for (var index = 0; index < coordinates.Count - 1; index++)
        {
            var current = coordinates[index];
            var next = coordinates[index + 1];
            signedArea += (current.X * next.Y) - (next.X * current.Y);
        }

        var isClockwise = signedArea < 0.0;
        if (isClockwise == clockwise)
        {
            return coordinates.ToArray();
        }

        var reversed = coordinates
            .Take(coordinates.Count - 1)
            .Reverse()
            .ToList();
        reversed.Add(reversed[0]);
        return reversed.ToArray();
    }

    private static Coordinate[] BuildOuterCoreShellCoordinates(FarfieldDomain domain, double targetSpacing)
    {
        var bottomStations = BuildAxisStations(domain.MinX, domain.MaxX, targetSpacing);
        var sideStations = BuildAxisStations(domain.MinY, domain.MaxY, targetSpacing);
        var shell = new List<Coordinate>(
            (2 * bottomStations.Count)
            + (2 * sideStations.Count)
            + 1);

        shell.Add(new Coordinate(domain.MinX, domain.MinY));
        foreach (var x in bottomStations.Skip(1))
        {
            shell.Add(new Coordinate(x, domain.MinY));
        }

        foreach (var y in sideStations.Skip(1))
        {
            shell.Add(new Coordinate(domain.MaxX, y));
        }

        foreach (var x in bottomStations
            .Take(bottomStations.Count - 1)
            .Reverse()
            .Skip(1))
        {
            shell.Add(new Coordinate(x, domain.MaxY));
        }

        foreach (var y in sideStations
            .Take(sideStations.Count - 1)
            .Reverse()
            .Skip(1))
        {
            shell.Add(new Coordinate(domain.MinX, y));
        }

        shell.Add(new Coordinate(domain.MinX, domain.MinY));
        return shell.ToArray();
    }

    private static IReadOnlyList<Coordinate> CreateSparseConformingOuterCoreSites(
        FarfieldDomain domain,
        IReadOnlyList<OuterCoreTransitionMesh> outerCoreTransitions,
        MeshSizingField sizing,
        Polygon corePolygon,
        CancellationToken cancellationToken)
    {
        var sites = new List<Coordinate>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var localGuideSpacing = ResolveOuterCoreGuideSpacing(sizing);

        foreach (var transition in outerCoreTransitions)
        {
            AddSampledHoleBufferSites(
                sites,
                seen,
                corePolygon,
                transition.OuterLoop,
                localGuideSpacing,
                maximumSampleCount: 160);
            AddSampledWakeFlankGuideSites(
                sites,
                seen,
                corePolygon,
                transition,
                sizing,
                domain);
        }

        var backgroundSpacing = Math.Max(
            sizing.Wake.CrossStreamCellSize * 24.0,
            Math.Max(
                sizing.Wake.StreamwiseCellSize * 16.0,
                sizing.BaseCellSize * 48.0));
        var xStations = BuildInteriorAxisStations(domain.MinX, domain.MaxX, backgroundSpacing);
        var yStations = BuildInteriorAxisStations(domain.MinY, domain.MaxY, backgroundSpacing);
        foreach (var y in yStations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var x in xStations)
            {
                TryAddSite(sites, seen, corePolygon, x, y);
            }
        }

        return sites;
    }

    private static double ResolveOuterCoreShellSpacing(FarfieldDomain domain, MeshSizingField sizing)
    {
        var dominantExtent = Math.Max(domain.MaxX - domain.MinX, domain.MaxY - domain.MinY);
        return Math.Max(
            dominantExtent / 48.0,
            Math.Max(
                sizing.BaseCellSize * 24.0,
                Math.Max(
                    sizing.Wake.CrossStreamCellSize * 10.0,
                    sizing.Wake.StreamwiseCellSize * 14.0)));
    }

    private static IReadOnlyList<double> BuildAxisStations(double min, double max, double targetSpacing)
    {
        var extent = max - min;
        var intervalCount = Math.Max(1, (int)Math.Ceiling(extent / Math.Max(targetSpacing, CoordinateTolerance)));
        return Enumerable.Range(0, intervalCount + 1)
            .Select(index => min + ((extent * index) / intervalCount))
            .ToArray();
    }

    private static IReadOnlyList<Coordinate> CreateOuterCoreSites(
        FarfieldDomain domain,
        IReadOnlyList<OuterCoreTransitionMesh> outerCoreTransitions,
        MeshSizingField sizing,
        Polygon corePolygon,
        CancellationToken cancellationToken,
        double? backgroundSpacingOverride = null,
        bool aggressiveWakeGuides = false)
    {
        var sites = new List<Coordinate>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var localGuideSpacing = ResolveOuterCoreGuideSpacing(sizing);

        foreach (var transition in outerCoreTransitions)
        {
            foreach (var point in transition.OuterLoop)
            {
                TryAddSite(sites, seen, corePolygon, point.X, point.Y);
            }

            AddHoleBufferSites(sites, seen, corePolygon, transition.OuterLoop, localGuideSpacing);
            AddHoleBufferSites(sites, seen, corePolygon, transition.OuterLoop, localGuideSpacing * 2.0);
            AddHoleBufferSites(sites, seen, corePolygon, transition.OuterLoop, localGuideSpacing * 3.0);
            AddHoleBufferSites(sites, seen, corePolygon, transition.OuterLoop, localGuideSpacing * 4.0);
            AddWakeFlankGuideSites(sites, seen, corePolygon, transition, sizing, domain, aggressiveWakeGuides);
        }

        var backgroundSpacing = backgroundSpacingOverride ?? Math.Max(sizing.BaseCellSize * 2.8, sizing.Wake.CrossStreamCellSize * 2.0);
        var xStations = BuildInteriorAxisStations(domain.MinX, domain.MaxX, backgroundSpacing);
        var yStations = BuildInteriorAxisStations(domain.MinY, domain.MaxY, backgroundSpacing);

        foreach (var x in xStations)
        {
            TryAddSite(sites, seen, corePolygon, x, domain.MinY);
            TryAddSite(sites, seen, corePolygon, x, domain.MaxY);
        }

        foreach (var y in yStations)
        {
            TryAddSite(sites, seen, corePolygon, domain.MinX, y);
            TryAddSite(sites, seen, corePolygon, domain.MaxX, y);
        }

        foreach (var y in yStations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var x in xStations)
            {
                TryAddSite(sites, seen, corePolygon, x, y);
            }
        }

        return sites;
    }

    private static IReadOnlyList<Coordinate> CreateLegacyOuterCoreSites(
        FarfieldDomain domain,
        IReadOnlyList<OuterCoreTransitionMesh> outerCoreTransitions,
        MeshSizingField sizing,
        Polygon corePolygon,
        CancellationToken cancellationToken)
    {
        var sites = new List<Coordinate>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var localGuideSpacing = ResolveOuterCoreGuideSpacing(sizing);

        foreach (var transition in outerCoreTransitions)
        {
            foreach (var point in transition.OuterLoop)
            {
                TryAddSite(sites, seen, corePolygon, point.X, point.Y);
            }

            AddHoleBufferSites(sites, seen, corePolygon, transition.OuterLoop, localGuideSpacing);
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

    private static IReadOnlyList<double> BuildInteriorAxisStations(double min, double max, double targetSpacing)
    {
        var extent = max - min;
        if (extent <= CoordinateTolerance)
        {
            return [];
        }

        var intervalCount = Math.Max(1, (int)Math.Ceiling(extent / Math.Max(targetSpacing, CoordinateTolerance)));
        var fittedSpacing = extent / intervalCount;
        if (fittedSpacing <= CoordinateTolerance)
        {
            return [];
        }

        var stations = new List<double>(Math.Max(0, intervalCount - 1));
        for (var intervalIndex = 1; intervalIndex < intervalCount; intervalIndex++)
        {
            stations.Add(min + (intervalIndex * fittedSpacing));
        }

        return stations;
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

    private static void AddSampledHoleBufferSites(
        ICollection<Coordinate> sites,
        ISet<string> seen,
        Polygon corePolygon,
        IReadOnlyList<SolverPoint> holeLoop,
        double offsetDistance,
        int maximumSampleCount)
    {
        if (holeLoop.Count < 3)
        {
            return;
        }

        var sampledIndices = BuildLoopSampleIndices(holeLoop.Count, maximumSampleCount);
        var orientationSign = Math.Sign(ComputeSignedArea(holeLoop));
        for (var sampleIndex = 0; sampleIndex < sampledIndices.Length; sampleIndex++)
        {
            var currentIndex = sampledIndices[sampleIndex];
            var nextIndex = sampledIndices[(sampleIndex + 1) % sampledIndices.Length];
            var previous = holeLoop[(currentIndex + holeLoop.Count - 1) % holeLoop.Count];
            var start = holeLoop[currentIndex];
            var end = holeLoop[nextIndex];

            var vertexDirection = ComputeOutwardUnitNormal(previous, start, orientationSign);
            var nextDirection = ComputeOutwardUnitNormal(start, holeLoop[(currentIndex + 1) % holeLoop.Count], orientationSign);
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

    private static void AddWakeFlankGuideSites(
        ICollection<Coordinate> sites,
        ISet<string> seen,
        Polygon corePolygon,
        OuterCoreTransitionMesh transition,
        MeshSizingField sizing,
        FarfieldDomain domain,
        bool aggressiveWakeGuides)
    {
        var guideOffsets = BuildWakeGuideOffsets(transition, sizing, domain, aggressiveWakeGuides);
        AddWakeBoundaryGuideSites(
            sites,
            seen,
            corePolygon,
            transition.OuterLoop,
            transition.LowerWakeBoundaryStartIndex,
            transition.LowerWakeBoundaryCount,
            -1.0,
            guideOffsets);
        AddWakeBoundaryGuideSites(
            sites,
            seen,
            corePolygon,
            transition.OuterLoop,
            transition.UpperWakeBoundaryStartIndex,
            transition.UpperWakeBoundaryCount,
            1.0,
            guideOffsets);
    }

    private static void AddSampledWakeFlankGuideSites(
        ICollection<Coordinate> sites,
        ISet<string> seen,
        Polygon corePolygon,
        OuterCoreTransitionMesh transition,
        MeshSizingField sizing,
        FarfieldDomain domain)
    {
        var guideOffsets = BuildWakeGuideOffsets(transition, sizing, domain, aggressiveWakeGuides: false);
        AddSampledWakeBoundaryGuideSites(
            sites,
            seen,
            corePolygon,
            transition.OuterLoop,
            transition.LowerWakeBoundaryStartIndex,
            transition.LowerWakeBoundaryCount,
            -1.0,
            guideOffsets,
            maximumSampleCount: 72);
        AddSampledWakeBoundaryGuideSites(
            sites,
            seen,
            corePolygon,
            transition.OuterLoop,
            transition.UpperWakeBoundaryStartIndex,
            transition.UpperWakeBoundaryCount,
            1.0,
            guideOffsets,
            maximumSampleCount: 72);
    }

    private static IReadOnlyList<double> BuildWakeGuideOffsets(
        OuterCoreTransitionMesh transition,
        MeshSizingField sizing,
        FarfieldDomain domain,
        bool aggressiveWakeGuides)
    {
        var localGuideSpacing = ResolveOuterCoreGuideSpacing(sizing);
        var offsets = new List<double>
        {
            localGuideSpacing * 2.0,
            localGuideSpacing * 4.0,
            localGuideSpacing * 6.0,
        };
        if (!aggressiveWakeGuides)
        {
            return offsets;
        }

        var upperBoundaryY = transition.OuterLoop[transition.UpperWakeBoundaryStartIndex].Y;
        var lowerBoundaryY = transition.OuterLoop[transition.LowerWakeBoundaryStartIndex].Y;
        var maximumGuideOffset = Math.Max(
            domain.MaxY - upperBoundaryY,
            lowerBoundaryY - domain.MinY) * 0.9;
        var offset = Math.Max(
            sizing.Wake.CrossStreamCellSize * 1.5,
            localGuideSpacing * 8.0);
        while (offset < maximumGuideOffset - CoordinateTolerance)
        {
            offsets.Add(offset);
            offset *= 1.8;
        }

        return offsets
            .DistinctBy(value => Math.Round(value, 12))
            .OrderBy(value => value)
            .ToArray();
    }

    private static double ResolveOuterCoreGuideSpacing(MeshSizingField sizing)
    {
        return Math.Max(
            sizing.Wake.CrossStreamCellSize * 4.0,
            Math.Max(
                sizing.WallTransition.TargetThickness * 1.5,
                sizing.Surface.BandThickness * 0.35));
    }

    private static void AddWakeBoundaryGuideSites(
        ICollection<Coordinate> sites,
        ISet<string> seen,
        Polygon corePolygon,
        IReadOnlyList<SolverPoint> outerLoop,
        int startIndex,
        int count,
        double outwardSign,
        IReadOnlyList<double> guideOffsets)
    {
        if (count < 3)
        {
            return;
        }

        var interiorIndices = Enumerable.Range(startIndex + 1, count - 2).ToArray();
        if (interiorIndices.Length == 0)
        {
            return;
        }

        var baseY = interiorIndices.Average(index => outerLoop[index].Y);
        foreach (var index in interiorIndices)
        {
            foreach (var offsetDistance in guideOffsets)
            {
                TryAddSite(
                    sites,
                    seen,
                    corePolygon,
                    outerLoop[index].X,
                    baseY + (outwardSign * offsetDistance));
            }
        }
    }

    private static void AddSampledWakeBoundaryGuideSites(
        ICollection<Coordinate> sites,
        ISet<string> seen,
        Polygon corePolygon,
        IReadOnlyList<SolverPoint> outerLoop,
        int startIndex,
        int count,
        double outwardSign,
        IReadOnlyList<double> guideOffsets,
        int maximumSampleCount)
    {
        if (count < 3)
        {
            return;
        }

        var interiorIndices = Enumerable.Range(startIndex + 1, count - 2).ToArray();
        if (interiorIndices.Length == 0)
        {
            return;
        }

        var sampledIndices = SampleOrderedIndices(interiorIndices, maximumSampleCount);
        var baseY = sampledIndices.Average(index => outerLoop[index].Y);
        foreach (var index in sampledIndices)
        {
            foreach (var offsetDistance in guideOffsets)
            {
                TryAddSite(
                    sites,
                    seen,
                    corePolygon,
                    outerLoop[index].X,
                    baseY + (outwardSign * offsetDistance));
            }
        }
    }

    private static int[] BuildLoopSampleIndices(int count, int maximumSampleCount)
    {
        if (count <= 0)
        {
            return [];
        }

        if (count <= maximumSampleCount)
        {
            return Enumerable.Range(0, count).ToArray();
        }

        var stride = (int)Math.Ceiling(count / (double)maximumSampleCount);
        var indices = Enumerable.Range(0, count)
            .Where(index => index % stride == 0)
            .ToList();
        if (indices.Count == 0 || indices[0] != 0)
        {
            indices.Insert(0, 0);
        }

        return indices.ToArray();
    }

    private static int[] SampleOrderedIndices(IReadOnlyList<int> indices, int maximumSampleCount)
    {
        if (indices.Count <= maximumSampleCount)
        {
            return indices.ToArray();
        }

        var stride = (int)Math.Ceiling(indices.Count / (double)maximumSampleCount);
        return Enumerable.Range(0, indices.Count)
            .Where(offset => offset % stride == 0)
            .Select(offset => indices[offset])
            .ToArray();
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
        var maximumMergeEdgeLength = Math.Max(
            sizing.BaseCellSize * 12.0,
            Math.Max(
                sizing.Wake.CrossStreamCellSize * 6.0,
                sizing.SectionReferenceChord * 0.9));
        const double poorOrthogonalityThreshold = 0.20;
        for (var pass = 0; pass < 4; pass++)
        {
            var analyses = working
                .Select(AnalyzeCellDefinition)
                .ToArray();
            var edgeMap = BuildCellEdgeMap(working);
            var poorOrthogonalityByCell = IdentifyPoorOrthogonalityCells(working, edgeMap, poorOrthogonalityThreshold);
            var consumed = new bool[working.Count];
            var mergedAny = false;
            var next = new List<CellDefinition>(working.Count);

            var candidates = Enumerable.Range(0, working.Count)
                .Where(index => analyses[index].MaximumEdgeLength <= maximumMergeEdgeLength
                    && (((working[index].Points.Count == 3)
                            && (analyses[index].MinimumCornerAngleDegrees < 12.0
                                || analyses[index].AspectRatio > 30.0))
                        || poorOrthogonalityByCell[index]
                        || analyses[index].MinimumCornerAngleDegrees < 3.5
                        || analyses[index].AspectRatio > 40.0))
                .OrderBy(index => analyses[index].MinimumCornerAngleDegrees)
                .ThenByDescending(index => analyses[index].AspectRatio)
                .ToArray();

            foreach (var candidateIndex in candidates)
            {
                if (consumed[candidateIndex])
                {
                    continue;
                }

                var merged = TryMergeCandidate(
                    candidateIndex,
                    working,
                    analyses,
                    edgeMap,
                    consumed,
                    maximumMergeEdgeLength,
                    poorOrthogonalityByCell[candidateIndex]);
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
        double maximumMergeEdgeLength,
        bool prioritizeOrthogonalityRepair)
    {
        var candidate = cells[candidateIndex];
        var candidateHasSevereAngle = analyses[candidateIndex].MinimumCornerAngleDegrees < 3.5;
        var candidateHasSevereAspect = analyses[candidateIndex].AspectRatio > 40.0;
        var preferAspectReduction = !candidateHasSevereAngle && candidateHasSevereAspect;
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
            var allowPolygonNeighbor = neighbor.Points.Count != 3
                && (candidateHasSevereAngle || candidateHasSevereAspect);
            if (neighbor.Points.Count != 3 && !allowPolygonNeighbor)
            {
                continue;
            }
            if (analyses[neighborReference.CellIndex].MaximumEdgeLength > maximumMergeEdgeLength)
            {
                continue;
            }

            var mergedCell = allowPolygonNeighbor
                ? TryBuildMergedPolygonCell(candidate, neighbor)
                : TryBuildMergedCell(candidate, neighbor);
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
            if (allowPolygonNeighbor)
            {
                var maximumAllowedAspect = candidateHasSevereAspect
                    ? analyses[candidateIndex].AspectRatio * 0.65
                    : Math.Max(analyses[candidateIndex].AspectRatio, analyses[neighborReference.CellIndex].AspectRatio) * 1.35;
                var minimumAcceptedAngle = candidateHasSevereAngle
                    ? Math.Max(8.0, baselineAngle + 5.0)
                    : Math.Max(8.0, baselineAngle - 0.25);
                if (mergedAnalysis.MinimumCornerAngleDegrees < minimumAcceptedAngle
                    || mergedAnalysis.AspectRatio > maximumAllowedAspect)
                {
                    continue;
                }
            }
            else if (prioritizeOrthogonalityRepair)
            {
                var aspectLimit = Math.Max(analyses[candidateIndex].AspectRatio, analyses[neighborReference.CellIndex].AspectRatio) * 2.5;
                if (mergedAnalysis.MinimumCornerAngleDegrees < 3.5 || mergedAnalysis.AspectRatio > aspectLimit)
                {
                    continue;
                }
            }
            else if (mergedAnalysis.MinimumCornerAngleDegrees <= baselineAngle + 0.01)
            {
                continue;
            }

            var replaceBest = best is null;
            var bestAnalysis = best?.Analysis;
            if (!replaceBest && preferAspectReduction)
            {
                replaceBest = mergedAnalysis.AspectRatio < bestAnalysis!.AspectRatio - CoordinateTolerance
                    || (Math.Abs(mergedAnalysis.AspectRatio - bestAnalysis.AspectRatio) <= CoordinateTolerance
                        && mergedAnalysis.MinimumCornerAngleDegrees > bestAnalysis.MinimumCornerAngleDegrees);
            }
            else if (!replaceBest)
            {
                replaceBest = mergedAnalysis.MinimumCornerAngleDegrees > bestAnalysis!.MinimumCornerAngleDegrees
                    || (Math.Abs(mergedAnalysis.MinimumCornerAngleDegrees - bestAnalysis.MinimumCornerAngleDegrees) <= CoordinateTolerance
                        && mergedAnalysis.AspectRatio < bestAnalysis.AspectRatio);
            }

            if (replaceBest)
            {
                best = new MergedCellCandidate(neighborReference.CellIndex, mergedCell, mergedAnalysis);
            }
        }

        return best;
    }

    private static bool[] IdentifyPoorOrthogonalityCells(
        IReadOnlyList<CellDefinition> cells,
        IReadOnlyDictionary<string, IReadOnlyList<CellEdgeReference>> edgeMap,
        double threshold)
    {
        var poorCells = new bool[cells.Count];
        var centroids = cells
            .Select(cell => SolverCellGeometry.ComputeCentroid(cell.Points))
            .ToArray();

        foreach (var references in edgeMap.Values)
        {
            if (references.Count != 2)
            {
                continue;
            }

            var leftReference = references[0];
            var rightReference = references[1];
            var leftCell = cells[leftReference.CellIndex];
            var start = leftCell.Points[leftReference.EdgeIndex];
            var end = leftCell.Points[(leftReference.EdgeIndex + 1) % leftCell.Points.Count];
            var orthogonality = MeasureFaceOrthogonality(
                centroids[leftReference.CellIndex],
                centroids[rightReference.CellIndex],
                start,
                end);
            if (orthogonality >= threshold)
            {
                continue;
            }

            poorCells[leftReference.CellIndex] = true;
            poorCells[rightReference.CellIndex] = true;
        }

        return poorCells;
    }

    private static IReadOnlyList<CellDefinition> RepairFluidOrthogonality(
        IReadOnlyList<CellDefinition> cells,
        MeshSizingField sizing)
    {
        var working = cells.ToList();
        var maximumMergeEdgeLength = Math.Max(sizing.BaseCellSize * 12.0, sizing.Wake.CrossStreamCellSize * 6.0);
        const double rejectThreshold = 0.045;

        for (var pass = 0; pass < 2; pass++)
        {
            var analyses = working
                .Select(AnalyzeCellDefinition)
                .ToArray();
            var edgeMap = BuildCellEdgeMap(working);
            var centroids = working
                .Select(cell => SolverCellGeometry.ComputeCentroid(cell.Points))
                .ToArray();
            var poorFaces = edgeMap.Values
                .Where(references => references.Count == 2)
                .Select(references =>
                {
                    var leftReference = references[0];
                    var rightReference = references[1];
                    var leftCell = working[leftReference.CellIndex];
                    var start = leftCell.Points[leftReference.EdgeIndex];
                    var end = leftCell.Points[(leftReference.EdgeIndex + 1) % leftCell.Points.Count];
                    return new
                    {
                        LeftCellIndex = leftReference.CellIndex,
                        RightCellIndex = rightReference.CellIndex,
                        Orthogonality = MeasureFaceOrthogonality(
                            centroids[leftReference.CellIndex],
                            centroids[rightReference.CellIndex],
                            start,
                            end),
                    };
                })
                .Where(face => face.Orthogonality < rejectThreshold)
                .OrderBy(face => face.Orthogonality)
                .ToArray();
            if (poorFaces.Length == 0)
            {
                return working;
            }

            var consumed = new bool[working.Count];
            var next = new List<CellDefinition>(working.Count);
            var mergedAny = false;

            foreach (var face in poorFaces)
            {
                if (consumed[face.LeftCellIndex] || consumed[face.RightCellIndex])
                {
                    continue;
                }

                var mergedCell = TryBuildMergedPolygonCell(working[face.LeftCellIndex], working[face.RightCellIndex]);
                if (mergedCell is null)
                {
                    continue;
                }

                var mergedAnalysis = AnalyzeCellDefinition(mergedCell);
                var aspectLimit = Math.Max(analyses[face.LeftCellIndex].AspectRatio, analyses[face.RightCellIndex].AspectRatio) * 2.5;
                if (mergedAnalysis.MaximumEdgeLength > maximumMergeEdgeLength
                    || mergedAnalysis.MinimumCornerAngleDegrees < 3.5
                    || mergedAnalysis.AspectRatio > aspectLimit)
                {
                    continue;
                }

                consumed[face.LeftCellIndex] = true;
                consumed[face.RightCellIndex] = true;
                next.Add(mergedCell);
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

    private static double MeasureFaceOrthogonality(
        SolverPoint leftCentroid,
        SolverPoint rightCentroid,
        SolverPoint faceStart,
        SolverPoint faceEnd)
    {
        var faceVectorX = faceEnd.X - faceStart.X;
        var faceVectorY = faceEnd.Y - faceStart.Y;
        var centerVectorX = rightCentroid.X - leftCentroid.X;
        var centerVectorY = rightCentroid.Y - leftCentroid.Y;
        var normalX = -faceVectorY;
        var normalY = faceVectorX;
        var denominator = Math.Max(
            CoordinateTolerance,
            Math.Sqrt((normalX * normalX) + (normalY * normalY)) * Math.Sqrt((centerVectorX * centerVectorX) + (centerVectorY * centerVectorY)));
        return Math.Abs((normalX * centerVectorX) + (normalY * centerVectorY)) / denominator;
    }

    private static MergedCellCandidate? TryMergeBoundaryLayerCandidate(
        int candidateIndex,
        IReadOnlyList<CellDefinition> cells,
        IReadOnlyList<CellDefinitionAnalysis> analyses,
        IReadOnlyDictionary<string, IReadOnlyList<CellEdgeReference>> edgeMap,
        IReadOnlyList<bool> consumed,
        double maximumMergeEdgeLength)
    {
        MergedCellCandidate? best = null;
        var candidate = cells[candidateIndex];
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
            if (neighbor.CellType != SolverCellType.BoundaryLayer
                || HasBoundaryType(neighbor, SolverBoundaryType.Wall))
            {
                continue;
            }

            var mergedCell = TryBuildMergedPolygonCell(candidate, neighbor);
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
            var minimumImprovement = baselineAngle < 0.5 ? 0.01 : 0.10;
            if (mergedAnalysis.MinimumCornerAngleDegrees <= baselineAngle + minimumImprovement)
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
        var merged = TryBuildMergedPolygonCell(left, right);
        if (merged is null || merged.Points.Count != 4)
        {
            return null;
        }

        return merged with
        {
            CellType = SolverCellType.Fluid,
        };
    }

    private static CellDefinition SplitCellEdgesAlongBoundaryChains(
        CellDefinition cell,
        STRtree<PointIndexEntry> pointIndex)
    {
        var splitAny = false;
        var points = new List<SolverPoint> { cell.Points[0] };
        var boundaries = new List<BoundaryDescriptor?>(cell.EdgeBoundaries.Count);

        for (var edgeIndex = 0; edgeIndex < cell.Points.Count; edgeIndex++)
        {
            var start = cell.Points[edgeIndex];
            var end = cell.Points[(edgeIndex + 1) % cell.Points.Count];
            var splitPoints = QuerySplitPointsOnSegment(start, end, pointIndex);
            if (splitPoints.Count > 0)
            {
                splitAny = true;
            }

            foreach (var point in splitPoints)
            {
                boundaries.Add(cell.EdgeBoundaries[edgeIndex]);
                if (!PointsEqual(points[^1], point))
                {
                    points.Add(point);
                }
            }

            boundaries.Add(cell.EdgeBoundaries[edgeIndex]);
            var closesLoop = edgeIndex == cell.Points.Count - 1 && PointsEqual(end, cell.Points[0]);
            if (!closesLoop && !PointsEqual(points[^1], end))
            {
                points.Add(end);
            }
        }

        if (!splitAny || points.Count == cell.Points.Count)
        {
            return NormalizeCellDefinition(cell);
        }

        return NormalizeCellDefinition(new CellDefinition(cell.CellType, points, boundaries));
    }

    private static STRtree<PointIndexEntry> BuildConformingPointIndex(
        IReadOnlyList<CellDefinition> cells,
        IReadOnlyList<IReadOnlyList<SolverPoint>> boundaryChains)
    {
        var tree = new STRtree<PointIndexEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var cell in cells)
        {
            foreach (var point in cell.Points)
            {
                AddIndexedPoint(tree, seen, point);
            }
        }

        foreach (var chain in boundaryChains)
        {
            foreach (var point in chain)
            {
                AddIndexedPoint(tree, seen, point);
            }
        }

        tree.Build();
        return tree;
    }

    private static void AddIndexedPoint(
        STRtree<PointIndexEntry> tree,
        ISet<string> seen,
        SolverPoint point)
    {
        var key = CreatePointKey(point);
        if (!seen.Add(key))
        {
            return;
        }

        tree.Insert(new Envelope(point.X, point.X, point.Y, point.Y), new PointIndexEntry(point, key));
    }

    private static IReadOnlyList<SolverPoint> QuerySplitPointsOnSegment(
        SolverPoint start,
        SolverPoint end,
        STRtree<PointIndexEntry> pointIndex)
    {
        var tolerance = 1.0e-8 * Math.Max(
            1.0,
            Math.Max(
                Math.Abs(start.X - end.X),
                Math.Abs(start.Y - end.Y)));
        var envelope = new Envelope(
            Math.Min(start.X, end.X) - tolerance,
            Math.Max(start.X, end.X) + tolerance,
            Math.Min(start.Y, end.Y) - tolerance,
            Math.Max(start.Y, end.Y) + tolerance);

        return pointIndex.Query(envelope)
            .Where(candidate => PointLiesOnSegment(candidate.Point, start, end))
            .Select(candidate => new
            {
                candidate.Point,
                Projection = ComputeSegmentProjection(candidate.Point, start, end),
                candidate.Key,
            })
            .Where(candidate => candidate.Projection > 1.0e-9 && candidate.Projection < 1.0 - 1.0e-9)
            .DistinctBy(candidate => candidate.Key)
            .OrderBy(candidate => candidate.Projection)
            .Select(candidate => candidate.Point)
            .ToArray();
    }

    private static double ComputeSegmentProjection(SolverPoint point, SolverPoint start, SolverPoint end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var lengthSquared = Math.Max(CoordinateTolerance, (dx * dx) + (dy * dy));
        return (((point.X - start.X) * dx) + ((point.Y - start.Y) * dy)) / lengthSquared;
    }

    private static IReadOnlyList<SolverPoint> FindBoundaryChainSplitPoints(
        SolverPoint start,
        SolverPoint end,
        IReadOnlyList<IReadOnlyList<SolverPoint>> boundaryChains,
        IReadOnlyDictionary<string, IReadOnlyList<BoundaryChainOccurrence>> pointOccurrences)
    {
        var startKey = CreatePointKey(start);
        var endKey = CreatePointKey(end);
        if (!pointOccurrences.TryGetValue(startKey, out var startOccurrences)
            || !pointOccurrences.TryGetValue(endKey, out var endOccurrences))
        {
            return [];
        }

        IReadOnlyList<SolverPoint> best = [];
        foreach (var startOccurrence in startOccurrences)
        {
            foreach (var endOccurrence in endOccurrences)
            {
                if (startOccurrence.ChainIndex != endOccurrence.ChainIndex
                    || startOccurrence.PointIndex == endOccurrence.PointIndex)
                {
                    continue;
                }

                var chain = boundaryChains[startOccurrence.ChainIndex];
                var forward = CollectSplitPointsOnBoundaryPath(chain, startOccurrence.PointIndex, endOccurrence.PointIndex, forward: true, start, end);
                if (forward.Count > best.Count)
                {
                    best = forward;
                }

                var backward = CollectSplitPointsOnBoundaryPath(chain, startOccurrence.PointIndex, endOccurrence.PointIndex, forward: false, start, end);
                if (backward.Count > best.Count)
                {
                    best = backward;
                }
            }
        }

        return best;
    }

    private static IReadOnlyList<SolverPoint> CollectSplitPointsOnBoundaryPath(
        IReadOnlyList<SolverPoint> chain,
        int startIndex,
        int endIndex,
        bool forward,
        SolverPoint segmentStart,
        SolverPoint segmentEnd)
    {
        var points = new List<SolverPoint>();
        var count = chain.Count;
        var index = startIndex;
        while (true)
        {
            index = forward
                ? ((index + 1) % count)
                : ((index + count - 1) % count);
            if (index == endIndex)
            {
                break;
            }

            var point = chain[index];
            if (!PointLiesOnSegment(point, segmentStart, segmentEnd))
            {
                return [];
            }

            points.Add(point);
        }

        return points;
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<BoundaryChainOccurrence>> BuildBoundaryChainPointMap(
        IReadOnlyList<IReadOnlyList<SolverPoint>> boundaryChains)
    {
        var map = new Dictionary<string, List<BoundaryChainOccurrence>>(StringComparer.Ordinal);
        for (var chainIndex = 0; chainIndex < boundaryChains.Count; chainIndex++)
        {
            var chain = boundaryChains[chainIndex];
            for (var pointIndex = 0; pointIndex < chain.Count; pointIndex++)
            {
                var key = CreatePointKey(chain[pointIndex]);
                if (!map.TryGetValue(key, out var occurrences))
                {
                    occurrences = [];
                    map[key] = occurrences;
                }

                occurrences.Add(new BoundaryChainOccurrence(chainIndex, pointIndex));
            }
        }

        return map.ToDictionary(entry => entry.Key, entry => (IReadOnlyList<BoundaryChainOccurrence>)entry.Value);
    }

    private static bool PointLiesOnSegment(SolverPoint point, SolverPoint start, SolverPoint end)
    {
        if (PointsEqual(point, start) || PointsEqual(point, end))
        {
            return false;
        }

        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var lengthSquared = (dx * dx) + (dy * dy);
        if (lengthSquared <= CoordinateTolerance)
        {
            return false;
        }

        var tx = point.X - start.X;
        var ty = point.Y - start.Y;
        var cross = Math.Abs((tx * dy) - (ty * dx));
        var tolerance = 1.0e-8 * Math.Max(1.0, Math.Sqrt(lengthSquared));
        if (cross > tolerance)
        {
            return false;
        }

        var projection = ((tx * dx) + (ty * dy)) / lengthSquared;
        return projection > 1.0e-9 && projection < 1.0 - 1.0e-9;
    }

    private static CellDefinition? TryBuildMergedPolygonCell(CellDefinition left, CellDefinition right)
    {
        var leftEdges = EnumerateCellEdges(left);
        var rightEdges = EnumerateCellEdges(right);
        var sharedKeys = leftEdges
            .Select(edge => edge.Key)
            .Intersect(rightEdges.Select(edge => edge.Key), StringComparer.Ordinal)
            .ToArray();
        if (sharedKeys.Length != 1)
        {
            return null;
        }

        var sharedKey = sharedKeys[0];
        var boundaryEdges = leftEdges
            .Concat(rightEdges)
            .Where(edge => edge.Key != sharedKey)
            .ToArray();
        var mergedLoop = TryBuildMergedEdgeLoop(boundaryEdges);
        if (mergedLoop is null || mergedLoop.Count < 4 || mergedLoop.Count > 10)
        {
            return null;
        }

        var mergedCell = NormalizeCellDefinition(new CellDefinition(
            left.CellType,
            mergedLoop.Select(edge => edge.Start).ToArray(),
            mergedLoop.Select(edge => edge.Boundary).ToArray()));
        if (mergedCell.Points.Count < 4
            || mergedCell.Points.Count > 10
            || !CreatesValidPolygon(mergedCell.Points))
        {
            return null;
        }

        return mergedCell;
    }

    private static IReadOnlyList<CellLoopEdge>? TryBuildMergedEdgeLoop(IReadOnlyList<CellLoopEdge> edges)
    {
        var remaining = edges.ToList();
        if (remaining.Count == 0)
        {
            return null;
        }

        var ordered = new List<CellLoopEdge>(remaining.Count)
        {
            remaining[0]
        };
        remaining.RemoveAt(0);

        while (remaining.Count > 0)
        {
            var currentEnd = ordered[^1].End;
            var nextIndex = remaining.FindIndex(edge =>
                PointsEqual(edge.Start, currentEnd)
                || PointsEqual(edge.End, currentEnd));
            if (nextIndex < 0)
            {
                return null;
            }

            var next = remaining[nextIndex];
            if (PointsEqual(next.End, currentEnd))
            {
                next = ReverseCellLoopEdge(next);
            }

            ordered.Add(next);
            remaining.RemoveAt(nextIndex);
        }

        return PointsEqual(ordered[0].Start, ordered[^1].End)
            ? ordered
            : null;
    }

    private static CellLoopEdge ReverseCellLoopEdge(CellLoopEdge edge)
    {
        return new CellLoopEdge(edge.End, edge.Start, edge.Key, edge.Boundary);
    }

    private static IReadOnlyList<CellLoopEdge> EnumerateCellEdges(CellDefinition cell)
    {
        var edges = new CellLoopEdge[cell.Points.Count];
        for (var edgeIndex = 0; edgeIndex < cell.Points.Count; edgeIndex++)
        {
            var start = cell.Points[edgeIndex];
            var end = cell.Points[(edgeIndex + 1) % cell.Points.Count];
            edges[edgeIndex] = new CellLoopEdge(
                start,
                end,
                CreateUndirectedKey(start, end),
                cell.EdgeBoundaries[edgeIndex]);
        }

        return edges;
    }

    private static bool HasBoundaryType(CellDefinition cell, SolverBoundaryType boundaryType)
    {
        return cell.EdgeBoundaries.Any(boundary => boundary?.BoundaryType == boundaryType);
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

                var descriptor = definition.EdgeBoundaries[edgeIndex]
                    ?? TryCreateFarfieldBoundaryDescriptor(start, end, domain);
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

        PromoteUnclassifiedExteriorFaces(faces, boundaryBuckets);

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

    private static void PromoteUnclassifiedExteriorFaces(
        List<SolverFace> faces,
        IReadOnlyDictionary<string, BoundaryBucket> boundaryBuckets)
    {
        if (faces.Count == 0)
        {
            return;
        }

        var minX = faces.Min(face => Math.Min(face.Start.X, face.End.X));
        var maxX = faces.Max(face => Math.Max(face.Start.X, face.End.X));
        var minY = faces.Min(face => Math.Min(face.Start.Y, face.End.Y));
        var maxY = faces.Max(face => Math.Max(face.Start.Y, face.End.Y));
        var dominantExtent = Math.Max(maxX - minX, maxY - minY);
        var tolerance = Math.Max(1.0e-6, dominantExtent * 5.0e-6);

        for (var faceIndex = 0; faceIndex < faces.Count; faceIndex++)
        {
            var face = faces[faceIndex];
            if (face.RightCellId is not null || face.BoundarySegmentId is not null)
            {
                continue;
            }

            var boundarySegmentId = ResolveAssembledExteriorBoundarySegmentId(face, minX, maxX, minY, maxY, tolerance);
            if (boundarySegmentId is null)
            {
                continue;
            }

            faces[faceIndex] = face with
            {
                BoundarySegmentId = boundarySegmentId,
            };
            boundaryBuckets[boundarySegmentId].FaceIds.Add(face.Id);
        }
    }

    private static string? ResolveAssembledExteriorBoundarySegmentId(
        SolverFace face,
        double minX,
        double maxX,
        double minY,
        double maxY,
        double tolerance)
    {
        if (NearBoundaryCoordinate(face.Start.X, minX, tolerance)
            && NearBoundaryCoordinate(face.End.X, minX, tolerance))
        {
            return FarfieldSegmentIds.Left;
        }

        if (NearBoundaryCoordinate(face.Start.X, maxX, tolerance)
            && NearBoundaryCoordinate(face.End.X, maxX, tolerance))
        {
            return FarfieldSegmentIds.Right;
        }

        if (NearBoundaryCoordinate(face.Start.Y, minY, tolerance)
            && NearBoundaryCoordinate(face.End.Y, minY, tolerance))
        {
            return FarfieldSegmentIds.Bottom;
        }

        if (NearBoundaryCoordinate(face.Start.Y, maxY, tolerance)
            && NearBoundaryCoordinate(face.End.Y, maxY, tolerance))
        {
            return FarfieldSegmentIds.Top;
        }

        return null;
    }

    private static BoundaryDescriptor? TryCreateFarfieldBoundaryDescriptor(
        SolverPoint start,
        SolverPoint end,
        FarfieldDomain domain)
    {
        var boundaryTolerance = ResolveFarfieldBoundaryTolerance(domain);
        if (NearBoundaryCoordinate(start.X, domain.MinX, boundaryTolerance)
            && NearBoundaryCoordinate(end.X, domain.MinX, boundaryTolerance))
        {
            return BoundaryDescriptor.Farfield(FarfieldSegmentIds.Left);
        }

        if (NearBoundaryCoordinate(start.X, domain.MaxX, boundaryTolerance)
            && NearBoundaryCoordinate(end.X, domain.MaxX, boundaryTolerance))
        {
            return BoundaryDescriptor.Farfield(FarfieldSegmentIds.Right);
        }

        if (NearBoundaryCoordinate(start.Y, domain.MinY, boundaryTolerance)
            && NearBoundaryCoordinate(end.Y, domain.MinY, boundaryTolerance))
        {
            return BoundaryDescriptor.Farfield(FarfieldSegmentIds.Bottom);
        }

        if (NearBoundaryCoordinate(start.Y, domain.MaxY, boundaryTolerance)
            && NearBoundaryCoordinate(end.Y, domain.MaxY, boundaryTolerance))
        {
            return BoundaryDescriptor.Farfield(FarfieldSegmentIds.Top);
        }

        return null;
    }

    private static double ResolveFarfieldBoundaryTolerance(FarfieldDomain domain)
    {
        var dominantExtent = Math.Max(domain.MaxX - domain.MinX, domain.MaxY - domain.MinY);
        return Math.Max(1.0e-6, dominantExtent * 5.0e-6);
    }

    private static bool NearBoundaryCoordinate(double value, double boundaryValue, double tolerance)
    {
        return Math.Abs(value - boundaryValue) <= tolerance;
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

    private static bool PointsEqual(SolverPoint left, SolverPoint right)
    {
        return Near(left.X, right.X) && Near(left.Y, right.Y);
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

    private sealed record RingDefinition(
        IReadOnlyList<SolverPoint> Points,
        double OffsetDistance,
        IReadOnlyList<SolverPoint> ClosureColumn,
        SolverPoint UpperWakePoint,
        SolverPoint LowerWakePoint);

    private sealed record BodyLayerGrid(
        string BodyId,
        string DisplayName,
        int InputOrder,
        WakeStripRule Wake,
        IReadOnlyList<RingDefinition> Rings,
        int UpperWakeShoulderIndex,
        int LowerWakeShoulderIndex,
        IReadOnlyList<SurfaceSpan> SurfaceSpans);

    private sealed record WakeStripMesh(
        string BodyId,
        IReadOnlyList<SolverPoint> HoleLoop,
        IReadOnlyList<CellDefinition> Cells,
        int StarterColumnCount,
        int LowerWakeBoundaryStartIndex,
        int LowerWakeBoundaryCount,
        int DownstreamCapStartIndex,
        int DownstreamCapCount,
        int UpperWakeBoundaryStartIndex,
        int UpperWakeBoundaryCount);

    private sealed record OuterCoreTransitionMesh(
        string BodyId,
        IReadOnlyList<SolverPoint> OuterLoop,
        IReadOnlyList<CellDefinition> Cells,
        int LowerWakeBoundaryStartIndex,
        int LowerWakeBoundaryCount,
        int DownstreamCapStartIndex,
        int DownstreamCapCount,
        int UpperWakeBoundaryStartIndex,
        int UpperWakeBoundaryCount);

    private sealed record CellLoopEdge(
        SolverPoint Start,
        SolverPoint End,
        string Key,
        BoundaryDescriptor? Boundary);

    private sealed record BoundaryChainOccurrence(int ChainIndex, int PointIndex);

    private sealed record PointIndexEntry(SolverPoint Point, string Key);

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

    private sealed record SurfaceSpan(int StartIndex, int EndIndex);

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
