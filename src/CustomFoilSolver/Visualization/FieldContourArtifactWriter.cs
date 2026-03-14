using System.Globalization;
using System.Text;
using CustomFoilSolver.Contracts;

namespace CustomFoilSolver.Visualization;

public sealed class FieldContourArtifactWriter
{
    public FieldContourArtifacts Write(
        FieldVisualizationData visualization,
        string outputDirectory,
        string artifactId)
    {
        ArgumentNullException.ThrowIfNull(visualization);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(artifactId);

        var safeArtifactId = VisualizationPathUtilities.SanitizePathSegment(artifactId);
        Directory.CreateDirectory(outputDirectory);

        var gridCsvPath = Path.Combine(outputDirectory, $"{safeArtifactId}-field-grid.csv");
        var pressureContourPath = Path.Combine(outputDirectory, $"{safeArtifactId}-pressure-contour.svg");
        var speedContourPath = Path.Combine(outputDirectory, $"{safeArtifactId}-speed-contour.svg");

        File.WriteAllText(gridCsvPath, BuildGridCsv(visualization));
        File.WriteAllText(pressureContourPath, BuildContourSvg(visualization, "pressure", "Pressure"));
        File.WriteAllText(speedContourPath, BuildContourSvg(visualization, "speedMagnitude", "Speed Magnitude"));

        return new FieldContourArtifacts(
            gridCsvPath,
            pressureContourPath,
            speedContourPath);
    }

    private static string BuildGridCsv(FieldVisualizationData visualization)
    {
        var builder = new StringBuilder();
        builder.AppendLine("sampleIndex,columnIndex,rowIndex,x,y,covered,velocityX,velocityY,speedMagnitude,pressure,turbulentKineticEnergy,specificDissipationRate");

        for (var rowIndex = 0; rowIndex < visualization.Grid.RowCount; rowIndex++)
        {
            for (var columnIndex = 0; columnIndex < visualization.Grid.ColumnCount; columnIndex++)
            {
                var sampleIndex = visualization.Grid.GetSampleIndex(columnIndex, rowIndex);
                var coordinate = visualization.Grid.GetCoordinate(sampleIndex);
                builder.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{sampleIndex},{columnIndex},{rowIndex},{coordinate.X:G},{coordinate.Y:G},{visualization.Grid.CoverageMask[sampleIndex]},{FormatCsv(visualization.Grid.GetChannel("velocityX").Samples[sampleIndex])},{FormatCsv(visualization.Grid.GetChannel("velocityY").Samples[sampleIndex])},{FormatCsv(visualization.Grid.GetChannel("speedMagnitude").Samples[sampleIndex])},{FormatCsv(visualization.Grid.GetChannel("pressure").Samples[sampleIndex])},{FormatCsv(visualization.Grid.GetChannel("turbulentKineticEnergy").Samples[sampleIndex])},{FormatCsv(visualization.Grid.GetChannel("specificDissipationRate").Samples[sampleIndex])}"));
            }
        }

        return builder.ToString();
    }

    private static string BuildContourSvg(
        FieldVisualizationData visualization,
        string channelId,
        string title)
    {
        var grid = visualization.Grid;
        var channel = grid.GetChannel(channelId);
        var coveredValues = channel.Samples
            .Where((value, index) => grid.CoverageMask[index] && value is not null)
            .Select(value => value!.Value)
            .ToArray();
        var minValue = coveredValues.Length == 0 ? 0.0 : coveredValues.Min();
        var maxValue = coveredValues.Length == 0 ? 1.0 : coveredValues.Max();
        var plotX = 70.0;
        var plotY = 90.0;
        var plotWidth = 700.0;
        var plotHeight = 420.0;
        var cellWidth = plotWidth / grid.ColumnCount;
        var cellHeight = plotHeight / grid.RowCount;
        var builder = new StringBuilder();

        builder.AppendLine("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"900\" height=\"560\" viewBox=\"0 0 900 560\">");
        builder.AppendLine("  <rect width=\"900\" height=\"560\" fill=\"#f5f1e8\" />");
        builder.AppendLine("  <rect x=\"48\" y=\"48\" width=\"804\" height=\"464\" rx=\"16\" fill=\"#fffdf7\" stroke=\"#d8cbb2\" stroke-width=\"1.5\" />");
        builder.AppendLine($"  <text x=\"72\" y=\"82\" font-family=\"Georgia, serif\" font-size=\"22\" fill=\"#2b332d\">{Escape(title)} Contour</text>");
        builder.AppendLine($"  <text x=\"72\" y=\"106\" font-family=\"Consolas, monospace\" font-size=\"12\" fill=\"#5d665c\">Model: {Escape(visualization.Metadata.ModelId)} | Covered Samples: {grid.CoverageMask.Count(covered => covered)}</text>");

        for (var rowIndex = 0; rowIndex < grid.RowCount; rowIndex++)
        {
            for (var columnIndex = 0; columnIndex < grid.ColumnCount; columnIndex++)
            {
                var sampleIndex = grid.GetSampleIndex(columnIndex, rowIndex);
                var x = plotX + (columnIndex * cellWidth);
                var y = plotY + ((grid.RowCount - 1 - rowIndex) * cellHeight);
                if (!grid.CoverageMask[sampleIndex] || channel.Samples[sampleIndex] is null)
                {
                    builder.AppendLine(string.Create(
                        CultureInfo.InvariantCulture,
                        $"  <rect x=\"{x:G}\" y=\"{y:G}\" width=\"{cellWidth:G}\" height=\"{cellHeight:G}\" fill=\"#ede6d8\" stroke=\"#f5f1e8\" stroke-width=\"0.5\" />"));
                    continue;
                }

                var color = GetHeatColor(channel.Samples[sampleIndex]!.Value, minValue, maxValue);
                builder.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"  <rect x=\"{x:G}\" y=\"{y:G}\" width=\"{cellWidth:G}\" height=\"{cellHeight:G}\" fill=\"{color}\" stroke=\"#f5f1e8\" stroke-width=\"0.35\" />"));
            }
        }

        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <rect x=\"{plotX:G}\" y=\"{plotY:G}\" width=\"{plotWidth:G}\" height=\"{plotHeight:G}\" fill=\"none\" stroke=\"#7a7d70\" stroke-width=\"1.2\" />"));

        for (var tick = 0; tick < 5; tick++)
        {
            var normalized = tick / 4.0;
            var y = plotY + plotHeight - (normalized * plotHeight);
            var value = minValue + (normalized * (maxValue - minValue));
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"  <text x=\"790\" y=\"{(y + 4.0):G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#435046\">{value:G4}</text>"));
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"  <rect x=\"760\" y=\"{(y - 8.0):G}\" width=\"18\" height=\"18\" fill=\"{GetHeatColor(value, minValue, maxValue)}\" stroke=\"#d8cbb2\" stroke-width=\"0.8\" />"));
        }

        builder.AppendLine("</svg>");
        return builder.ToString();
    }

    private static string GetHeatColor(double value, double minValue, double maxValue)
    {
        var normalized = maxValue - minValue <= 1.0e-9
            ? 0.5
            : Math.Clamp((value - minValue) / (maxValue - minValue), 0.0, 1.0);
        var red = (int)Math.Round(40 + (normalized * 200.0), MidpointRounding.AwayFromZero);
        var green = (int)Math.Round(76 + ((1.0 - Math.Abs(normalized - 0.5) * 2.0) * 120.0), MidpointRounding.AwayFromZero);
        var blue = (int)Math.Round(100 + ((1.0 - normalized) * 120.0), MidpointRounding.AwayFromZero);
        return $"#{red:X2}{green:X2}{blue:X2}";
    }

    private static string FormatCsv(double? value)
    {
        return value?.ToString("G", CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static string Escape(string value)
    {
        return value
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);
    }
}

public sealed record FieldContourArtifacts(
    string GridCsvPath,
    string PressureContourPath,
    string SpeedContourPath)
{
    public string GridCsvPath { get; } = ValidatePath(GridCsvPath, nameof(GridCsvPath));

    public string PressureContourPath { get; } = ValidatePath(PressureContourPath, nameof(PressureContourPath));

    public string SpeedContourPath { get; } = ValidatePath(SpeedContourPath, nameof(SpeedContourPath));

    private static string ValidatePath(string value, string paramName)
    {
        return string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Artifact path is required.", paramName)
            : value;
    }
}
