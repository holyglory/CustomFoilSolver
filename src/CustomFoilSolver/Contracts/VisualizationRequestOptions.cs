namespace CustomFoilSolver.Contracts;

public sealed record VisualizationRequestOptions(
    VisualizationQualityPreset Preset = VisualizationQualityPreset.Review,
    int? ColumnCountOverride = null,
    int? RowCountOverride = null)
{
    public VisualizationQualityPreset Preset { get; } = Enum.IsDefined(Preset)
        ? Preset
        : throw new ArgumentOutOfRangeException(nameof(Preset), "Visualization preset must be a known enum value.");

    public int? ColumnCountOverride { get; } = ColumnCountOverride switch
    {
        null => null,
        <= 0 => throw new ArgumentOutOfRangeException(nameof(ColumnCountOverride), "Column override must be positive when present."),
        _ => ColumnCountOverride,
    };

    public int? RowCountOverride { get; } = RowCountOverride switch
    {
        null => null,
        <= 0 => throw new ArgumentOutOfRangeException(nameof(RowCountOverride), "Row override must be positive when present."),
        _ => RowCountOverride,
    };

    public VisualizationRealizedQuality ResolveRealizedQuality()
    {
        var (defaultColumns, defaultRows) = Preset switch
        {
            VisualizationQualityPreset.Preview => (96, 64),
            VisualizationQualityPreset.Review => (192, 128),
            VisualizationQualityPreset.DenseReview => (320, 224),
            _ => throw new NotSupportedException($"Unsupported visualization preset '{Preset}'."),
        };

        return new VisualizationRealizedQuality(
            Preset,
            ColumnCountOverride ?? defaultColumns,
            RowCountOverride ?? defaultRows,
            ArtifactStyleId: "BodyAwareDualViewportSvgV2",
            ArtifactHonestyNote: "The shipped visualization path uses deterministic sampled-grid SVG views with explicit body outlines and a near-body panel. It is much more reviewable than the earlier heatmap-only path, but it is not yet a final contour-grade rendering system.",
            OverridesApplied: ColumnCountOverride is not null || RowCountOverride is not null);
    }
}

public sealed record VisualizationRealizedQuality(
    VisualizationQualityPreset Preset,
    int ColumnCount,
    int RowCount,
    string ArtifactStyleId,
    string ArtifactHonestyNote,
    bool OverridesApplied)
{
    public VisualizationQualityPreset Preset { get; } = Enum.IsDefined(Preset)
        ? Preset
        : throw new ArgumentOutOfRangeException(nameof(Preset), "Visualization preset must be a known enum value.");

    public int ColumnCount { get; } = ColumnCount > 0
        ? ColumnCount
        : throw new ArgumentOutOfRangeException(nameof(ColumnCount), "Column count must be positive.");

    public int RowCount { get; } = RowCount > 0
        ? RowCount
        : throw new ArgumentOutOfRangeException(nameof(RowCount), "Row count must be positive.");

    public string ArtifactStyleId { get; } = string.IsNullOrWhiteSpace(ArtifactStyleId)
        ? throw new ArgumentException("Artifact style id is required.", nameof(ArtifactStyleId))
        : ArtifactStyleId;

    public string ArtifactHonestyNote { get; } = string.IsNullOrWhiteSpace(ArtifactHonestyNote)
        ? throw new ArgumentException("Artifact honesty note is required.", nameof(ArtifactHonestyNote))
        : ArtifactHonestyNote;

    public bool OverridesApplied { get; } = OverridesApplied;
}
