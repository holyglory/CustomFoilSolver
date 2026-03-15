using CustomFoilSolver.Meshing.Contracts;

namespace CustomFoilSolver.Contracts;

public sealed record MeshVisualizationArtifacts(
    string OutputDirectory,
    string JsonSummaryPath,
    string MarkdownReportPath,
    string FullDomainSvgPath,
    string NearBodySvgPath,
    string BoundaryLayerSvgPath,
    string WakeGapSvgPath,
    string QualityOverlaySvgPath)
{
    public string OutputDirectory { get; } = ValidatePath(OutputDirectory, nameof(OutputDirectory));

    public string JsonSummaryPath { get; } = ValidatePath(JsonSummaryPath, nameof(JsonSummaryPath));

    public string MarkdownReportPath { get; } = ValidatePath(MarkdownReportPath, nameof(MarkdownReportPath));

    public string FullDomainSvgPath { get; } = ValidatePath(FullDomainSvgPath, nameof(FullDomainSvgPath));

    public string NearBodySvgPath { get; } = ValidatePath(NearBodySvgPath, nameof(NearBodySvgPath));

    public string BoundaryLayerSvgPath { get; } = ValidatePath(BoundaryLayerSvgPath, nameof(BoundaryLayerSvgPath));

    public string WakeGapSvgPath { get; } = ValidatePath(WakeGapSvgPath, nameof(WakeGapSvgPath));

    public string QualityOverlaySvgPath { get; } = ValidatePath(QualityOverlaySvgPath, nameof(QualityOverlaySvgPath));

    private static string ValidatePath(string value, string paramName)
    {
        return string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Artifact path is required.", paramName)
            : value;
    }
}

public sealed record MeshVisualizationViewport(
    double MinX,
    double MaxX,
    double MinY,
    double MaxY)
{
    public double MinX { get; } = RequireFinite(MinX, nameof(MinX));

    public double MaxX { get; } = RequireFinite(MaxX, nameof(MaxX));

    public double MinY { get; } = RequireFinite(MinY, nameof(MinY));

    public double MaxY { get; } = RequireFinite(MaxY, nameof(MaxY));

    public double Width => MaxX - MinX;

    public double Height => MaxY - MinY;

    private static double RequireFinite(double value, string paramName)
    {
        return double.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(paramName, "Viewport bounds must be finite.");
    }
}

public sealed record MeshVisualizationQualitySummary(
    double MinimumSignedCellArea,
    double MaximumAspectRatio,
    double MinimumCornerAngleDegrees,
    double MinimumFaceOrthogonality,
    int WakeCellCount,
    int CompressedLayerCount,
    int NarrowGapPairCount,
    int WarningCount,
    int ErrorCount)
{
    public double MinimumSignedCellArea { get; } = RequireFinite(MinimumSignedCellArea, nameof(MinimumSignedCellArea));

    public double MaximumAspectRatio { get; } = RequireFinite(MaximumAspectRatio, nameof(MaximumAspectRatio));

    public double MinimumCornerAngleDegrees { get; } = RequireFinite(MinimumCornerAngleDegrees, nameof(MinimumCornerAngleDegrees));

    public double MinimumFaceOrthogonality { get; } = RequireFinite(MinimumFaceOrthogonality, nameof(MinimumFaceOrthogonality));

    public int WakeCellCount { get; } = WakeCellCount >= 0
        ? WakeCellCount
        : throw new ArgumentOutOfRangeException(nameof(WakeCellCount), "Wake cell count must be zero or greater.");

    public int CompressedLayerCount { get; } = CompressedLayerCount >= 0
        ? CompressedLayerCount
        : throw new ArgumentOutOfRangeException(nameof(CompressedLayerCount), "Compressed-layer count must be zero or greater.");

    public int NarrowGapPairCount { get; } = NarrowGapPairCount >= 0
        ? NarrowGapPairCount
        : throw new ArgumentOutOfRangeException(nameof(NarrowGapPairCount), "Narrow-gap pair count must be zero or greater.");

    public int WarningCount { get; } = WarningCount >= 0
        ? WarningCount
        : throw new ArgumentOutOfRangeException(nameof(WarningCount), "Warning count must be zero or greater.");

    public int ErrorCount { get; } = ErrorCount >= 0
        ? ErrorCount
        : throw new ArgumentOutOfRangeException(nameof(ErrorCount), "Error count must be zero or greater.");

    private static double RequireFinite(double value, string paramName)
    {
        return double.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(paramName, "Quality summary values must be finite.");
    }
}

public sealed record MeshVisualizationSummary(
    int CellCount,
    int FaceCount,
    int BoundaryCount,
    int BodyCount,
    int CutCellCount,
    int NearBodyCellCount,
    int NearBodyCutCellCount,
    double NearBodyCutCellFraction,
    MeshVisualizationViewport FullDomainViewport,
    MeshVisualizationViewport NearBodyViewport,
    MeshVisualizationViewport BoundaryLayerViewport,
    MeshVisualizationViewport WakeGapViewport,
    MeshVisualizationQualitySummary Quality,
    IReadOnlyList<MeshDiagnostic> Diagnostics)
{
    public int CellCount { get; } = CellCount >= 0
        ? CellCount
        : throw new ArgumentOutOfRangeException(nameof(CellCount), "Cell count must be zero or greater.");

    public int FaceCount { get; } = FaceCount >= 0
        ? FaceCount
        : throw new ArgumentOutOfRangeException(nameof(FaceCount), "Face count must be zero or greater.");

    public int BoundaryCount { get; } = BoundaryCount >= 0
        ? BoundaryCount
        : throw new ArgumentOutOfRangeException(nameof(BoundaryCount), "Boundary count must be zero or greater.");

    public int BodyCount { get; } = BodyCount >= 0
        ? BodyCount
        : throw new ArgumentOutOfRangeException(nameof(BodyCount), "Body count must be zero or greater.");

    public int CutCellCount { get; } = CutCellCount >= 0
        ? CutCellCount
        : throw new ArgumentOutOfRangeException(nameof(CutCellCount), "Cut-cell count must be zero or greater.");

    public int NearBodyCellCount { get; } = NearBodyCellCount >= 0
        ? NearBodyCellCount
        : throw new ArgumentOutOfRangeException(nameof(NearBodyCellCount), "Near-body cell count must be zero or greater.");

    public int NearBodyCutCellCount { get; } = NearBodyCutCellCount >= 0
        ? NearBodyCutCellCount
        : throw new ArgumentOutOfRangeException(nameof(NearBodyCutCellCount), "Near-body cut-cell count must be zero or greater.");

    public double NearBodyCutCellFraction { get; } = NearBodyCutCellFraction >= 0.0 && NearBodyCutCellFraction <= 1.0
        ? NearBodyCutCellFraction
        : throw new ArgumentOutOfRangeException(nameof(NearBodyCutCellFraction), "Near-body cut-cell fraction must be in [0, 1].");

    public MeshVisualizationViewport FullDomainViewport { get; } = FullDomainViewport ?? throw new ArgumentNullException(nameof(FullDomainViewport));

    public MeshVisualizationViewport NearBodyViewport { get; } = NearBodyViewport ?? throw new ArgumentNullException(nameof(NearBodyViewport));

    public MeshVisualizationViewport BoundaryLayerViewport { get; } = BoundaryLayerViewport ?? throw new ArgumentNullException(nameof(BoundaryLayerViewport));

    public MeshVisualizationViewport WakeGapViewport { get; } = WakeGapViewport ?? throw new ArgumentNullException(nameof(WakeGapViewport));

    public MeshVisualizationQualitySummary Quality { get; } = Quality ?? throw new ArgumentNullException(nameof(Quality));

    public IReadOnlyList<MeshDiagnostic> Diagnostics { get; } = Diagnostics ?? throw new ArgumentNullException(nameof(Diagnostics));
}
