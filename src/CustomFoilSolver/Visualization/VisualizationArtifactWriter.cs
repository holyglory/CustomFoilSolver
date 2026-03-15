using System.Text.Json;
using CustomFoilSolver.Contracts;

namespace CustomFoilSolver.Visualization;

public sealed class VisualizationArtifactWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
    };

    private readonly FieldContourArtifactWriter fieldContourArtifactWriter;
    private readonly SurfacePlotArtifactWriter surfacePlotArtifactWriter;

    public VisualizationArtifactWriter(
        FieldContourArtifactWriter? fieldContourArtifactWriter = null,
        SurfacePlotArtifactWriter? surfacePlotArtifactWriter = null)
    {
        this.fieldContourArtifactWriter = fieldContourArtifactWriter ?? new FieldContourArtifactWriter();
        this.surfacePlotArtifactWriter = surfacePlotArtifactWriter ?? new SurfacePlotArtifactWriter();
    }

    public VisualizationArtifacts Write(
        FieldVisualizationData visualization,
        string outputRoot,
        string artifactId,
        VisualizationRealizedQuality? quality = null)
    {
        ArgumentNullException.ThrowIfNull(visualization);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(artifactId);

        var safeArtifactId = VisualizationPathUtilities.SanitizePathSegment(artifactId);
        var outputDirectory = Path.Combine(outputRoot, safeArtifactId);
        Directory.CreateDirectory(outputDirectory);

        var contourArtifacts = fieldContourArtifactWriter.Write(visualization, outputDirectory, safeArtifactId);
        var surfaceArtifacts = surfacePlotArtifactWriter.Write(visualization, outputDirectory, safeArtifactId);
        var jsonSummaryPath = Path.Combine(outputDirectory, $"{safeArtifactId}-visualization-summary.json");
        var markdownReportPath = Path.Combine(outputDirectory, $"{safeArtifactId}-visualization-report.md");

        var artifacts = new VisualizationArtifacts(
            outputDirectory,
            jsonSummaryPath,
            markdownReportPath,
            contourArtifacts.GridCsvPath,
            surfaceArtifacts.SurfaceCsvPath,
            contourArtifacts.PressureContourPath,
            contourArtifacts.PressureContourPngPath,
            contourArtifacts.SpeedContourPath,
            contourArtifacts.SpeedContourPngPath,
            contourArtifacts.TurbulenceIntensityContourPath,
            contourArtifacts.TurbulenceIntensityContourPngPath,
            surfaceArtifacts.CpPlotPath,
            surfaceArtifacts.WallShearPlotPath,
            contourArtifacts.Review);

        File.WriteAllText(jsonSummaryPath, JsonSerializer.Serialize(ToSerializableSummary(visualization, artifacts, quality), SerializerOptions));
        File.WriteAllText(markdownReportPath, BuildMarkdown(visualization, artifacts, quality));

        return artifacts;
    }

    private static object ToSerializableSummary(
        FieldVisualizationData visualization,
        VisualizationArtifacts artifacts,
        VisualizationRealizedQuality? quality)
    {
        return new
        {
            modelId = visualization.Metadata.ModelId,
            modelKind = visualization.Metadata.ModelKind,
            referenceArea = visualization.Metadata.ReferenceArea,
            wallShearQuantityId = visualization.Metadata.WallShearQuantityId,
            grid = new
            {
                columns = visualization.Grid.ColumnCount,
                rows = visualization.Grid.RowCount,
                sampleCount = visualization.Grid.SampleCount,
                coveredSampleCount = visualization.Grid.CoverageMask.Count(covered => covered),
                bounds = visualization.Grid.Bounds,
                channels = visualization.Grid.Channels.Select(channel => new
                {
                    channel.ChannelId,
                    channel.DisplayName,
                    channel.UnitId,
                }),
            },
            surfaces = visualization.Surfaces.Select(surface => new
            {
                surface.BodyId,
                surface.DisplayName,
                surface.InputOrder,
                sampleCount = surface.Samples.Count,
            }),
            quality = quality is null
                ? null
                : new
                {
                    quality.Preset,
                    quality.ColumnCount,
                    quality.RowCount,
                    quality.ArtifactStyleId,
                    quality.ArtifactHonestyNote,
                    quality.OverridesApplied,
                },
            review = new
            {
                artifacts.Review.Passed,
                artifacts.Review.BodyVisibilityPassed,
                artifacts.Review.NearBodyCoveragePassed,
                artifacts.Review.NearBodyBodyWidthFraction,
                artifacts.Review.NearBodyBodyHeightFraction,
                artifacts.Review.NearBodyCoverageFraction,
                artifacts.Review.ClosedBodyCount,
                channels = artifacts.Review.Channels.Select(channel => new
                {
                    channel.ChannelId,
                    channel.DisplayName,
                    channel.NearBodyRange,
                    channel.FarfieldCornerRange,
                    channel.DisplayAdjustmentCount,
                    channel.IsolatedSpikeCount,
                    channel.ActivityPassed,
                    channel.SpikeScreenPassed,
                }),
                issues = artifacts.Review.Issues.Select(issue => new
                {
                    issue.Code,
                    issue.Severity,
                    issue.Message,
                    issue.MeasuredValue,
                    issue.Threshold,
                }),
            },
            artifacts = new
            {
                GridCsv = Path.GetFileName(artifacts.GridCsvPath),
                SurfaceCsv = Path.GetFileName(artifacts.SurfaceCsvPath),
                PressureContour = Path.GetFileName(artifacts.PressureContourPath),
                PressureContourPng = Path.GetFileName(artifacts.PressureContourPngPath),
                SpeedContour = Path.GetFileName(artifacts.SpeedContourPath),
                SpeedContourPng = Path.GetFileName(artifacts.SpeedContourPngPath),
                TurbulenceIntensityContour = Path.GetFileName(artifacts.TurbulenceIntensityContourPath),
                TurbulenceIntensityContourPng = Path.GetFileName(artifacts.TurbulenceIntensityContourPngPath),
                CpPlot = Path.GetFileName(artifacts.CpPlotPath),
                WallShearPlot = Path.GetFileName(artifacts.WallShearPlotPath),
            },
        };
    }

    private static string BuildMarkdown(
        FieldVisualizationData visualization,
        VisualizationArtifacts artifacts,
        VisualizationRealizedQuality? quality)
    {
        return string.Join(
            Environment.NewLine,
            [
                $"# Visualization Review: {visualization.Metadata.ModelId}",
                string.Empty,
                $"- Grid: `{visualization.Grid.ColumnCount} x {visualization.Grid.RowCount}`",
                $"- Covered Samples: `{visualization.Grid.CoverageMask.Count(covered => covered)}` / `{visualization.Grid.SampleCount}`",
                $"- Surface Series: `{visualization.Surfaces.Count}`",
                $"- Wall Shear Quantity: `{visualization.Metadata.WallShearQuantityId}`",
                quality is null ? string.Empty : $"- Quality Preset: `{quality.Preset}`",
                quality is null ? string.Empty : $"- Artifact Style: `{quality.ArtifactStyleId}`",
                quality is null ? string.Empty : $"- Artifact Note: {quality.ArtifactHonestyNote}",
                $"- Review Verdict: `{(artifacts.Review.Passed ? "Passed" : "NeedsAttention")}`",
                $"- Near-Body Body Span: `{artifacts.Review.NearBodyBodyWidthFraction:P1}` wide / `{artifacts.Review.NearBodyBodyHeightFraction:P1}` tall",
                $"- Near-Body Coverage: `{artifacts.Review.NearBodyCoverageFraction:P1}`",
                string.Empty,
                "## Files",
                string.Empty,
                $"- Grid CSV: `{Path.GetFileName(artifacts.GridCsvPath)}`",
                $"- Surface CSV: `{Path.GetFileName(artifacts.SurfaceCsvPath)}`",
                $"- Pressure Contour SVG: `{Path.GetFileName(artifacts.PressureContourPath)}`",
                $"- Pressure Contour PNG: `{Path.GetFileName(artifacts.PressureContourPngPath)}`",
                $"- Speed Contour SVG: `{Path.GetFileName(artifacts.SpeedContourPath)}`",
                $"- Speed Contour PNG: `{Path.GetFileName(artifacts.SpeedContourPngPath)}`",
                $"- Turbulence Intensity Contour SVG: `{Path.GetFileName(artifacts.TurbulenceIntensityContourPath)}`",
                $"- Turbulence Intensity Contour PNG: `{Path.GetFileName(artifacts.TurbulenceIntensityContourPngPath)}`",
                $"- Cp Plot: `{Path.GetFileName(artifacts.CpPlotPath)}`",
                $"- Wall Shear Plot: `{Path.GetFileName(artifacts.WallShearPlotPath)}`",
                string.Empty,
                "## Review",
                string.Empty,
                .. artifacts.Review.Channels.Select(channel =>
                    $"- `{channel.ChannelId}`: near-body range `{channel.NearBodyRange:G4}`, farfield range `{channel.FarfieldCornerRange:G4}`, display adjustments `{channel.DisplayAdjustmentCount}`, residual isolated spikes `{channel.IsolatedSpikeCount}`, activity passed `{channel.ActivityPassed}`, spike screen passed `{channel.SpikeScreenPassed}`"),
                .. (artifacts.Review.Issues.Count == 0
                    ? ["- No review issues detected."]
                    : artifacts.Review.Issues.Select(issue =>
                        $"- `{issue.Severity}` `{issue.Code}`: {issue.Message}")),
                string.Empty,
                "## Surface Series",
                string.Empty,
                .. visualization.Surfaces
                    .OrderBy(surface => surface.InputOrder)
                    .Select(surface => $"- `{surface.BodyId}` ({surface.DisplayName}) with `{surface.Samples.Count}` samples"),
            ]);
    }
}

internal static class VisualizationPathUtilities
{
    public static string SanitizePathSegment(string value)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var sanitized = new string(value
            .Select(character => invalidCharacters.Contains(character) ? '-' : character)
            .ToArray())
            .Trim();

        return string.IsNullOrWhiteSpace(sanitized)
            ? "visualization"
            : sanitized;
    }
}
