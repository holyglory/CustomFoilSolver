namespace CustomFoilSolver.Visualization;

public sealed record SampledFieldGridBounds(
    double MinX,
    double MaxX,
    double MinY,
    double MaxY)
{
    public double MinX { get; } = double.IsFinite(MinX)
        ? MinX
        : throw new ArgumentOutOfRangeException(nameof(MinX), "Minimum X must be finite.");

    public double MaxX { get; } = double.IsFinite(MaxX) && MaxX >= MinX
        ? MaxX
        : throw new ArgumentOutOfRangeException(nameof(MaxX), "Maximum X must be finite and greater than or equal to minimum X.");

    public double MinY { get; } = double.IsFinite(MinY)
        ? MinY
        : throw new ArgumentOutOfRangeException(nameof(MinY), "Minimum Y must be finite.");

    public double MaxY { get; } = double.IsFinite(MaxY) && MaxY >= MinY
        ? MaxY
        : throw new ArgumentOutOfRangeException(nameof(MaxY), "Maximum Y must be finite and greater than or equal to minimum Y.");

    public double Width => MaxX - MinX;

    public double Height => MaxY - MinY;
}

public sealed record SampledFieldChannel(
    string ChannelId,
    string DisplayName,
    string UnitId,
    IReadOnlyList<double?> Samples)
{
    public string ChannelId { get; } = string.IsNullOrWhiteSpace(ChannelId)
        ? throw new ArgumentException("Channel id is required.", nameof(ChannelId))
        : ChannelId;

    public string DisplayName { get; } = string.IsNullOrWhiteSpace(DisplayName)
        ? throw new ArgumentException("Channel display name is required.", nameof(DisplayName))
        : DisplayName;

    public string UnitId { get; } = string.IsNullOrWhiteSpace(UnitId)
        ? throw new ArgumentException("Channel unit id is required.", nameof(UnitId))
        : UnitId;

    public IReadOnlyList<double?> Samples { get; } = Samples is { Count: > 0 }
        ? ValidateSamples(Samples)
        : throw new ArgumentException("Channel samples are required.", nameof(Samples));

    private static IReadOnlyList<double?> ValidateSamples(IReadOnlyList<double?> samples)
    {
        for (var index = 0; index < samples.Count; index++)
        {
            var value = samples[index];
            if (value is not null && !double.IsFinite(value.Value))
            {
                throw new ArgumentOutOfRangeException(nameof(samples), $"Channel sample {index} must be finite when present.");
            }
        }

        return samples;
    }
}

public sealed record SampledFieldGrid(
    int ColumnCount,
    int RowCount,
    SampledFieldGridBounds Bounds,
    double ColumnSpacing,
    double RowSpacing,
    IReadOnlyList<bool> CoverageMask,
    IReadOnlyList<SampledFieldChannel> Channels,
    IReadOnlyList<double>? ColumnCoordinates = null,
    IReadOnlyList<double>? RowCoordinates = null)
{
    public int ColumnCount { get; } = ColumnCount > 0
        ? ColumnCount
        : throw new ArgumentOutOfRangeException(nameof(ColumnCount), "Column count must be positive.");

    public int RowCount { get; } = RowCount > 0
        ? RowCount
        : throw new ArgumentOutOfRangeException(nameof(RowCount), "Row count must be positive.");

    public SampledFieldGridBounds Bounds { get; } = Bounds ?? throw new ArgumentNullException(nameof(Bounds));

    public double ColumnSpacing { get; } = ColumnSpacing >= 0.0 && double.IsFinite(ColumnSpacing)
        ? ColumnSpacing
        : throw new ArgumentOutOfRangeException(nameof(ColumnSpacing), "Column spacing must be finite and zero or greater.");

    public double RowSpacing { get; } = RowSpacing >= 0.0 && double.IsFinite(RowSpacing)
        ? RowSpacing
        : throw new ArgumentOutOfRangeException(nameof(RowSpacing), "Row spacing must be finite and zero or greater.");

    public IReadOnlyList<double> ColumnCoordinates { get; } = ColumnCoordinates is { Count: > 0 }
        ? ValidateAxisCoordinates(ColumnCoordinates, ColumnCount, nameof(ColumnCoordinates))
        : BuildUniformAxis(ColumnCount, Bounds.MinX, ColumnSpacing);

    public IReadOnlyList<double> RowCoordinates { get; } = RowCoordinates is { Count: > 0 }
        ? ValidateAxisCoordinates(RowCoordinates, RowCount, nameof(RowCoordinates))
        : BuildUniformAxis(RowCount, Bounds.MinY, RowSpacing);

    public IReadOnlyList<bool> CoverageMask { get; } = CoverageMask is { Count: > 0 }
        ? ValidateCoverageMask(CoverageMask, ColumnCount * RowCount)
        : throw new ArgumentException("Coverage mask is required.", nameof(CoverageMask));

    public IReadOnlyList<SampledFieldChannel> Channels { get; } = Channels is { Count: > 0 }
        ? ValidateChannels(Channels, ColumnCount * RowCount)
        : throw new ArgumentException("At least one sampled field channel is required.", nameof(Channels));

    public int SampleCount => ColumnCount * RowCount;

    public SampledFieldChannel GetChannel(string channelId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(channelId);

        return Channels.Single(channel => string.Equals(channel.ChannelId, channelId, StringComparison.Ordinal));
    }

    public int GetSampleIndex(int columnIndex, int rowIndex)
    {
        if (columnIndex < 0 || columnIndex >= ColumnCount)
        {
            throw new ArgumentOutOfRangeException(nameof(columnIndex), "Column index is outside the sampled grid.");
        }

        if (rowIndex < 0 || rowIndex >= RowCount)
        {
            throw new ArgumentOutOfRangeException(nameof(rowIndex), "Row index is outside the sampled grid.");
        }

        return (rowIndex * ColumnCount) + columnIndex;
    }

    public (double X, double Y) GetCoordinate(int columnIndex, int rowIndex)
    {
        var sampleIndex = GetSampleIndex(columnIndex, rowIndex);
        return GetCoordinate(sampleIndex);
    }

    public (double X, double Y) GetCoordinate(int sampleIndex)
    {
        if (sampleIndex < 0 || sampleIndex >= SampleCount)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleIndex), "Sample index is outside the sampled grid.");
        }

        var rowIndex = sampleIndex / ColumnCount;
        var columnIndex = sampleIndex % ColumnCount;
        var x = ColumnCoordinates[columnIndex];
        var y = RowCoordinates[rowIndex];
        return (x, y);
    }

    private static IReadOnlyList<double> ValidateAxisCoordinates(IReadOnlyList<double> values, int expectedCount, string paramName)
    {
        if (values.Count != expectedCount)
        {
            throw new ArgumentException(
                $"Axis coordinate count {values.Count} does not match expected count {expectedCount}.",
                paramName);
        }

        double? previous = null;
        foreach (var value in values)
        {
            if (!double.IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(paramName, "Axis coordinates must be finite.");
            }

            if (previous is not null && value < previous.Value)
            {
                throw new ArgumentException("Axis coordinates must be non-decreasing.", paramName);
            }

            previous = value;
        }

        return values;
    }

    private static IReadOnlyList<double> BuildUniformAxis(int count, double minValue, double spacing)
    {
        var axis = new double[count];
        for (var index = 0; index < count; index++)
        {
            axis[index] = minValue + (index * spacing);
        }

        return axis;
    }

    private static IReadOnlyList<bool> ValidateCoverageMask(IReadOnlyList<bool> coverageMask, int expectedCount)
    {
        return coverageMask.Count == expectedCount
            ? coverageMask
            : throw new ArgumentException(
                $"Coverage mask length {coverageMask.Count} does not match grid sample count {expectedCount}.",
                nameof(coverageMask));
    }

    private static IReadOnlyList<SampledFieldChannel> ValidateChannels(IReadOnlyList<SampledFieldChannel> channels, int expectedCount)
    {
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var channel in channels)
        {
            if (channel.Samples.Count != expectedCount)
            {
                throw new ArgumentException(
                    $"Channel '{channel.ChannelId}' has {channel.Samples.Count} samples, expected {expectedCount}.",
                    nameof(channels));
            }

            if (!seenIds.Add(channel.ChannelId))
            {
                throw new ArgumentException(
                    $"Duplicate sampled field channel id '{channel.ChannelId}'.",
                    nameof(channels));
            }
        }

        return channels;
    }
}
