using System.Globalization;
using System.Text;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Validation;

internal sealed class ValidationBenchmarkPlotWriter
{
    public string WritePairedPolarPlot(ValidationBenchmarkCaseResult result, string outputDirectory)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);

        Directory.CreateDirectory(outputDirectory);

        var points = result.Points
            .Where(point => point.ComparisonOutputs is not null)
            .ToArray();
        var referenceCx = result.Points.Select(point => point.Reference.Cx);
        var referenceCy = result.Points.Select(point => point.Reference.Cy);
        var runtimeCx = points.Select(point => point.ComparisonOutputs!.Cx);
        var runtimeCy = points.Select(point => point.ComparisonOutputs!.Cy);
        var allX = referenceCx.Concat(runtimeCx).DefaultIfEmpty(0.0).ToArray();
        var allY = referenceCy.Concat(runtimeCy).DefaultIfEmpty(0.0).ToArray();
        var minX = allX.Min();
        var maxX = allX.Max();
        var minY = allY.Min();
        var maxY = allY.Max();
        var width = 800.0;
        var height = 520.0;
        const double padding = 70.0;

        double ScaleX(double value)
        {
            var span = Math.Max(maxX - minX, 1.0e-6);
            return padding + ((value - minX) / span * (width - (padding * 2.0)));
        }

        double ScaleY(double value)
        {
            var span = Math.Max(maxY - minY, 1.0e-6);
            return height - padding - ((value - minY) / span * (height - (padding * 2.0)));
        }

        var builder = new StringBuilder();
        builder.AppendLine("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"800\" height=\"520\" viewBox=\"0 0 800 520\">");
        builder.AppendLine("  <rect width=\"800\" height=\"520\" fill=\"#f7f4ea\" />");
        builder.AppendLine("  <rect x=\"50\" y=\"40\" width=\"700\" height=\"420\" fill=\"#fffdf7\" stroke=\"#d4cab2\" stroke-width=\"1.5\" rx=\"12\" />");
        builder.AppendLine("  <text x=\"70\" y=\"78\" font-family=\"Consolas, monospace\" font-size=\"20\" fill=\"#2f3a2f\">Paired Polar</text>");
        builder.AppendLine($"  <text x=\"70\" y=\"102\" font-family=\"Consolas, monospace\" font-size=\"12\" fill=\"#5c665c\">{Escape(result.BenchmarkCase.DisplayName)}</text>");
        builder.AppendLine($"  <text x=\"70\" y=\"120\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#5c665c\">Source: {Escape(result.BenchmarkCase.ReferenceSource.SourceId)}</text>");
        builder.AppendLine("  <text x=\"70\" y=\"138\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#5c665c\">Expected -> Actual with error / tolerance</text>");
        builder.AppendLine($"  <line x1=\"{padding.ToString("G", CultureInfo.InvariantCulture)}\" y1=\"{(height - padding).ToString("G", CultureInfo.InvariantCulture)}\" x2=\"{(width - padding).ToString("G", CultureInfo.InvariantCulture)}\" y2=\"{(height - padding).ToString("G", CultureInfo.InvariantCulture)}\" stroke=\"#6d7a6d\" stroke-width=\"1.5\" />");
        builder.AppendLine($"  <line x1=\"{padding.ToString("G", CultureInfo.InvariantCulture)}\" y1=\"{padding.ToString("G", CultureInfo.InvariantCulture)}\" x2=\"{padding.ToString("G", CultureInfo.InvariantCulture)}\" y2=\"{(height - padding).ToString("G", CultureInfo.InvariantCulture)}\" stroke=\"#6d7a6d\" stroke-width=\"1.5\" />");
        builder.AppendLine($"  <text x=\"{(width / 2.0).ToString("G", CultureInfo.InvariantCulture)}\" y=\"492\" text-anchor=\"middle\" font-family=\"Consolas, monospace\" font-size=\"12\" fill=\"#3d483d\">Cx</text>");
        builder.AppendLine("  <text x=\"24\" y=\"260\" text-anchor=\"middle\" font-family=\"Consolas, monospace\" font-size=\"12\" fill=\"#3d483d\" transform=\"rotate(-90 24 260)\">Cy</text>");

        AppendSeries(
            builder,
            result.Points.Select(point => (point.Reference.Cx, point.Reference.Cy)).ToArray(),
            ScaleX,
            ScaleY,
            "#1f6f8b",
            "Reference");
        AppendSeries(
            builder,
            points.Select(point => (point.ComparisonOutputs!.Cx, point.ComparisonOutputs!.Cy)).ToArray(),
            ScaleX,
            ScaleY,
            "#c84c09",
            "Runtime");

        builder.AppendLine("  <rect x=\"560\" y=\"60\" width=\"160\" height=\"54\" fill=\"#fffdf7\" stroke=\"#d4cab2\" stroke-width=\"1\" rx=\"10\" />");
        builder.AppendLine("  <line x1=\"578\" y1=\"82\" x2=\"618\" y2=\"82\" stroke=\"#1f6f8b\" stroke-width=\"3\" />");
        builder.AppendLine("  <text x=\"630\" y=\"86\" font-family=\"Consolas, monospace\" font-size=\"12\" fill=\"#2f3a2f\">Reference</text>");
        builder.AppendLine("  <line x1=\"578\" y1=\"100\" x2=\"618\" y2=\"100\" stroke=\"#c84c09\" stroke-width=\"3\" />");
        builder.AppendLine("  <text x=\"630\" y=\"104\" font-family=\"Consolas, monospace\" font-size=\"12\" fill=\"#2f3a2f\">Runtime</text>");
        builder.AppendLine("  <rect x=\"520\" y=\"130\" width=\"210\" height=\"132\" fill=\"#fffdf7\" stroke=\"#d4cab2\" stroke-width=\"1\" rx=\"10\" />");

        var summaryY = 150;
        foreach (var point in result.Points)
        {
            var liftError = point.Metrics?.LiftAbsError ?? double.NaN;
            var dragError = point.Metrics?.DragAbsError ?? double.NaN;
            builder.AppendLine(
                $"  <text x=\"532\" y=\"{summaryY}\" font-family=\"Consolas, monospace\" font-size=\"10\" fill=\"#2f3a2f\">a={point.AngleOfAttackDegrees.ToString("G", CultureInfo.InvariantCulture)} {Escape(point.Reference.ExpectedRuntimeStatus.ToString())} -&gt; {Escape(point.Outcome.Status.ToString())}</text>");
            builder.AppendLine(
                $"  <text x=\"532\" y=\"{summaryY + 14}\" font-family=\"Consolas, monospace\" font-size=\"10\" fill=\"#5c665c\">dL {FormatMetric(liftError)} / {FormatMetric(point.Tolerances.LiftAbs)}  dD {FormatMetric(dragError)} / {FormatMetric(point.Tolerances.DragAbs)}</text>");
            summaryY += 36;
        }

        builder.AppendLine("</svg>");

        var path = Path.Combine(outputDirectory, $"{result.BenchmarkCase.CaseId}-paired-polar.svg");
        File.WriteAllText(path, builder.ToString());
        return path;
    }

    private static void AppendSeries(
        StringBuilder builder,
        IReadOnlyList<(double X, double Y)> points,
        Func<double, double> scaleX,
        Func<double, double> scaleY,
        string color,
        string label)
    {
        if (points.Count == 0)
        {
            return;
        }

        var polyline = string.Join(
            " ",
            points.Select(point => string.Create(
                CultureInfo.InvariantCulture,
                $"{scaleX(point.X):G},{scaleY(point.Y):G}")));
        builder.AppendLine($"  <polyline fill=\"none\" stroke=\"{color}\" stroke-width=\"3\" points=\"{polyline}\" aria-label=\"{label}\" />");

        foreach (var point in points)
        {
            builder.AppendLine($"  <circle cx=\"{scaleX(point.X).ToString("G", CultureInfo.InvariantCulture)}\" cy=\"{scaleY(point.Y).ToString("G", CultureInfo.InvariantCulture)}\" r=\"4.5\" fill=\"{color}\" />");
        }
    }

    private static string Escape(string value)
    {
        return value
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);
    }

    private static string FormatMetric(double value)
    {
        return double.IsFinite(value)
            ? value.ToString("G4", CultureInfo.InvariantCulture)
            : "n/a";
    }
}
