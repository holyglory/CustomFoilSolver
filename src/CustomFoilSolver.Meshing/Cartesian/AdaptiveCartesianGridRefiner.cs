using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Surface;
using CustomFoilSolver.Meshing.Sizing;

namespace CustomFoilSolver.Meshing.Cartesian;

public sealed class AdaptiveCartesianGridRefiner
{
    private const double CoordinateTolerance = 1.0e-9;

    public CartesianBackgroundGrid Refine(
        CartesianBackgroundGrid backgroundGrid,
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizing,
        double? angleOfAttackDegrees,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(backgroundGrid);
        ArgumentNullException.ThrowIfNull(surfaces);
        ArgumentNullException.ThrowIfNull(sizing);

        var bodyClassifier = CartesianBodyClassifier.Create(surfaces);
        var chainAnchors = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .Select(chain => new ChainAnchors(
                chain.LeadingEdge.X,
                chain.LeadingEdge.Y,
                chain.TrailingEdgeMidpoint.X,
                chain.TrailingEdgeMidpoint.Y))
            .ToArray();
        var wakeAngleMinimumDegrees = sizing.Adaptive.WakeAngleOfAttackMinimumDegrees;
        var wakeAngleMaximumDegrees = sizing.Adaptive.WakeAngleOfAttackMaximumDegrees;
        if (Math.Abs(wakeAngleMaximumDegrees - wakeAngleMinimumDegrees) <= 1.0e-9
            && angleOfAttackDegrees is double resolvedAngle)
        {
            wakeAngleMinimumDegrees = resolvedAngle;
            wakeAngleMaximumDegrees = resolvedAngle;
        }

        var workingCells = backgroundGrid.Cells
            .Select(cell => RefinementCell.FromBackgroundCell(backgroundGrid, cell))
            .Where(cell => bodyClassifier.ClassifyCell(cell.MinX, cell.MaxX, cell.MinY, cell.MaxY) != CartesianBodyCellRelation.Inside)
            .ToList();

        for (var depth = 0; depth < sizing.Adaptive.MaximumLocalRefinementDepth; depth++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var nextCells = new List<RefinementCell>(workingCells.Count * 2);
            var splitOccurred = false;

            foreach (var cell in workingCells)
            {
                var desiredLevel = ResolveDesiredRefinementLevel(
                    cell,
                    backgroundGrid.Domain,
                    sizing,
                    bodyClassifier,
                    chainAnchors,
                    wakeAngleMinimumDegrees,
                    wakeAngleMaximumDegrees);
                if (desiredLevel <= cell.Depth || cell.Depth >= sizing.Adaptive.MaximumLocalRefinementDepth)
                {
                    nextCells.Add(cell);
                    continue;
                }

                var splitX = 0.5 * (cell.MinX + cell.MaxX);
                var splitY = 0.5 * (cell.MinY + cell.MaxY);
                if (splitX <= cell.MinX + CoordinateTolerance
                    || splitX >= cell.MaxX - CoordinateTolerance
                    || splitY <= cell.MinY + CoordinateTolerance
                    || splitY >= cell.MaxY - CoordinateTolerance)
                {
                    nextCells.Add(cell);
                    continue;
                }

                nextCells.AddRange(SplitCell(cell, splitX, splitY, backgroundGrid.Domain)
                    .Where(child => bodyClassifier.ClassifyCell(child.MinX, child.MaxX, child.MinY, child.MaxY) != CartesianBodyCellRelation.Inside));
                splitOccurred = true;
            }

            workingCells = nextCells;
            if (!splitOccurred)
            {
                break;
            }
        }

        workingCells = RefineBodyCrossingUniformity(
            workingCells,
            backgroundGrid.Domain,
            sizing.Adaptive.MaximumLocalRefinementDepth,
            bodyClassifier);
        workingCells = workingCells
            .Where(cell => bodyClassifier.ClassifyCell(cell.MinX, cell.MaxX, cell.MinY, cell.MaxY) != CartesianBodyCellRelation.Inside)
            .ToList();

        var orderedCells = workingCells
            .OrderBy(cell => cell.MinY)
            .ThenBy(cell => cell.MinX)
            .ThenBy(cell => cell.Depth)
            .ToArray();
        var finalizedCells = orderedCells
            .Select((cell, index) => new CartesianBackgroundCell(
                index,
                cell.MinX,
                cell.MaxX,
                cell.MinY,
                cell.MaxY,
                GetBoundaryLabels(cell.MinX, cell.MaxX, cell.MinY, cell.MaxY, backgroundGrid.Domain),
                cell.SquareAddress))
            .ToArray();
        var boundarySegments = BuildBoundarySegments(finalizedCells, backgroundGrid.Domain);

        return new CartesianBackgroundGrid(
            backgroundGrid.Domain,
            backgroundGrid.CellSize,
            finalizedCells,
            boundarySegments,
            CreateGridSignature(finalizedCells, boundarySegments));
    }

    private static int ResolveDesiredRefinementLevel(
        RefinementCell cell,
        FarfieldDomain domain,
        MeshSizingField sizing,
        CartesianBodyClassifier bodyClassifier,
        IReadOnlyList<ChainAnchors> chainAnchors,
        double wakeAngleMinimumDegrees,
        double wakeAngleMaximumDegrees)
    {
        var desiredLevel = 0;
        var bodyRelation = bodyClassifier.ClassifyCell(cell.MinX, cell.MaxX, cell.MinY, cell.MaxY);
        if (bodyRelation == CartesianBodyCellRelation.Inside)
        {
            return 0;
        }

        var distanceToBody = bodyClassifier.MeasureMinimumDistanceToSurface(cell.MinX, cell.MaxX, cell.MinY, cell.MaxY);
        foreach (var band in sizing.Adaptive.BoundaryLayerBands)
        {
            var distanceThreshold = band.DistanceInReferenceChords * sizing.SectionReferenceChord;
            if (distanceToBody <= distanceThreshold + CoordinateTolerance)
            {
                desiredLevel = Math.Max(desiredLevel, band.RefinementLevel);
            }
        }

        if (bodyRelation == CartesianBodyCellRelation.Crossing)
        {
            desiredLevel = Math.Max(
                desiredLevel,
                sizing.Adaptive.BoundaryLayerBands
                    .OrderBy(band => band.DistanceInReferenceChords)
                    .ThenByDescending(band => band.RefinementLevel)
                    .First()
                    .RefinementLevel);
        }

        foreach (var anchors in chainAnchors)
        {
            var centroidX = 0.5 * (cell.MinX + cell.MaxX);
            var centroidY = 0.5 * (cell.MinY + cell.MaxY);
            var leadingEdgeDistance = Distance(centroidX, centroidY, anchors.LeadingEdgeX, anchors.LeadingEdgeY);
            if (leadingEdgeDistance <= sizing.Surface.LeadingEdgeRadius)
            {
                desiredLevel = Math.Max(desiredLevel, Math.Min(sizing.Adaptive.MaximumLocalRefinementDepth, 3));
            }

            var trailingEdgeDistance = Distance(centroidX, centroidY, anchors.TrailingEdgeX, anchors.TrailingEdgeY);
            if (trailingEdgeDistance <= sizing.Surface.TrailingEdgeRadius)
            {
                desiredLevel = Math.Max(desiredLevel, Math.Min(sizing.Adaptive.MaximumLocalRefinementDepth, 3));
            }

            var wakeLevel = ResolveWakeRefinementLevelForBounds(
                cell.MinX,
                cell.MaxX,
                cell.MinY,
                cell.MaxY,
                anchors,
                sizing,
                wakeAngleMinimumDegrees,
                wakeAngleMaximumDegrees);
            desiredLevel = Math.Max(desiredLevel, wakeLevel);
        }

        var domainHalfSpan = Math.Min(domain.Width, domain.Height) * 0.5;
        if (Math.Min(Math.Abs((0.5 * (cell.MinX + cell.MaxX)) - domain.MinX), Math.Abs(domain.MaxX - (0.5 * (cell.MinX + cell.MaxX)))) <= domainHalfSpan * 0.02)
        {
            desiredLevel = Math.Min(desiredLevel, 1);
        }

        return Math.Clamp(desiredLevel, 0, sizing.Adaptive.MaximumLocalRefinementDepth);
    }

    private static int ResolveWakeRefinementLevelForBounds(
        double minX,
        double maxX,
        double minY,
        double maxY,
        ChainAnchors anchors,
        MeshSizingField sizing,
        double wakeAngleMinimumDegrees,
        double wakeAngleMaximumDegrees)
    {
        var wakeBands = sizing.Adaptive.WakeBands
            .OrderBy(band => band.DistanceInReferenceChords)
            .ToArray();
        if (wakeBands.Length == 0)
        {
            return 0;
        }

        var desiredLevel = 0;
        var boundaryBands = sizing.Adaptive.BoundaryLayerBands
            .OrderBy(band => band.DistanceInReferenceChords)
            .ToArray();
        var outerBoundaryDistance = boundaryBands[^1].DistanceInReferenceChords * sizing.SectionReferenceChord;
        var wakeWidthScale = outerBoundaryDistance > CoordinateTolerance
            ? sizing.Wake.HalfWidth / outerBoundaryDistance
            : 1.0;

        for (var bandIndex = 0; bandIndex < wakeBands.Length; bandIndex++)
        {
            var band = wakeBands[bandIndex];
            var matchingBoundaryBand = boundaryBands[Math.Min(bandIndex, boundaryBands.Length - 1)];
            var baseHalfWidth = matchingBoundaryBand.DistanceInReferenceChords * sizing.SectionReferenceChord * wakeWidthScale;
            if (RectangleOverlapsWakeBand(
                minX,
                maxX,
                minY,
                maxY,
                anchors,
                band.DistanceInReferenceChords * sizing.SectionReferenceChord,
                Math.Max(baseHalfWidth, sizing.Surface.TrailingEdgeCellSize * 0.5),
                sizing.Adaptive.WakeSpreadAngleDegrees,
                wakeAngleMinimumDegrees,
                wakeAngleMaximumDegrees))
            {
                desiredLevel = Math.Max(desiredLevel, band.RefinementLevel);
            }
        }

        return desiredLevel;
    }

    private static IEnumerable<RefinementCell> SplitCell(
        RefinementCell cell,
        double splitX,
        double splitY,
        FarfieldDomain domain)
    {
        var nextDepth = cell.Depth + 1;
        yield return new RefinementCell(
            cell.MinX,
            splitX,
            cell.MinY,
            splitY,
            nextDepth,
            GetBoundaryLabels(cell.MinX, splitX, cell.MinY, splitY, domain),
            ResolveChildAddress(cell.SquareAddress, 0, 0));
        yield return new RefinementCell(
            splitX,
            cell.MaxX,
            cell.MinY,
            splitY,
            nextDepth,
            GetBoundaryLabels(splitX, cell.MaxX, cell.MinY, splitY, domain),
            ResolveChildAddress(cell.SquareAddress, 1, 0));
        yield return new RefinementCell(
            cell.MinX,
            splitX,
            splitY,
            cell.MaxY,
            nextDepth,
            GetBoundaryLabels(cell.MinX, splitX, splitY, cell.MaxY, domain),
            ResolveChildAddress(cell.SquareAddress, 0, 1));
        yield return new RefinementCell(
            splitX,
            cell.MaxX,
            splitY,
            cell.MaxY,
            nextDepth,
            GetBoundaryLabels(splitX, cell.MaxX, splitY, cell.MaxY, domain),
            ResolveChildAddress(cell.SquareAddress, 1, 1));
    }

    private static double Distance(double x0, double y0, double x1, double y1)
    {
        var dx = x0 - x1;
        var dy = y0 - y1;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    private static List<RefinementCell> RefineBodyCrossingUniformity(
        IReadOnlyList<RefinementCell> cells,
        FarfieldDomain domain,
        int maximumDepth,
        CartesianBodyClassifier bodyClassifier)
    {
        var working = cells.ToList();

        while (true)
        {
            var crossings = working
                .Select((cell, index) => new
                {
                    Index = index,
                    Cell = cell,
                    CrossingLength = bodyClassifier.ComputeCrossingLength(cell.MinX, cell.MaxX, cell.MinY, cell.MaxY),
                })
                .Where(entry => entry.CrossingLength > CoordinateTolerance)
                .ToArray();

            if (crossings.Length == 0)
            {
                return working;
            }

            var average = crossings.Average(entry => entry.CrossingLength);
            var standardDeviation = Math.Sqrt(crossings.Average(entry =>
            {
                var delta = entry.CrossingLength - average;
                return delta * delta;
            }));
            if (standardDeviation < average - CoordinateTolerance)
            {
                return working;
            }

            var splitTargets = crossings
                .Where(entry => entry.Cell.Depth < maximumDepth && entry.CrossingLength >= average)
                .Select(entry => entry.Index)
                .Distinct()
                .OrderBy(index => index)
                .ToArray();
            if (splitTargets.Length == 0)
            {
                return working;
            }

            var targetSet = splitTargets.ToHashSet();
            var next = new List<RefinementCell>(working.Count + (splitTargets.Length * 3));
            for (var index = 0; index < working.Count; index++)
            {
                var cell = working[index];
                if (!targetSet.Contains(index))
                {
                    next.Add(cell);
                    continue;
                }

                var splitX = 0.5 * (cell.MinX + cell.MaxX);
                var splitY = 0.5 * (cell.MinY + cell.MaxY);
                next.AddRange(SplitCell(cell, splitX, splitY, domain));
            }

            working = next;
        }
    }

    private static bool RectangleOverlapsWakeBand(
        double minX,
        double maxX,
        double minY,
        double maxY,
        ChainAnchors anchors,
        double bandDistance,
        double baseHalfWidth,
        double wakeSpreadAngleDegrees,
        double wakeAngleMinimumDegrees,
        double wakeAngleMaximumDegrees)
    {
        foreach (var angleDegrees in EnumerateWakeAngles(wakeAngleMinimumDegrees, wakeAngleMaximumDegrees))
        {
            if (RectangleOverlapsSingleWakeCorridor(
                minX,
                maxX,
                minY,
                maxY,
                anchors,
                bandDistance,
                baseHalfWidth,
                wakeSpreadAngleDegrees,
                angleDegrees))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<double> EnumerateWakeAngles(double minimumDegrees, double maximumDegrees)
    {
        if (maximumDegrees < minimumDegrees)
        {
            (minimumDegrees, maximumDegrees) = (maximumDegrees, minimumDegrees);
        }

        var span = maximumDegrees - minimumDegrees;
        if (span <= 1.0e-9)
        {
            yield return minimumDegrees;
            yield break;
        }

        var samples = Math.Max(3, Math.Min(9, (int)Math.Ceiling(span / 2.0) + 1));
        for (var sampleIndex = 0; sampleIndex < samples; sampleIndex++)
        {
            yield return minimumDegrees + (span * sampleIndex / (samples - 1.0));
        }
    }

    private static bool RectangleOverlapsSingleWakeCorridor(
        double minX,
        double maxX,
        double minY,
        double maxY,
        ChainAnchors anchors,
        double bandDistance,
        double baseHalfWidth,
        double wakeSpreadAngleDegrees,
        double angleDegrees)
    {
        var angleRadians = -angleDegrees * (Math.PI / 180.0);
        var cosTheta = Math.Cos(angleRadians);
        var sinTheta = Math.Sin(angleRadians);
        var centerX = 0.5 * (minX + maxX);
        var centerY = 0.5 * (minY + maxY);
        var halfWidthX = 0.5 * (maxX - minX);
        var halfWidthY = 0.5 * (maxY - minY);
        var dx = centerX - anchors.LeadingEdgeX;
        var dy = centerY - anchors.LeadingEdgeY;
        var centerStreamwise = (dx * cosTheta) + (dy * sinTheta);
        var centerCrossStream = (-dx * sinTheta) + (dy * cosTheta);
        var streamwiseRadius = (Math.Abs(cosTheta) * halfWidthX) + (Math.Abs(sinTheta) * halfWidthY);
        var crossStreamRadius = (Math.Abs(sinTheta) * halfWidthX) + (Math.Abs(cosTheta) * halfWidthY);
        var minimumStreamwise = centerStreamwise - streamwiseRadius;
        var maximumStreamwise = centerStreamwise + streamwiseRadius;
        if (maximumStreamwise < -CoordinateTolerance || minimumStreamwise > bandDistance + CoordinateTolerance)
        {
            return false;
        }

        var overlapMaximumStreamwise = Math.Min(bandDistance, Math.Max(0.0, maximumStreamwise));
        var allowedHalfWidth = baseHalfWidth + (overlapMaximumStreamwise * Math.Tan(wakeSpreadAngleDegrees * (Math.PI / 180.0)));
        var minimumCrossStream = centerCrossStream - crossStreamRadius;
        var maximumCrossStream = centerCrossStream + crossStreamRadius;
        return maximumCrossStream >= -allowedHalfWidth - CoordinateTolerance
            && minimumCrossStream <= allowedHalfWidth + CoordinateTolerance;
    }

    private static double ClipSegmentLengthToRectangle(
        double startX,
        double startY,
        double endX,
        double endY,
        double minX,
        double maxX,
        double minY,
        double maxY)
    {
        var dx = endX - startX;
        var dy = endY - startY;
        var t0 = 0.0;
        var t1 = 1.0;

        if (!ClipTest(-dx, startX - minX, ref t0, ref t1)
            || !ClipTest(dx, maxX - startX, ref t0, ref t1)
            || !ClipTest(-dy, startY - minY, ref t0, ref t1)
            || !ClipTest(dy, maxY - startY, ref t0, ref t1))
        {
            return 0.0;
        }

        if (t1 <= t0 + CoordinateTolerance)
        {
            return 0.0;
        }

        var clippedDx = dx * (t1 - t0);
        var clippedDy = dy * (t1 - t0);
        return Math.Sqrt((clippedDx * clippedDx) + (clippedDy * clippedDy));
    }

    private static bool ClipTest(double p, double q, ref double t0, ref double t1)
    {
        if (Math.Abs(p) <= CoordinateTolerance)
        {
            return q >= 0.0;
        }

        var ratio = q / p;
        if (p < 0.0)
        {
            if (ratio > t1)
            {
                return false;
            }

            if (ratio > t0)
            {
                t0 = ratio;
            }
        }
        else
        {
            if (ratio < t0)
            {
                return false;
            }

            if (ratio < t1)
            {
                t1 = ratio;
            }
        }

        return true;
    }

    private static IReadOnlyList<CartesianBoundaryLabel> GetBoundaryLabels(
        double minX,
        double maxX,
        double minY,
        double maxY,
        FarfieldDomain domain)
    {
        var labels = new List<CartesianBoundaryLabel>(4);
        if (Near(minX, domain.MinX))
        {
            labels.Add(CartesianBoundaryLabel.LeftFarfield);
        }

        if (Near(maxX, domain.MaxX))
        {
            labels.Add(CartesianBoundaryLabel.RightFarfield);
        }

        if (Near(minY, domain.MinY))
        {
            labels.Add(CartesianBoundaryLabel.BottomFarfield);
        }

        if (Near(maxY, domain.MaxY))
        {
            labels.Add(CartesianBoundaryLabel.TopFarfield);
        }

        return labels;
    }

    private static IReadOnlyList<CartesianBoundarySegment> BuildBoundarySegments(
        IReadOnlyList<CartesianBackgroundCell> cells,
        FarfieldDomain domain)
    {
        var segments = new List<CartesianBoundarySegment>();
        foreach (var cell in cells)
        {
            foreach (var label in cell.BoundaryLabels)
            {
                segments.Add(label switch
                {
                    CartesianBoundaryLabel.LeftFarfield => new CartesianBoundarySegment(
                        $"{label}:{cell.Id}",
                        label,
                        cell.Id,
                        new SolverPoint(domain.MinX, cell.MinY),
                        new SolverPoint(domain.MinX, cell.MaxY)),
                    CartesianBoundaryLabel.RightFarfield => new CartesianBoundarySegment(
                        $"{label}:{cell.Id}",
                        label,
                        cell.Id,
                        new SolverPoint(domain.MaxX, cell.MinY),
                        new SolverPoint(domain.MaxX, cell.MaxY)),
                    CartesianBoundaryLabel.BottomFarfield => new CartesianBoundarySegment(
                        $"{label}:{cell.Id}",
                        label,
                        cell.Id,
                        new SolverPoint(cell.MinX, domain.MinY),
                        new SolverPoint(cell.MaxX, domain.MinY)),
                    CartesianBoundaryLabel.TopFarfield => new CartesianBoundarySegment(
                        $"{label}:{cell.Id}",
                        label,
                        cell.Id,
                        new SolverPoint(cell.MinX, domain.MaxY),
                        new SolverPoint(cell.MaxX, domain.MaxY)),
                    _ => throw new ArgumentOutOfRangeException(nameof(label)),
                });
            }
        }

        return segments;
    }

    private static string CreateGridSignature(
        IEnumerable<CartesianBackgroundCell> cells,
        IEnumerable<CartesianBoundarySegment> boundarySegments)
    {
        var payload = string.Join(
            "||",
            cells.Select(cell => cell.SquareAddress is null
                ? $"cell:{cell.Id}:{cell.MinX:G17}:{cell.MaxX:G17}:{cell.MinY:G17}:{cell.MaxY:G17}:{string.Join(',', cell.BoundaryLabels)}"
                : $"cell:{cell.Id}:{cell.SquareAddress.Level}:{cell.SquareAddress.XIndex}:{cell.SquareAddress.YIndex}:{string.Join(',', cell.BoundaryLabels)}")
                .Concat(boundarySegments.Select(segment => string.Create(
                    CultureInfo.InvariantCulture,
                    $"boundary:{segment.SegmentId}:{segment.Label}:{segment.CellId}:{segment.Start.X:G17}:{segment.Start.Y:G17}:{segment.End.X:G17}:{segment.End.Y:G17}"))));

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes);
    }

    private static bool Near(double left, double right)
    {
        return Math.Abs(left - right) <= CoordinateTolerance;
    }

    private static CartesianSquareAddress? ResolveChildAddress(
        CartesianSquareAddress? parent,
        int offsetX,
        int offsetY)
    {
        if (parent is null)
        {
            return null;
        }

        return new CartesianSquareAddress(
            parent.Level + 1,
            (parent.XIndex * 2) + offsetX,
            (parent.YIndex * 2) + offsetY);
    }

    private sealed record RefinementCell(
        double MinX,
        double MaxX,
        double MinY,
        double MaxY,
        int Depth,
        IReadOnlyList<CartesianBoundaryLabel> BoundaryLabels,
        CartesianSquareAddress? SquareAddress = null)
    {
        public static RefinementCell FromBackgroundCell(CartesianBackgroundGrid grid, CartesianBackgroundCell cell)
        {
            var bounds = grid.ResolveBounds(cell);
            return new RefinementCell(
                bounds.MinX,
                bounds.MaxX,
                bounds.MinY,
                bounds.MaxY,
                Depth: cell.SquareAddress?.Level ?? 0,
                cell.BoundaryLabels,
                cell.SquareAddress);
        }
    }

    private sealed record ChainAnchors(
        double LeadingEdgeX,
        double LeadingEdgeY,
        double TrailingEdgeX,
        double TrailingEdgeY);
}
