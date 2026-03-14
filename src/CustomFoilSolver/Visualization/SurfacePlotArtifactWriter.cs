using System.Globalization;
using System.Text;
using CustomFoilSolver.Contracts;

namespace CustomFoilSolver.Visualization;

public sealed class SurfacePlotArtifactWriter
{
    public SurfacePlotArtifacts Write(
        FieldVisualizationData visualization,
        string outputDirectory,
        string artifactId)
    {
        ArgumentNullException.ThrowIfNull(visualization);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(artifactId);

        var safeArtifactId = VisualizationPathUtilities.SanitizePathSegment(artifactId);
        Directory.CreateDirectory(outputDirectory);

        var surfaceCsvPath = Path.Combine(outputDirectory, $"{safeArtifactId}-surface-review.csv");
        var cpPlotPath = Path.Combine(outputDirectory, $"{safeArtifactId}-cp-plot.svg");
        var wallShearPlotPath = Path.Combine(outputDirectory, $"{safeArtifactId}-wall-shear-plot.svg");

        File.WriteAllText(surfaceCsvPath, BuildSurfaceCsv(visualization));
        File.WriteAllText(cpPlotPath, BuildSurfaceSvg(
            visualization,
            title: "Surface Cp Review",
            lineSelector: sample => sample.Cp,
            yAxisLabel: "Cp"));
        File.WriteAllText(wallShearPlotPath, BuildSurfaceSvg(
            visualization,
            title: "Approximate Wall Shear Review",
            lineSelector: sample => sample.ApproximateWallShearStressMagnitudePascal,
            yAxisLabel: visualization.Metadata.WallShearQuantityId));

        return new SurfacePlotArtifacts(surfaceCsvPath, cpPlotPath, wallShearPlotPath);
    }

    private static string BuildSurfaceCsv(FieldVisualizationData visualization)
    {
        var builder = new StringBuilder();
        builder.AppendLine("bodyId,displayName,inputOrder,sampleIndex,x,y,cp,approximateWallShearStressMagnitudePascal");

        foreach (var surface in visualization.Surfaces.OrderBy(surface => surface.InputOrder))
        {
            for (var sampleIndex = 0; sampleIndex < surface.Samples.Count; sampleIndex++)
            {
                var sample = surface.Samples[sampleIndex];
                builder.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{CsvEscape(surface.BodyId)},{CsvEscape(surface.DisplayName)},{surface.InputOrder},{sampleIndex},{sample.X:G},{sample.Y:G},{sample.Cp:G},{sample.ApproximateWallShearStressMagnitudePascal:G}"));
            }
        }

        return builder.ToString();
    }

    private static string BuildSurfaceSvg(
        FieldVisualizationData visualization,
        string title,
        Func<CustomFoilSolver.Numerics.Export.FieldExportSurfacePoint, double> lineSelector,
        string yAxisLabel)
    {
        var surfaces = visualization.Surfaces
            .OrderBy(surface => surface.InputOrder)
            .ToArray();
        var xValues = surfaces
            .SelectMany(surface => surface.Samples)
            .Select(sample => sample.X)
            .ToArray();
        var yValues = surfaces
            .SelectMany(surface => surface.Samples)
            .Select(lineSelector)
            .ToArray();
        var minX = xValues.Min();
        var maxX = xValues.Max();
        var minY = yValues.Min();
        var maxY = yValues.Max();
        var width = 900.0;
        var height = 560.0;
        var padding = 80.0;
        var plotWidth = width - (padding * 2.0) - 150.0;
        var plotHeight = height - (padding * 2.0);
        var palette = new[] { "#19535f", "#a23e48", "#648381", "#dda15e", "#5f0f40" };

        double ScaleX(double x)
        {
            return padding + ((x - minX) / Math.Max(maxX - minX, 1.0e-9) * plotWidth);
        }

        double ScaleY(double y)
        {
            return height - padding - ((y - minY) / Math.Max(maxY - minY, 1.0e-9) * plotHeight);
        }

        var builder = new StringBuilder();
        builder.AppendLine("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"900\" height=\"560\" viewBox=\"0 0 900 560\">");
        builder.AppendLine("  <rect width=\"900\" height=\"560\" fill=\"#f5f1e8\" />");
        builder.AppendLine("  <rect x=\"48\" y=\"48\" width=\"804\" height=\"464\" rx=\"16\" fill=\"#fffdf7\" stroke=\"#d8cbb2\" stroke-width=\"1.5\" />");
        builder.AppendLine($"  <text x=\"72\" y=\"82\" font-family=\"Georgia, serif\" font-size=\"22\" fill=\"#2b332d\">{Escape(title)}</text>");
        builder.AppendLine($"  <text x=\"72\" y=\"106\" font-family=\"Consolas, monospace\" font-size=\"12\" fill=\"#5d665c\">Grouped by body in canonical input order</text>");
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <line x1=\"{padding:G}\" y1=\"{(height - padding):G}\" x2=\"{(padding + plotWidth):G}\" y2=\"{(height - padding):G}\" stroke=\"#60695f\" stroke-width=\"1.5\" />"));
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <line x1=\"{padding:G}\" y1=\"{padding:G}\" x2=\"{padding:G}\" y2=\"{(height - padding):G}\" stroke=\"#60695f\" stroke-width=\"1.5\" />"));
        builder.AppendLine($"  <text x=\"{padding}\" y=\"{height - 26}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#435046\">x</text>");
        builder.AppendLine($"  <text x=\"28\" y=\"{padding - 12}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#435046\">{Escape(yAxisLabel)}</text>");

        for (var surfaceIndex = 0; surfaceIndex < surfaces.Length; surfaceIndex++)
        {
            var surface = surfaces[surfaceIndex];
            var color = palette[surfaceIndex % palette.Length];
            var points = surface.Samples
                .Select(sample => string.Create(
                    CultureInfo.InvariantCulture,
                    $"{ScaleX(sample.X):G},{ScaleY(lineSelector(sample)):G}"))
                .ToArray();
            builder.AppendLine($"  <polyline fill=\"none\" stroke=\"{color}\" stroke-width=\"3\" points=\"{string.Join(" ", points)}\" />");
            builder.AppendLine($"  <text x=\"{(padding + plotWidth + 24.0):G}\" y=\"{(104 + (surfaceIndex * 18)):G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"{color}\">{Escape(surface.DisplayName)}</text>");
        }

        builder.AppendLine("</svg>");
        return builder.ToString();
    }

    private static string CsvEscape(string value)
    {
        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private static string Escape(string value)
    {
        return value
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);
    }
}

public sealed record SurfacePlotArtifacts(
    string SurfaceCsvPath,
    string CpPlotPath,
    string WallShearPlotPath)
{
    public string SurfaceCsvPath { get; } = ValidatePath(SurfaceCsvPath, nameof(SurfaceCsvPath));

    public string CpPlotPath { get; } = ValidatePath(CpPlotPath, nameof(CpPlotPath));

    public string WallShearPlotPath { get; } = ValidatePath(WallShearPlotPath, nameof(WallShearPlotPath));

    private static string ValidatePath(string value, string paramName)
    {
        return string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Artifact path is required.", paramName)
            : value;
    }
}
