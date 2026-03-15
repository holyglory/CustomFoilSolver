using CustomFoilSolver.Contracts;
using CustomFoilSolver.Numerics.Export;

namespace CustomFoilSolver.Visualization;

public sealed class FieldGridSampler
{
    public const int DefaultColumnCount = 96;
    public const int DefaultRowCount = 64;

    private static readonly SampledChannelDefinition[] ChannelDefinitions =
    [
        new("velocityX", "Velocity X", "m/s", cell => cell.VelocityX),
        new("velocityY", "Velocity Y", "m/s", cell => cell.VelocityY),
        new("speedMagnitude", "Speed Magnitude", "m/s", cell => cell.SpeedMagnitude),
        new("pressure", "Pressure", "Pa", cell => cell.Pressure),
        new("turbulentKineticEnergy", "Turbulent Kinetic Energy", "m2/s2", cell => cell.TurbulentKineticEnergy),
        new("turbulenceIntensityPercent", "Turbulence Intensity", "%", cell => cell.TurbulenceIntensityPercent),
        new("specificDissipationRate", "Specific Dissipation Rate", "1/s", cell => cell.SpecificDissipationRate),
    ];

    public FieldVisualizationData Sample(
        FieldExportSnapshot snapshot,
        VisualizationRequestOptions options,
        out VisualizationRealizedQuality realizedQuality)
    {
        ArgumentNullException.ThrowIfNull(options);

        realizedQuality = options.ResolveRealizedQuality();
        return Sample(snapshot, realizedQuality.ColumnCount, realizedQuality.RowCount);
    }

    public FieldVisualizationData Sample(
        FieldExportSnapshot snapshot,
        int columnCount = DefaultColumnCount,
        int rowCount = DefaultRowCount)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (columnCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(columnCount), "Column count must be positive.");
        }

        if (rowCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rowCount), "Row count must be positive.");
        }

        var bounds = ComputeBounds(snapshot.Cells);
        var focusBounds = ComputeFocusBounds(bounds, snapshot.Surfaces);
        var columnCoordinates = BuildAxisCoordinates(bounds.MinX, bounds.MaxX, columnCount, focusBounds.MinX, focusBounds.MaxX, focusQuotaFraction: 0.6);
        var rowCoordinates = BuildAxisCoordinates(bounds.MinY, bounds.MaxY, rowCount, focusBounds.MinY, focusBounds.MaxY, focusQuotaFraction: 0.7);
        var columnSpacing = columnCount == 1 ? 0.0 : (columnCoordinates[^1] - columnCoordinates[0]) / (columnCount - 1);
        var rowSpacing = rowCount == 1 ? 0.0 : (rowCoordinates[^1] - rowCoordinates[0]) / (rowCount - 1);
        var sampleCount = columnCount * rowCount;
        var coverageMask = new bool[sampleCount];
        var channelValues = ChannelDefinitions
            .Select(_ => new double?[sampleCount])
            .ToArray();
        var preparedCells = snapshot.Cells
            .Select(cell => new PreparedCell(cell))
            .ToArray();

        for (var rowIndex = 0; rowIndex < rowCount; rowIndex++)
        {
            var y = rowCoordinates[rowIndex];
            for (var columnIndex = 0; columnIndex < columnCount; columnIndex++)
            {
                var x = columnCoordinates[columnIndex];
                var sampleIndex = (rowIndex * columnCount) + columnIndex;
                var cell = FindCoveringCell(preparedCells, x, y);
                if (cell is null)
                {
                    continue;
                }

                coverageMask[sampleIndex] = true;
                for (var channelIndex = 0; channelIndex < ChannelDefinitions.Length; channelIndex++)
                {
                    channelValues[channelIndex][sampleIndex] = ChannelDefinitions[channelIndex].Selector(cell.Source);
                }
            }
        }

        var channels = ChannelDefinitions
            .Select((definition, channelIndex) => new SampledFieldChannel(
                definition.ChannelId,
                definition.DisplayName,
                definition.UnitId,
                channelValues[channelIndex]))
            .ToArray();

        return new FieldVisualizationData(
            snapshot.Metadata,
            new SampledFieldGrid(
                columnCount,
                rowCount,
                bounds,
                columnSpacing,
                rowSpacing,
                coverageMask,
                channels,
                columnCoordinates,
                rowCoordinates),
            snapshot.Surfaces.ToArray());
    }

    private static SampledFieldGridBounds ComputeBounds(IReadOnlyList<FieldExportCell> cells)
    {
        var minX = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var minY = double.PositiveInfinity;
        var maxY = double.NegativeInfinity;

        foreach (var cell in cells)
        {
            foreach (var vertex in cell.Vertices)
            {
                minX = Math.Min(minX, vertex.X);
                maxX = Math.Max(maxX, vertex.X);
                minY = Math.Min(minY, vertex.Y);
                maxY = Math.Max(maxY, vertex.Y);
            }
        }

        return new SampledFieldGridBounds(minX, maxX, minY, maxY);
    }

    private static PreparedCell? FindCoveringCell(
        IReadOnlyList<PreparedCell> cells,
        double x,
        double y)
    {
        PreparedCell? nearestCell = null;
        var nearestDistanceSquared = double.PositiveInfinity;

        foreach (var cell in cells)
        {
            if (!cell.Contains(x, y))
            {
                continue;
            }

            var dx = x - cell.Source.CenterX;
            var dy = y - cell.Source.CenterY;
            var distanceSquared = (dx * dx) + (dy * dy);
            if (nearestCell is null || distanceSquared < nearestDistanceSquared)
            {
                nearestCell = cell;
                nearestDistanceSquared = distanceSquared;
            }
        }

        return nearestCell;
    }

    private static SampledFieldGridBounds ComputeFocusBounds(
        SampledFieldGridBounds fullBounds,
        IReadOnlyList<FieldExportSurfaceSeries> surfaces)
    {
        if (surfaces.Count == 0)
        {
            return fullBounds;
        }

        var minX = surfaces.SelectMany(surface => surface.Samples).Min(sample => sample.X);
        var maxX = surfaces.SelectMany(surface => surface.Samples).Max(sample => sample.X);
        var minY = surfaces.SelectMany(surface => surface.Samples).Min(sample => sample.Y);
        var maxY = surfaces.SelectMany(surface => surface.Samples).Max(sample => sample.Y);
        var chord = Math.Max(maxX - minX, 1.0e-6);
        var centerY = 0.5 * (minY + maxY);
        var halfHeight = 0.5 * Math.Max(maxY - minY, 1.0e-6);
        var verticalHalfSpan = Math.Max(0.25 * chord, 2.5 * halfHeight);

        return new SampledFieldGridBounds(
            Math.Max(fullBounds.MinX, minX - (0.25 * chord)),
            Math.Min(fullBounds.MaxX, maxX + (0.75 * chord)),
            Math.Max(fullBounds.MinY, centerY - verticalHalfSpan),
            Math.Min(fullBounds.MaxY, centerY + verticalHalfSpan));
    }

    private static IReadOnlyList<double> BuildAxisCoordinates(
        double minValue,
        double maxValue,
        int count,
        double focusMin,
        double focusMax,
        double focusQuotaFraction)
    {
        if (count <= 1)
        {
            return [0.5 * (minValue + maxValue)];
        }

        if (count < 5)
        {
            return CreateUniformAxis(minValue, maxValue, count);
        }

        focusMin = Math.Clamp(focusMin, minValue, maxValue);
        focusMax = Math.Clamp(focusMax, minValue, maxValue);
        if (focusMax <= focusMin)
        {
            return CreateUniformAxis(minValue, maxValue, count);
        }

        var totalSpan = maxValue - minValue;
        var focusSpan = focusMax - focusMin;
        if (totalSpan <= 1.0e-9 || focusSpan / totalSpan >= 0.6)
        {
            return CreateUniformAxis(minValue, maxValue, count);
        }

        var focusCount = Math.Clamp((int)Math.Round(count * focusQuotaFraction, MidpointRounding.AwayFromZero), 3, count - 2);
        var outerCount = count - focusCount;
        var leftSpan = Math.Max(0.0, focusMin - minValue);
        var rightSpan = Math.Max(0.0, maxValue - focusMax);
        var leftCount = leftSpan <= 1.0e-9
            ? 0
            : rightSpan <= 1.0e-9
                ? outerCount
                : Math.Clamp((int)Math.Round(outerCount * (leftSpan / (leftSpan + rightSpan)), MidpointRounding.AwayFromZero), 1, outerCount - 1);
        var rightCount = outerCount - leftCount;
        var axis = new List<double>(count);

        if (leftCount > 0)
        {
            axis.AddRange(CreateUniformAxis(minValue, focusMin, leftCount + 1).Take(leftCount));
        }

        axis.AddRange(CreateUniformAxis(focusMin, focusMax, focusCount));

        if (rightCount > 0)
        {
            axis.AddRange(CreateUniformAxis(focusMax, maxValue, rightCount + 1).Skip(1));
        }

        while (axis.Count < count)
        {
            axis.Add(maxValue);
        }

        if (axis.Count > count)
        {
            axis = axis.Take(count).ToList();
            axis[^1] = maxValue;
        }

        return axis;
    }

    private static IReadOnlyList<double> CreateUniformAxis(double minValue, double maxValue, int count)
    {
        if (count == 1)
        {
            return [0.5 * (minValue + maxValue)];
        }

        var spacing = (maxValue - minValue) / (count - 1);
        var axis = new double[count];
        for (var index = 0; index < count; index++)
        {
            axis[index] = minValue + (index * spacing);
        }

        return axis;
    }

    private sealed record SampledChannelDefinition(
        string ChannelId,
        string DisplayName,
        string UnitId,
        Func<FieldExportCell, double> Selector);

    private sealed class PreparedCell
    {
        private readonly double minX;
        private readonly double maxX;
        private readonly double minY;
        private readonly double maxY;
        private readonly double[] vertexX;
        private readonly double[] vertexY;

        public PreparedCell(FieldExportCell source)
        {
            Source = source ?? throw new ArgumentNullException(nameof(source));
            minX = source.Vertices.Min(vertex => vertex.X);
            maxX = source.Vertices.Max(vertex => vertex.X);
            minY = source.Vertices.Min(vertex => vertex.Y);
            maxY = source.Vertices.Max(vertex => vertex.Y);
            vertexX = source.Vertices.Select(vertex => vertex.X).ToArray();
            vertexY = source.Vertices.Select(vertex => vertex.Y).ToArray();
        }

        public FieldExportCell Source { get; }

        public bool Contains(double x, double y)
        {
            const double tolerance = 1.0e-9;
            if (x < minX - tolerance || x > maxX + tolerance || y < minY - tolerance || y > maxY + tolerance)
            {
                return false;
            }

            var inside = false;
            var previousIndex = vertexX.Length - 1;
            for (var index = 0; index < vertexX.Length; previousIndex = index++)
            {
                if (IsPointOnSegment(
                    x,
                    y,
                    vertexX[previousIndex],
                    vertexY[previousIndex],
                    vertexX[index],
                    vertexY[index],
                    tolerance))
                {
                    return true;
                }

                var intersects = ((vertexY[index] > y) != (vertexY[previousIndex] > y))
                    && (x < ((vertexX[previousIndex] - vertexX[index]) * (y - vertexY[index]) / (vertexY[previousIndex] - vertexY[index] + double.Epsilon)) + vertexX[index]);
                if (intersects)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        private static bool IsPointOnSegment(
            double pointX,
            double pointY,
            double startX,
            double startY,
            double endX,
            double endY,
            double tolerance)
        {
            var segmentX = endX - startX;
            var segmentY = endY - startY;
            var projection = ((pointX - startX) * segmentX) + ((pointY - startY) * segmentY);
            if (projection < -tolerance)
            {
                return false;
            }

            var segmentLengthSquared = (segmentX * segmentX) + (segmentY * segmentY);
            if (projection > segmentLengthSquared + tolerance)
            {
                return false;
            }

            var cross = ((pointX - startX) * segmentY) - ((pointY - startY) * segmentX);
            return Math.Abs(cross) <= tolerance;
        }
    }
}
