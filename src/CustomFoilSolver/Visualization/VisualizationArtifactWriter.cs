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
            contourArtifacts.SpeedContourPath,
            surfaceArtifacts.CpPlotPath,
            surfaceArtifacts.WallShearPlotPath);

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
            artifacts = new
            {
                GridCsv = Path.GetFileName(artifacts.GridCsvPath),
                SurfaceCsv = Path.GetFileName(artifacts.SurfaceCsvPath),
                PressureContour = Path.GetFileName(artifacts.PressureContourPath),
                SpeedContour = Path.GetFileName(artifacts.SpeedContourPath),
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
                string.Empty,
                "## Files",
                string.Empty,
                $"- Grid CSV: `{Path.GetFileName(artifacts.GridCsvPath)}`",
                $"- Surface CSV: `{Path.GetFileName(artifacts.SurfaceCsvPath)}`",
                $"- Pressure Contour: `{Path.GetFileName(artifacts.PressureContourPath)}`",
                $"- Speed Contour: `{Path.GetFileName(artifacts.SpeedContourPath)}`",
                $"- Cp Plot: `{Path.GetFileName(artifacts.CpPlotPath)}`",
                $"- Wall Shear Plot: `{Path.GetFileName(artifacts.WallShearPlotPath)}`",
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
