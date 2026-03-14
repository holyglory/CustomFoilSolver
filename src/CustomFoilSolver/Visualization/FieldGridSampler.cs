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
        var columnSpacing = columnCount == 1 ? 0.0 : bounds.Width / (columnCount - 1);
        var rowSpacing = rowCount == 1 ? 0.0 : bounds.Height / (rowCount - 1);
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
            var y = bounds.MinY + (rowIndex * rowSpacing);
            for (var columnIndex = 0; columnIndex < columnCount; columnIndex++)
            {
                var x = bounds.MinX + (columnIndex * columnSpacing);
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
                channels),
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
