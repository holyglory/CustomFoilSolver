namespace CustomFoilSolver.Contracts;

public sealed record VisualizationArtifacts(
    string OutputDirectory,
    string JsonSummaryPath,
    string MarkdownReportPath,
    string GridCsvPath,
    string SurfaceCsvPath,
    string PressureContourPath,
    string PressureContourPngPath,
    string SpeedContourPath,
    string SpeedContourPngPath,
    string TurbulenceIntensityContourPath,
    string TurbulenceIntensityContourPngPath,
    string CpPlotPath,
    string WallShearPlotPath,
    VisualizationReviewSummary Review)
{
    public string OutputDirectory { get; } = ValidatePath(OutputDirectory, nameof(OutputDirectory));

    public string JsonSummaryPath { get; } = ValidatePath(JsonSummaryPath, nameof(JsonSummaryPath));

    public string MarkdownReportPath { get; } = ValidatePath(MarkdownReportPath, nameof(MarkdownReportPath));

    public string GridCsvPath { get; } = ValidatePath(GridCsvPath, nameof(GridCsvPath));

    public string SurfaceCsvPath { get; } = ValidatePath(SurfaceCsvPath, nameof(SurfaceCsvPath));

    public string PressureContourPath { get; } = ValidatePath(PressureContourPath, nameof(PressureContourPath));

    public string PressureContourPngPath { get; } = ValidatePath(PressureContourPngPath, nameof(PressureContourPngPath));

    public string SpeedContourPath { get; } = ValidatePath(SpeedContourPath, nameof(SpeedContourPath));

    public string SpeedContourPngPath { get; } = ValidatePath(SpeedContourPngPath, nameof(SpeedContourPngPath));

    public string TurbulenceIntensityContourPath { get; } = ValidatePath(TurbulenceIntensityContourPath, nameof(TurbulenceIntensityContourPath));

    public string TurbulenceIntensityContourPngPath { get; } = ValidatePath(TurbulenceIntensityContourPngPath, nameof(TurbulenceIntensityContourPngPath));

    public string CpPlotPath { get; } = ValidatePath(CpPlotPath, nameof(CpPlotPath));

    public string WallShearPlotPath { get; } = ValidatePath(WallShearPlotPath, nameof(WallShearPlotPath));

    public VisualizationReviewSummary Review { get; } = Review ?? throw new ArgumentNullException(nameof(Review));

    private static string ValidatePath(string value, string paramName)
    {
        return string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Artifact path is required.", paramName)
            : value;
    }
}

public sealed record VisualizationReviewSummary(
    bool Passed,
    bool BodyVisibilityPassed,
    bool NearBodyCoveragePassed,
    double NearBodyBodyWidthFraction,
    double NearBodyBodyHeightFraction,
    double NearBodyCoverageFraction,
    int ClosedBodyCount,
    IReadOnlyList<VisualizationChannelReview> Channels,
    IReadOnlyList<VisualizationReviewIssue> Issues)
{
    public bool Passed { get; } = Passed;

    public bool BodyVisibilityPassed { get; } = BodyVisibilityPassed;

    public bool NearBodyCoveragePassed { get; } = NearBodyCoveragePassed;

    public double NearBodyBodyWidthFraction { get; } = ValidateFraction(NearBodyBodyWidthFraction, nameof(NearBodyBodyWidthFraction));

    public double NearBodyBodyHeightFraction { get; } = ValidateFraction(NearBodyBodyHeightFraction, nameof(NearBodyBodyHeightFraction));

    public double NearBodyCoverageFraction { get; } = ValidateFraction(NearBodyCoverageFraction, nameof(NearBodyCoverageFraction));

    public int ClosedBodyCount { get; } = ClosedBodyCount >= 0
        ? ClosedBodyCount
        : throw new ArgumentOutOfRangeException(nameof(ClosedBodyCount), "Closed body count must be zero or greater.");

    public IReadOnlyList<VisualizationChannelReview> Channels { get; } = Channels ?? throw new ArgumentNullException(nameof(Channels));

    public IReadOnlyList<VisualizationReviewIssue> Issues { get; } = Issues ?? throw new ArgumentNullException(nameof(Issues));

    private static double ValidateFraction(double value, string paramName)
    {
        return double.IsFinite(value) && value >= 0.0 && value <= 1.0
            ? value
            : throw new ArgumentOutOfRangeException(paramName, "Visualization review fractions must be finite and between zero and one.");
    }
}

public sealed record VisualizationChannelReview(
    string ChannelId,
    string DisplayName,
    double NearBodyRange,
    double FarfieldCornerRange,
    int DisplayAdjustmentCount,
    int IsolatedSpikeCount,
    bool ActivityPassed,
    bool SpikeScreenPassed)
{
    public string ChannelId { get; } = string.IsNullOrWhiteSpace(ChannelId)
        ? throw new ArgumentException("Channel id is required.", nameof(ChannelId))
        : ChannelId;

    public string DisplayName { get; } = string.IsNullOrWhiteSpace(DisplayName)
        ? throw new ArgumentException("Channel display name is required.", nameof(DisplayName))
        : DisplayName;

    public double NearBodyRange { get; } = ValidateRange(NearBodyRange, nameof(NearBodyRange));

    public double FarfieldCornerRange { get; } = ValidateRange(FarfieldCornerRange, nameof(FarfieldCornerRange));

    public int DisplayAdjustmentCount { get; } = DisplayAdjustmentCount >= 0
        ? DisplayAdjustmentCount
        : throw new ArgumentOutOfRangeException(nameof(DisplayAdjustmentCount), "Display adjustment count must be zero or greater.");

    public int IsolatedSpikeCount { get; } = IsolatedSpikeCount >= 0
        ? IsolatedSpikeCount
        : throw new ArgumentOutOfRangeException(nameof(IsolatedSpikeCount), "Isolated spike count must be zero or greater.");

    public bool ActivityPassed { get; } = ActivityPassed;

    public bool SpikeScreenPassed { get; } = SpikeScreenPassed;

    private static double ValidateRange(double value, string paramName)
    {
        return double.IsFinite(value) && value >= 0.0
            ? value
            : throw new ArgumentOutOfRangeException(paramName, "Channel review ranges must be finite and zero or greater.");
    }
}

public sealed record VisualizationReviewIssue(
    string Code,
    VisualizationIssueSeverity Severity,
    string Message,
    double? MeasuredValue = null,
    double? Threshold = null)
{
    public string Code { get; } = string.IsNullOrWhiteSpace(Code)
        ? throw new ArgumentException("Review issue code is required.", nameof(Code))
        : Code;

    public VisualizationIssueSeverity Severity { get; } = Enum.IsDefined(Severity)
        ? Severity
        : throw new ArgumentOutOfRangeException(nameof(Severity), "Visualization issue severity must be a known enum value.");

    public string Message { get; } = string.IsNullOrWhiteSpace(Message)
        ? throw new ArgumentException("Review issue message is required.", nameof(Message))
        : Message;

    public double? MeasuredValue { get; } = ValidateOptional(MeasuredValue, nameof(MeasuredValue));

    public double? Threshold { get; } = ValidateOptional(Threshold, nameof(Threshold));

    private static double? ValidateOptional(double? value, string paramName)
    {
        return value is null || double.IsFinite(value.Value)
            ? value
            : throw new ArgumentOutOfRangeException(paramName, "Optional review values must be finite when present.");
    }
}

public enum VisualizationIssueSeverity
{
    Info = 0,
    Warning = 1,
    Error = 2,
}
