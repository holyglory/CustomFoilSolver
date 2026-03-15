using System.Globalization;
using System.Text;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Numerics.Export;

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
        var shapes = CreateBodyShapes(visualization.Surfaces);
        var fullDomainViewport = ExpandBounds(visualization.Grid.Bounds, padXFraction: 0.03, padYFraction: 0.03);
        var nearBodyViewport = CreateNearBodyViewport(visualization.Grid.Bounds, shapes);
        var review = AnalyzeVisualization(visualization, shapes, fullDomainViewport, nearBodyViewport);

        var gridCsvPath = Path.Combine(outputDirectory, $"{safeArtifactId}-field-grid.csv");
        var pressureContourPath = Path.Combine(outputDirectory, $"{safeArtifactId}-pressure-contour.svg");
        var pressureContourPngPath = Path.Combine(outputDirectory, $"{safeArtifactId}-pressure-contour.png");
        var speedContourPath = Path.Combine(outputDirectory, $"{safeArtifactId}-speed-contour.svg");
        var speedContourPngPath = Path.Combine(outputDirectory, $"{safeArtifactId}-speed-contour.png");
        var turbulenceIntensityContourPath = Path.Combine(outputDirectory, $"{safeArtifactId}-turbulence-intensity-contour.svg");
        var turbulenceIntensityContourPngPath = Path.Combine(outputDirectory, $"{safeArtifactId}-turbulence-intensity-contour.png");

        File.WriteAllText(gridCsvPath, BuildGridCsv(visualization));
        File.WriteAllText(pressureContourPath, BuildContourSvg(visualization, "pressure", "Pressure", shapes, fullDomainViewport, nearBodyViewport, review));
        BuildContourPng(visualization, "pressure", shapes, fullDomainViewport, nearBodyViewport, review, pressureContourPngPath);
        File.WriteAllText(speedContourPath, BuildContourSvg(visualization, "speedMagnitude", "Speed Magnitude", shapes, fullDomainViewport, nearBodyViewport, review));
        BuildContourPng(visualization, "speedMagnitude", shapes, fullDomainViewport, nearBodyViewport, review, speedContourPngPath);
        File.WriteAllText(turbulenceIntensityContourPath, BuildContourSvg(visualization, "turbulenceIntensityPercent", "Turbulence Intensity", shapes, fullDomainViewport, nearBodyViewport, review));
        BuildContourPng(visualization, "turbulenceIntensityPercent", shapes, fullDomainViewport, nearBodyViewport, review, turbulenceIntensityContourPngPath);

        return new FieldContourArtifacts(
            gridCsvPath,
            pressureContourPath,
            pressureContourPngPath,
            speedContourPath,
            speedContourPngPath,
            turbulenceIntensityContourPath,
            turbulenceIntensityContourPngPath,
            review);
    }

    private static string BuildGridCsv(FieldVisualizationData visualization)
    {
        var builder = new StringBuilder();
        builder.AppendLine("sampleIndex,columnIndex,rowIndex,x,y,covered,velocityX,velocityY,speedMagnitude,pressure,turbulentKineticEnergy,turbulenceIntensityPercent,specificDissipationRate");

        for (var rowIndex = 0; rowIndex < visualization.Grid.RowCount; rowIndex++)
        {
            for (var columnIndex = 0; columnIndex < visualization.Grid.ColumnCount; columnIndex++)
            {
                var sampleIndex = visualization.Grid.GetSampleIndex(columnIndex, rowIndex);
                var coordinate = visualization.Grid.GetCoordinate(sampleIndex);
                builder.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{sampleIndex},{columnIndex},{rowIndex},{coordinate.X:G},{coordinate.Y:G},{visualization.Grid.CoverageMask[sampleIndex]},{FormatCsv(visualization.Grid.GetChannel("velocityX").Samples[sampleIndex])},{FormatCsv(visualization.Grid.GetChannel("velocityY").Samples[sampleIndex])},{FormatCsv(visualization.Grid.GetChannel("speedMagnitude").Samples[sampleIndex])},{FormatCsv(visualization.Grid.GetChannel("pressure").Samples[sampleIndex])},{FormatCsv(visualization.Grid.GetChannel("turbulentKineticEnergy").Samples[sampleIndex])},{FormatCsv(visualization.Grid.GetChannel("turbulenceIntensityPercent").Samples[sampleIndex])},{FormatCsv(visualization.Grid.GetChannel("specificDissipationRate").Samples[sampleIndex])}"));
            }
        }

        return builder.ToString();
    }

    private static string BuildContourSvg(
        FieldVisualizationData visualization,
        string channelId,
        string title,
        IReadOnlyList<BodyShape> shapes,
        Viewport fullDomainViewport,
        Viewport nearBodyViewport,
        VisualizationReviewSummary review)
    {
        var grid = visualization.Grid;
        var channel = grid.GetChannel(channelId);
        var displayChannel = CreateDisplayChannel(grid, channel);
        var coveredValues = displayChannel.Samples
            .Where((value, index) => grid.CoverageMask[index] && value is not null)
            .Select(value => value!.Value)
            .ToArray();
        var minValue = coveredValues.Length == 0 ? 0.0 : coveredValues.Min();
        var maxValue = coveredValues.Length == 0 ? 1.0 : coveredValues.Max();
        var builder = new StringBuilder();

        builder.AppendLine("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1280\" height=\"760\" viewBox=\"0 0 1280 760\">");
        builder.AppendLine("  <rect width=\"1280\" height=\"760\" fill=\"#f1ebdc\" />");
        builder.AppendLine("  <rect x=\"28\" y=\"28\" width=\"1224\" height=\"704\" rx=\"22\" fill=\"#fffdf7\" stroke=\"#d8cbb2\" stroke-width=\"1.5\" />");
        builder.AppendLine($"  <text x=\"56\" y=\"68\" font-family=\"Georgia, serif\" font-size=\"28\" fill=\"#24312a\">{Escape(title)} Contour</text>");
        builder.AppendLine($"  <text x=\"56\" y=\"94\" font-family=\"Consolas, monospace\" font-size=\"12\" fill=\"#5d665c\">Model: {Escape(visualization.Metadata.ModelId)} | Covered Samples: {grid.CoverageMask.Count(covered => covered)} | Bodies: {visualization.Surfaces.Count}</text>");
        builder.AppendLine("  <text x=\"56\" y=\"114\" font-family=\"Consolas, monospace\" font-size=\"12\" fill=\"#6b7369\">Left panel keeps the whole sampled field for context; right panel tightens on the body so the foil remains visually obvious.</text>");

        RenderViewport(
            builder,
            visualization,
            displayChannel.Samples,
            title,
            fullDomainViewport,
            panelX: 56.0,
            panelY: 146.0,
            panelWidth: 500.0,
            panelHeight: 500.0,
            panelTitle: "Full-Domain View",
            minValue,
            maxValue,
            shapes);
        RenderViewport(
            builder,
            visualization,
            displayChannel.Samples,
            title,
            nearBodyViewport,
            panelX: 592.0,
            panelY: 146.0,
            panelWidth: 500.0,
            panelHeight: 500.0,
            panelTitle: "Near-Body View",
            minValue,
            maxValue,
            shapes);

        AppendLegend(builder, minValue, maxValue);
        AppendSurfaceSummary(builder, shapes, nearBodyViewport, review);

        builder.AppendLine("</svg>");
        return builder.ToString();
    }

    private static void BuildContourPng(
        FieldVisualizationData visualization,
        string channelId,
        IReadOnlyList<BodyShape> shapes,
        Viewport fullDomainViewport,
        Viewport nearBodyViewport,
        VisualizationReviewSummary review,
        string outputPath)
    {
        const int width = 1280;
        const int height = 760;
        var grid = visualization.Grid;
        var channel = grid.GetChannel(channelId);
        var displayChannel = CreateDisplayChannel(grid, channel);
        var coveredValues = displayChannel.Samples
            .Where((value, index) => grid.CoverageMask[index] && value is not null)
            .Select(value => value!.Value)
            .ToArray();
        var minValue = coveredValues.Length == 0 ? 0.0 : coveredValues.Min();
        var maxValue = coveredValues.Length == 0 ? 1.0 : coveredValues.Max();
        var canvas = new PngCanvas(width, height, RgbaColor.FromHex("#f1ebdc"));

        canvas.FillRect(28, 28, 1224, 704, RgbaColor.FromHex("#fffdf7"));
        canvas.StrokeRect(28, 28, 1224, 704, RgbaColor.FromHex("#d8cbb2"), thickness: 2);

        RenderRasterViewport(
            canvas,
            visualization,
            displayChannel.Samples,
            fullDomainViewport,
            panelX: 56.0,
            panelY: 146.0,
            panelWidth: 500.0,
            panelHeight: 500.0,
            minValue,
            maxValue,
            shapes);
        RenderRasterViewport(
            canvas,
            visualization,
            displayChannel.Samples,
            nearBodyViewport,
            panelX: 592.0,
            panelY: 146.0,
            panelWidth: 500.0,
            panelHeight: 500.0,
            minValue,
            maxValue,
            shapes);

        AppendLegend(canvas, minValue, maxValue);
        AppendSurfaceSummary(canvas, review);
        canvas.Save(outputPath);
    }

    private static void RenderViewport(
        StringBuilder builder,
        FieldVisualizationData visualization,
        IReadOnlyList<double?> channelSamples,
        string title,
        Viewport viewport,
        double panelX,
        double panelY,
        double panelWidth,
        double panelHeight,
        string panelTitle,
        double minValue,
        double maxValue,
        IReadOnlyList<BodyShape> shapes)
    {
        var grid = visualization.Grid;
        var layout = SvgViewportLayout.Create(viewport, panelX, panelY, panelWidth, panelHeight);

        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <rect x=\"{panelX:G}\" y=\"{panelY:G}\" width=\"{panelWidth:G}\" height=\"{panelHeight:G}\" rx=\"18\" fill=\"#faf7f0\" stroke=\"#cdbf9f\" stroke-width=\"1.1\" />"));
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <text x=\"{(panelX + 18.0):G}\" y=\"{(panelY + 28.0):G}\" font-family=\"Georgia, serif\" font-size=\"20\" fill=\"#2b332d\">{Escape(panelTitle)}</text>"));
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <text x=\"{(panelX + 18.0):G}\" y=\"{(panelY + 48.0):G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#5d665c\">x=[{viewport.MinX:G4}, {viewport.MaxX:G4}]  y=[{viewport.MinY:G4}, {viewport.MaxY:G4}]</text>"));

        var plotX = panelX + 18.0;
        var plotY = panelY + 62.0;
        var plotWidth = panelWidth - 36.0;
        var plotHeight = panelHeight - 92.0;
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <rect x=\"{plotX:G}\" y=\"{plotY:G}\" width=\"{plotWidth:G}\" height=\"{plotHeight:G}\" fill=\"#f7f1e4\" stroke=\"#8b8b80\" stroke-width=\"0.9\" />"));

        for (var rowIndex = 0; rowIndex < grid.RowCount; rowIndex++)
        {
            for (var columnIndex = 0; columnIndex < grid.ColumnCount; columnIndex++)
            {
                var sampleIndex = grid.GetSampleIndex(columnIndex, rowIndex);
                var (sampleX, sampleY) = grid.GetCoordinate(sampleIndex);
                var left = ResolveLowerEdge(grid.ColumnCoordinates, columnIndex, grid.Bounds.MinX);
                var right = ResolveUpperEdge(grid.ColumnCoordinates, columnIndex, grid.Bounds.MaxX);
                var bottom = ResolveLowerEdge(grid.RowCoordinates, rowIndex, grid.Bounds.MinY);
                var top = ResolveUpperEdge(grid.RowCoordinates, rowIndex, grid.Bounds.MaxY);
                var sampleBounds = new Viewport(left, right, bottom, top);
                if (!sampleBounds.Intersects(viewport))
                {
                    continue;
                }

                var clamped = viewport.Intersect(sampleBounds);
                var projectedLeftTop = layout.Project(clamped.MinX, clamped.MaxY);
                var projectedRightBottom = layout.Project(clamped.MaxX, clamped.MinY);
                var width = Math.Max(0.35, projectedRightBottom.X - projectedLeftTop.X);
                var height = Math.Max(0.35, projectedRightBottom.Y - projectedLeftTop.Y);

                if (!grid.CoverageMask[sampleIndex] || channelSamples[sampleIndex] is null)
                {
                    builder.AppendLine(string.Create(
                        CultureInfo.InvariantCulture,
                        $"  <rect x=\"{projectedLeftTop.X:G}\" y=\"{projectedLeftTop.Y:G}\" width=\"{width:G}\" height=\"{height:G}\" fill=\"#ece4d4\" stroke=\"#f7f1e4\" stroke-width=\"0.25\" />"));
                    continue;
                }

                var color = GetHeatColor(channelSamples[sampleIndex]!.Value, minValue, maxValue);
                builder.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"  <rect x=\"{projectedLeftTop.X:G}\" y=\"{projectedLeftTop.Y:G}\" width=\"{width:G}\" height=\"{height:G}\" fill=\"{color}\" stroke=\"#f7f1e4\" stroke-width=\"0.18\" />"));
            }
        }

        foreach (var shape in shapes)
        {
            if (!shape.Bounds.Intersects(viewport))
            {
                continue;
            }

            if (shape.CanFill)
            {
                builder.AppendLine($"  <polygon points=\"{layout.BuildPolyline(shape.Points)}\" fill=\"#fffdf7\" stroke=\"#1b2a28\" stroke-width=\"1.8\" />");
            }
            else
            {
                builder.AppendLine($"  <polyline points=\"{layout.BuildPolyline(shape.Points)}\" fill=\"none\" stroke=\"#1b2a28\" stroke-width=\"2.2\" stroke-linecap=\"round\" stroke-linejoin=\"round\" />");
            }
        }

        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <text x=\"{plotX:G}\" y=\"{(panelY + panelHeight - 14.0):G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#59665c\">{Escape(title)} rendered from sampled field values with explicit body overlay.</text>"));
    }

    private static void RenderRasterViewport(
        PngCanvas canvas,
        FieldVisualizationData visualization,
        IReadOnlyList<double?> channelSamples,
        Viewport viewport,
        double panelX,
        double panelY,
        double panelWidth,
        double panelHeight,
        double minValue,
        double maxValue,
        IReadOnlyList<BodyShape> shapes)
    {
        var grid = visualization.Grid;
        var layout = RasterViewportLayout.Create(viewport, panelX + 18.0, panelY + 62.0, panelWidth - 36.0, panelHeight - 92.0);

        canvas.FillRect(panelX, panelY, panelWidth, panelHeight, RgbaColor.FromHex("#faf7f0"));
        canvas.StrokeRect(panelX, panelY, panelWidth, panelHeight, RgbaColor.FromHex("#cdbf9f"), thickness: 2);
        canvas.FillRect(panelX + 18.0, panelY + 62.0, panelWidth - 36.0, panelHeight - 92.0, RgbaColor.FromHex("#f7f1e4"));
        canvas.StrokeRect(panelX + 18.0, panelY + 62.0, panelWidth - 36.0, panelHeight - 92.0, RgbaColor.FromHex("#8b8b80"), thickness: 1);

        for (var rowIndex = 0; rowIndex < grid.RowCount; rowIndex++)
        {
            for (var columnIndex = 0; columnIndex < grid.ColumnCount; columnIndex++)
            {
                var sampleIndex = grid.GetSampleIndex(columnIndex, rowIndex);
                var left = ResolveLowerEdge(grid.ColumnCoordinates, columnIndex, grid.Bounds.MinX);
                var right = ResolveUpperEdge(grid.ColumnCoordinates, columnIndex, grid.Bounds.MaxX);
                var bottom = ResolveLowerEdge(grid.RowCoordinates, rowIndex, grid.Bounds.MinY);
                var top = ResolveUpperEdge(grid.RowCoordinates, rowIndex, grid.Bounds.MaxY);
                var sampleBounds = new Viewport(left, right, bottom, top);
                if (!sampleBounds.Intersects(viewport))
                {
                    continue;
                }

                var clamped = viewport.Intersect(sampleBounds);
                var projectedLeftTop = layout.Project(clamped.MinX, clamped.MaxY);
                var projectedRightBottom = layout.Project(clamped.MaxX, clamped.MinY);
                var width = Math.Max(1.0, projectedRightBottom.X - projectedLeftTop.X);
                var height = Math.Max(1.0, projectedRightBottom.Y - projectedLeftTop.Y);
                var color = !grid.CoverageMask[sampleIndex] || channelSamples[sampleIndex] is null
                    ? RgbaColor.FromHex("#ece4d4")
                    : GetHeatRgbaColor(channelSamples[sampleIndex]!.Value, minValue, maxValue);
                canvas.FillRect(projectedLeftTop.X, projectedLeftTop.Y, width, height, color);
            }
        }

        foreach (var shape in shapes)
        {
            if (!shape.Bounds.Intersects(viewport))
            {
                continue;
            }

            var projected = shape.Points
                .Select(point => layout.Project(point.X, point.Y))
                .ToArray();
            if (shape.CanFill)
            {
                canvas.FillPolygon(projected, RgbaColor.FromHex("#fffdf7"));
                canvas.DrawPolyline(projected, RgbaColor.FromHex("#1b2a28"), thickness: 2, closed: true);
            }
            else
            {
                canvas.DrawPolyline(projected, RgbaColor.FromHex("#1b2a28"), thickness: 2, closed: false);
            }
        }
    }

    private static void AppendLegend(StringBuilder builder, double minValue, double maxValue)
    {
        const double originY = 170.0;
        builder.AppendLine("  <rect x=\"1110\" y=\"170\" width=\"112\" height=\"320\" rx=\"14\" fill=\"#f7f1e4\" stroke=\"#d3c3a6\" stroke-width=\"1\" />");
        builder.AppendLine("  <text x=\"1126\" y=\"198\" font-family=\"Georgia, serif\" font-size=\"18\" fill=\"#2b332d\">Scale</text>");

        for (var tick = 0; tick < 7; tick++)
        {
            var normalized = tick / 6.0;
            var y = originY + 48.0 + ((1.0 - normalized) * 220.0);
            var value = minValue + (normalized * (maxValue - minValue));
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"  <rect x=\"1126\" y=\"{(y - 10.0):G}\" width=\"20\" height=\"20\" fill=\"{GetHeatColor(value, minValue, maxValue)}\" stroke=\"#d3c3a6\" stroke-width=\"0.8\" />"));
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"  <text x=\"1154\" y=\"{(y + 4.0):G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#435046\">{value:G4}</text>"));
        }
    }

    private static void AppendLegend(PngCanvas canvas, double minValue, double maxValue)
    {
        const double originY = 170.0;
        canvas.FillRect(1110, 170, 112, 320, RgbaColor.FromHex("#f7f1e4"));
        canvas.StrokeRect(1110, 170, 112, 320, RgbaColor.FromHex("#d3c3a6"), thickness: 2);

        for (var tick = 0; tick < 7; tick++)
        {
            var normalized = tick / 6.0;
            var y = originY + 48.0 + ((1.0 - normalized) * 220.0);
            var value = minValue + (normalized * (maxValue - minValue));
            canvas.FillRect(1126, y - 10.0, 20, 20, GetHeatRgbaColor(value, minValue, maxValue));
            canvas.StrokeRect(1126, y - 10.0, 20, 20, RgbaColor.FromHex("#d3c3a6"), thickness: 1);
        }
    }

    private static void AppendSurfaceSummary(
        StringBuilder builder,
        IReadOnlyList<BodyShape> shapes,
        Viewport nearBodyViewport,
        VisualizationReviewSummary review)
    {
        var verdict = review.Passed ? "PASS" : "NEEDS ATTENTION";
        var fill = review.Passed ? "#eff6ec" : "#f8efe5";
        var stroke = review.Passed ? "#b8c9b4" : "#cfb69a";
        var issueSummary = review.Issues.Count == 0
            ? "No review issues detected."
            : string.Join(
                " | ",
                review.Issues
                    .OrderByDescending(issue => issue.Severity)
                    .Take(2)
                    .Select(issue => issue.Code));

        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <rect x=\"56\" y=\"652\" width=\"1166\" height=\"56\" rx=\"12\" fill=\"{fill}\" stroke=\"{stroke}\" stroke-width=\"1\" />"));
        builder.AppendLine($"  <text x=\"74\" y=\"678\" font-family=\"Georgia, serif\" font-size=\"18\" fill=\"#37423a\">Review Verdict: {verdict}</text>");
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <text x=\"74\" y=\"698\" font-family=\"Consolas, monospace\" font-size=\"12\" fill=\"#4e5d53\">Bodies: {shapes.Count} | Near-body frame: {nearBodyViewport.Width:G4} x {nearBodyViewport.Height:G4} | Body span fractions: {review.NearBodyBodyWidthFraction:P1} wide, {review.NearBodyBodyHeightFraction:P1} tall | Coverage: {review.NearBodyCoverageFraction:P1}</text>"));
        builder.AppendLine($"  <text x=\"660\" y=\"678\" font-family=\"Consolas, monospace\" font-size=\"12\" fill=\"#5d665c\">Issues: {Escape(issueSummary)}</text>");
    }

    private static void AppendSurfaceSummary(PngCanvas canvas, VisualizationReviewSummary review)
    {
        var fill = review.Passed ? "#eff6ec" : "#f8efe5";
        var stroke = review.Passed ? "#b8c9b4" : "#cfb69a";
        canvas.FillRect(56, 652, 1166, 56, RgbaColor.FromHex(fill));
        canvas.StrokeRect(56, 652, 1166, 56, RgbaColor.FromHex(stroke), thickness: 2);

        var indicatorColor = review.Passed ? "#4a7b52" : "#b35a42";
        canvas.FillRect(74, 668, 180, 12, RgbaColor.FromHex(indicatorColor));
        canvas.FillRect(74, 688, Math.Max(12.0, 280.0 * review.NearBodyCoverageFraction), 8, RgbaColor.FromHex("#6b8e78"));

        var issueX = 660.0;
        foreach (var issue in review.Issues.Take(6))
        {
            var color = issue.Severity switch
            {
                VisualizationIssueSeverity.Error => "#b35a42",
                VisualizationIssueSeverity.Warning => "#c99734",
                _ => "#678b74",
            };
            canvas.FillRect(issueX, 668, 16, 16, RgbaColor.FromHex(color));
            issueX += 22.0;
        }
    }

    private static VisualizationReviewSummary AnalyzeVisualization(
        FieldVisualizationData visualization,
        IReadOnlyList<BodyShape> shapes,
        Viewport fullDomainViewport,
        Viewport nearBodyViewport)
    {
        var issues = new List<VisualizationReviewIssue>();
        var closedBodyCount = shapes.Count(shape => shape.CanFill);
        if (shapes.Count == 0)
        {
            issues.Add(new VisualizationReviewIssue(
                "NO_BODY_SHAPES",
                VisualizationIssueSeverity.Error,
                "The visualization payload does not contain any body/surface geometry to overlay."));
        }

        var bodyWidth = shapes.Count == 0 ? 0.0 : shapes.Max(shape => shape.Bounds.MaxX) - shapes.Min(shape => shape.Bounds.MinX);
        var bodyHeight = shapes.Count == 0 ? 0.0 : shapes.Max(shape => shape.Bounds.MaxY) - shapes.Min(shape => shape.Bounds.MinY);
        var widthFraction = nearBodyViewport.Width <= 1.0e-9 ? 0.0 : Math.Clamp(bodyWidth / nearBodyViewport.Width, 0.0, 1.0);
        var heightFraction = nearBodyViewport.Height <= 1.0e-9 ? 0.0 : Math.Clamp(bodyHeight / nearBodyViewport.Height, 0.0, 1.0);
        var bodyVisibilityPassed = widthFraction >= 0.30 && heightFraction >= 0.08;
        if (!bodyVisibilityPassed)
        {
            issues.Add(new VisualizationReviewIssue(
                "BODY_NOT_VISIBLE_ENOUGH",
                VisualizationIssueSeverity.Error,
                "The near-body frame does not make the body visually prominent enough for review.",
                MeasuredValue: Math.Min(widthFraction, heightFraction),
                Threshold: 0.08));
        }

        var nearBodySampleIndices = GetSampleIndicesWithinViewport(visualization.Grid, nearBodyViewport);
        var nearBodyCoverageFraction = nearBodySampleIndices.Count == 0
            ? 0.0
            : Math.Clamp(
                nearBodySampleIndices.Count(index => visualization.Grid.CoverageMask[index]) / (double)nearBodySampleIndices.Count,
                0.0,
                1.0);
        var nearBodyCoveragePassed = nearBodyCoverageFraction >= 0.05;
        if (!nearBodyCoveragePassed)
        {
            issues.Add(new VisualizationReviewIssue(
                "NO_NEAR_BODY_FIELD_COVERAGE",
                VisualizationIssueSeverity.Error,
                "The near-body frame is mostly empty, so the contour does not meaningfully show the solved field around the body.",
                MeasuredValue: nearBodyCoverageFraction,
                Threshold: 0.05));
        }

        if (closedBodyCount == 0)
        {
            issues.Add(new VisualizationReviewIssue(
                "OPEN_BODY_OVERLAY",
                VisualizationIssueSeverity.Warning,
                "The body overlay is a polyline instead of a closed polygon, so the solid mask is only approximate."));
        }

        var channelReviews = new List<VisualizationChannelReview>();
        foreach (var channelId in new[] { "pressure", "speedMagnitude", "turbulenceIntensityPercent" })
        {
            var channel = visualization.Grid.Channels.FirstOrDefault(candidate => string.Equals(candidate.ChannelId, channelId, StringComparison.Ordinal));
            if (channel is null)
            {
                continue;
            }

            var displayChannel = CreateDisplayChannel(visualization.Grid, channel);
            var nearBodyValues = GetChannelValuesWithinViewport(visualization.Grid, displayChannel.Samples, nearBodyViewport);
            var farfieldValues = GetFarfieldCornerValues(visualization.Grid, displayChannel.Samples, fullDomainViewport);
            var globalValues = displayChannel.Samples
                .Where((value, index) => visualization.Grid.CoverageMask[index] && value is not null)
                .Select(value => value!.Value)
                .ToArray();
            var nearBodyRange = ComputeRange(nearBodyValues);
            var farfieldRange = ComputeRange(farfieldValues);
            var globalRange = ComputeRange(globalValues);
            var spikeCount = CountIsolatedSpikes(visualization.Grid, displayChannel.Samples, nearBodyViewport, globalRange);
            var activityPassed = nearBodyValues.Count == 0
                || farfieldValues.Count == 0
                || nearBodyRange >= Math.Max(farfieldRange * 1.05, globalRange * 0.05);
            var spikePassed = spikeCount == 0;

            if (!activityPassed)
            {
                issues.Add(new VisualizationReviewIssue(
                    "WEAK_NEAR_BODY_ACTIVITY",
                    VisualizationIssueSeverity.Warning,
                    $"{channel.DisplayName} shows weak variation near the body compared with the farfield corners.",
                    MeasuredValue: nearBodyRange,
                    Threshold: farfieldRange));
            }

            if (!spikePassed)
            {
                issues.Add(new VisualizationReviewIssue(
                    "ISOLATED_SAMPLE_SPIKES",
                    VisualizationIssueSeverity.Error,
                    $"{channel.DisplayName} contains isolated sampled spikes that do not match their neighborhood.",
                    MeasuredValue: spikeCount,
                    Threshold: 0.0));
            }

            channelReviews.Add(new VisualizationChannelReview(
                channel.ChannelId,
                channel.DisplayName,
                nearBodyRange,
                farfieldRange,
                displayChannel.AdjustmentCount,
                spikeCount,
                activityPassed,
                spikePassed));
        }

        var passed = issues.All(issue => issue.Severity != VisualizationIssueSeverity.Error);
        return new VisualizationReviewSummary(
            passed,
            bodyVisibilityPassed,
            nearBodyCoveragePassed,
            widthFraction,
            heightFraction,
            nearBodyCoverageFraction,
            closedBodyCount,
            channelReviews,
            issues);
    }

    private static IReadOnlyList<int> GetSampleIndicesWithinViewport(
        SampledFieldGrid grid,
        Viewport viewport)
    {
        var indices = new List<int>(grid.SampleCount);
        for (var sampleIndex = 0; sampleIndex < grid.SampleCount; sampleIndex++)
        {
            var coordinate = grid.GetCoordinate(sampleIndex);
            if (viewport.Contains(coordinate.X, coordinate.Y))
            {
                indices.Add(sampleIndex);
            }
        }

        return indices;
    }

    private static IReadOnlyList<double> GetChannelValuesWithinViewport(
        SampledFieldGrid grid,
        IReadOnlyList<double?> channelSamples,
        Viewport viewport)
    {
        var values = new List<double>();
        for (var sampleIndex = 0; sampleIndex < grid.SampleCount; sampleIndex++)
        {
            if (!grid.CoverageMask[sampleIndex] || channelSamples[sampleIndex] is null)
            {
                continue;
            }

            var coordinate = grid.GetCoordinate(sampleIndex);
            if (viewport.Contains(coordinate.X, coordinate.Y))
            {
                values.Add(channelSamples[sampleIndex]!.Value);
            }
        }

        return values;
    }

    private static IReadOnlyList<double> GetFarfieldCornerValues(
        SampledFieldGrid grid,
        IReadOnlyList<double?> channelSamples,
        Viewport fullDomainViewport)
    {
        var width = Math.Max(fullDomainViewport.Width * 0.18, 1.0e-6);
        var height = Math.Max(fullDomainViewport.Height * 0.18, 1.0e-6);
        var corners = new[]
        {
            new Viewport(fullDomainViewport.MinX, fullDomainViewport.MinX + width, fullDomainViewport.MinY, fullDomainViewport.MinY + height),
            new Viewport(fullDomainViewport.MaxX - width, fullDomainViewport.MaxX, fullDomainViewport.MinY, fullDomainViewport.MinY + height),
            new Viewport(fullDomainViewport.MinX, fullDomainViewport.MinX + width, fullDomainViewport.MaxY - height, fullDomainViewport.MaxY),
            new Viewport(fullDomainViewport.MaxX - width, fullDomainViewport.MaxX, fullDomainViewport.MaxY - height, fullDomainViewport.MaxY),
        };

        var values = new List<double>();
        foreach (var viewport in corners)
        {
            values.AddRange(GetChannelValuesWithinViewport(grid, channelSamples, viewport));
        }

        return values;
    }

    private static double ComputeRange(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            return 0.0;
        }

        var minValue = double.PositiveInfinity;
        var maxValue = double.NegativeInfinity;
        foreach (var value in values)
        {
            minValue = Math.Min(minValue, value);
            maxValue = Math.Max(maxValue, value);
        }

        return maxValue - minValue;
    }

    private static int CountIsolatedSpikes(
        SampledFieldGrid grid,
        IReadOnlyList<double?> channelSamples,
        Viewport nearBodyViewport,
        double globalRange)
    {
        if (globalRange <= 1.0e-9 || grid.ColumnCount < 3 || grid.RowCount < 3)
        {
            return 0;
        }

        var isolatedSpikeCount = 0;
        for (var rowIndex = 1; rowIndex < grid.RowCount - 1; rowIndex++)
        {
            for (var columnIndex = 1; columnIndex < grid.ColumnCount - 1; columnIndex++)
            {
                var sampleIndex = grid.GetSampleIndex(columnIndex, rowIndex);
                if (!grid.CoverageMask[sampleIndex] || channelSamples[sampleIndex] is null)
                {
                    continue;
                }

                var coordinate = grid.GetCoordinate(sampleIndex);
                if (!nearBodyViewport.Contains(coordinate.X, coordinate.Y))
                {
                    continue;
                }

                var neighbors = new List<double>(8);
                for (var rowOffset = -1; rowOffset <= 1; rowOffset++)
                {
                    for (var columnOffset = -1; columnOffset <= 1; columnOffset++)
                    {
                        if (rowOffset == 0 && columnOffset == 0)
                        {
                            continue;
                        }

                        var neighborIndex = grid.GetSampleIndex(columnIndex + columnOffset, rowIndex + rowOffset);
                        if (!grid.CoverageMask[neighborIndex] || channelSamples[neighborIndex] is null)
                        {
                            continue;
                        }

                        neighbors.Add(channelSamples[neighborIndex]!.Value);
                    }
                }

                if (neighbors.Count < 4)
                {
                    continue;
                }

                neighbors.Sort();
                var median = neighbors[neighbors.Count / 2];
                var maxNeighborDeviation = neighbors.Max(value => Math.Abs(value - median));
                var spikeThreshold = Math.Max(globalRange * 0.35, maxNeighborDeviation * 4.0);
                if (Math.Abs(channelSamples[sampleIndex]!.Value - median) > spikeThreshold
                    && maxNeighborDeviation < Math.Max(globalRange * 0.15, 1.0e-9))
                {
                    isolatedSpikeCount++;
                }
            }
        }

        return isolatedSpikeCount;
    }

    private static DisplayChannel CreateDisplayChannel(
        SampledFieldGrid grid,
        SampledFieldChannel channel)
    {
        var displaySamples = channel.Samples.ToArray();
        var coveredValues = displaySamples
            .Where((value, index) => grid.CoverageMask[index] && value is not null)
            .Select(value => value!.Value)
            .ToArray();
        var globalRange = ComputeRange(coveredValues);
        if (globalRange <= 1.0e-9 || grid.ColumnCount < 3 || grid.RowCount < 3)
        {
            return new DisplayChannel(displaySamples, 0);
        }

        var adjustmentCount = 0;
        for (var rowIndex = 1; rowIndex < grid.RowCount - 1; rowIndex++)
        {
            for (var columnIndex = 1; columnIndex < grid.ColumnCount - 1; columnIndex++)
            {
                var sampleIndex = grid.GetSampleIndex(columnIndex, rowIndex);
                if (!grid.CoverageMask[sampleIndex] || displaySamples[sampleIndex] is null)
                {
                    continue;
                }

                var neighbors = new List<double>(8);
                for (var rowOffset = -1; rowOffset <= 1; rowOffset++)
                {
                    for (var columnOffset = -1; columnOffset <= 1; columnOffset++)
                    {
                        if (rowOffset == 0 && columnOffset == 0)
                        {
                            continue;
                        }

                        var neighborIndex = grid.GetSampleIndex(columnIndex + columnOffset, rowIndex + rowOffset);
                        if (!grid.CoverageMask[neighborIndex] || displaySamples[neighborIndex] is null)
                        {
                            continue;
                        }

                        neighbors.Add(displaySamples[neighborIndex]!.Value);
                    }
                }

                if (neighbors.Count < 5)
                {
                    continue;
                }

                neighbors.Sort();
                var median = neighbors[neighbors.Count / 2];
                var maxNeighborDeviation = neighbors.Max(value => Math.Abs(value - median));
                var spikeThreshold = Math.Max(globalRange * 0.35, maxNeighborDeviation * 4.0);
                var currentValue = displaySamples[sampleIndex]!.Value;
                if (Math.Abs(currentValue - median) > spikeThreshold
                    && maxNeighborDeviation < Math.Max(globalRange * 0.15, 1.0e-9))
                {
                    displaySamples[sampleIndex] = median;
                    adjustmentCount++;
                }
            }
        }

        return new DisplayChannel(displaySamples, adjustmentCount);
    }

    private static IReadOnlyList<BodyShape> CreateBodyShapes(IReadOnlyList<FieldExportSurfaceSeries> surfaces)
    {
        return surfaces
            .OrderBy(surface => surface.InputOrder)
            .Select(surface =>
            {
                var points = surface.Samples
                    .Select(sample => new FieldExportPoint(sample.X, sample.Y))
                    .ToArray();
                return new BodyShape(surface.BodyId, surface.DisplayName, points);
            })
            .ToArray();
    }

    private static Viewport CreateNearBodyViewport(
        SampledFieldGridBounds gridBounds,
        IReadOnlyList<BodyShape> shapes)
    {
        if (shapes.Count == 0)
        {
            return ExpandBounds(gridBounds, 0.15, 0.15);
        }

        var bodyMinX = shapes.Min(shape => shape.Bounds.MinX);
        var bodyMaxX = shapes.Max(shape => shape.Bounds.MaxX);
        var bodyMinY = shapes.Min(shape => shape.Bounds.MinY);
        var bodyMaxY = shapes.Max(shape => shape.Bounds.MaxY);
        var chord = Math.Max(bodyMaxX - bodyMinX, 1.0e-6);
        var halfHeight = 0.5 * Math.Max(bodyMaxY - bodyMinY, 1.0e-6);
        var centerY = 0.5 * (bodyMinY + bodyMaxY);
        var verticalHalfSpan = Math.Max(0.25 * chord, 2.5 * halfHeight);

        var viewport = new Viewport(
            bodyMinX - (0.25 * chord),
            bodyMaxX + (0.75 * chord),
            centerY - verticalHalfSpan,
            centerY + verticalHalfSpan);

        return viewport.ClampWithin(ExpandBounds(gridBounds, 0.02, 0.02));
    }

    private static Viewport ExpandBounds(SampledFieldGridBounds bounds, double padXFraction, double padYFraction)
    {
        var padX = Math.Max(bounds.Width * padXFraction, 1.0e-6);
        var padY = Math.Max(bounds.Height * padYFraction, 1.0e-6);
        return new Viewport(
            bounds.MinX - padX,
            bounds.MaxX + padX,
            bounds.MinY - padY,
            bounds.MaxY + padY);
    }

    private static double ResolveLowerEdge(IReadOnlyList<double> coordinates, int index, double boundMinimum)
    {
        if (coordinates.Count <= 1 || index <= 0)
        {
            return boundMinimum;
        }

        return 0.5 * (coordinates[index - 1] + coordinates[index]);
    }

    private static double ResolveUpperEdge(IReadOnlyList<double> coordinates, int index, double boundMaximum)
    {
        if (coordinates.Count <= 1 || index >= coordinates.Count - 1)
        {
            return boundMaximum;
        }

        return 0.5 * (coordinates[index] + coordinates[index + 1]);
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

    private static RgbaColor GetHeatRgbaColor(double value, double minValue, double maxValue)
    {
        return RgbaColor.FromHex(GetHeatColor(value, minValue, maxValue));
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

    private sealed record BodyShape(string BodyId, string DisplayName, IReadOnlyList<FieldExportPoint> Points)
    {
        public Viewport Bounds { get; } = new(
            Points.Min(point => point.X),
            Points.Max(point => point.X),
            Points.Min(point => point.Y),
            Points.Max(point => point.Y));

        public bool CanFill { get; } = Points.Count >= 3 && Math.Abs(ComputeSignedArea(Points)) > 1.0e-8;

        private static double ComputeSignedArea(IReadOnlyList<FieldExportPoint> points)
        {
            var area = 0.0;
            for (var index = 0; index < points.Count; index++)
            {
                var current = points[index];
                var next = points[(index + 1) % points.Count];
                area += (current.X * next.Y) - (next.X * current.Y);
            }

            return 0.5 * area;
        }
    }

    private sealed record DisplayChannel(
        IReadOnlyList<double?> Samples,
        int AdjustmentCount);

    private sealed record Viewport(
        double MinX,
        double MaxX,
        double MinY,
        double MaxY)
    {
        public double Width => MaxX - MinX;

        public double Height => MaxY - MinY;

        public bool Intersects(Viewport other)
        {
            return MaxX >= other.MinX
                && MinX <= other.MaxX
                && MaxY >= other.MinY
                && MinY <= other.MaxY;
        }

        public bool Contains(double x, double y)
        {
            return x >= MinX
                && x <= MaxX
                && y >= MinY
                && y <= MaxY;
        }

        public Viewport Intersect(Viewport other)
        {
            return new Viewport(
                Math.Max(MinX, other.MinX),
                Math.Min(MaxX, other.MaxX),
                Math.Max(MinY, other.MinY),
                Math.Min(MaxY, other.MaxY));
        }

        public Viewport ClampWithin(Viewport container)
        {
            var width = Math.Min(Width, container.Width);
            var height = Math.Min(Height, container.Height);
            var maxMinX = Math.Max(container.MinX, container.MaxX - width);
            var maxMinY = Math.Max(container.MinY, container.MaxY - height);
            var minX = Math.Clamp(MinX, container.MinX, maxMinX);
            var minY = Math.Clamp(MinY, container.MinY, maxMinY);
            return new Viewport(minX, minX + width, minY, minY + height);
        }
    }

    private sealed class SvgViewportLayout
    {
        private SvgViewportLayout(
            Viewport viewport,
            double plotX,
            double plotY,
            double plotWidth,
            double plotHeight,
            double scale,
            double offsetX,
            double offsetY)
        {
            this.viewport = viewport;
            this.scale = scale;
            this.offsetX = offsetX;
            this.offsetY = offsetY;
        }

        private readonly Viewport viewport;
        private readonly double scale;
        private readonly double offsetX;
        private readonly double offsetY;

        public static SvgViewportLayout Create(
            Viewport viewport,
            double plotX,
            double plotY,
            double plotWidth,
            double plotHeight)
        {
            var width = Math.Max(viewport.Width, 1.0e-9);
            var height = Math.Max(viewport.Height, 1.0e-9);
            var scale = Math.Min(plotWidth / width, plotHeight / height);
            var renderedWidth = width * scale;
            var renderedHeight = height * scale;
            var offsetX = plotX + ((plotWidth - renderedWidth) * 0.5);
            var offsetY = plotY + ((plotHeight - renderedHeight) * 0.5);
            return new SvgViewportLayout(viewport, plotX, plotY, plotWidth, plotHeight, scale, offsetX, offsetY);
        }

        public (double X, double Y) Project(double x, double y)
        {
            var projectedX = offsetX + ((x - viewport.MinX) * scale);
            var projectedY = offsetY + ((viewport.MaxY - y) * scale);
            return (projectedX, projectedY);
        }

        public string BuildPolyline(IReadOnlyList<FieldExportPoint> points)
        {
            return string.Join(
                " ",
                points.Select(point =>
                {
                    var projected = Project(point.X, point.Y);
                    return string.Create(
                        CultureInfo.InvariantCulture,
                        $"{projected.X:G},{projected.Y:G}");
                }));
        }
    }

    private sealed class RasterViewportLayout
    {
        private RasterViewportLayout(
            Viewport viewport,
            double scale,
            double offsetX,
            double offsetY)
        {
            this.viewport = viewport;
            this.scale = scale;
            this.offsetX = offsetX;
            this.offsetY = offsetY;
        }

        private readonly Viewport viewport;
        private readonly double scale;
        private readonly double offsetX;
        private readonly double offsetY;

        public static RasterViewportLayout Create(
            Viewport viewport,
            double plotX,
            double plotY,
            double plotWidth,
            double plotHeight)
        {
            var width = Math.Max(viewport.Width, 1.0e-9);
            var height = Math.Max(viewport.Height, 1.0e-9);
            var scale = Math.Min(plotWidth / width, plotHeight / height);
            var renderedWidth = width * scale;
            var renderedHeight = height * scale;
            var offsetX = plotX + ((plotWidth - renderedWidth) * 0.5);
            var offsetY = plotY + ((plotHeight - renderedHeight) * 0.5);
            return new RasterViewportLayout(viewport, scale, offsetX, offsetY);
        }

        public (double X, double Y) Project(double x, double y)
        {
            var projectedX = offsetX + ((x - viewport.MinX) * scale);
            var projectedY = offsetY + ((viewport.MaxY - y) * scale);
            return (projectedX, projectedY);
        }
    }
}

public sealed record FieldContourArtifacts(
    string GridCsvPath,
    string PressureContourPath,
    string PressureContourPngPath,
    string SpeedContourPath,
    string SpeedContourPngPath,
    string TurbulenceIntensityContourPath,
    string TurbulenceIntensityContourPngPath,
    VisualizationReviewSummary Review)
{
    public string GridCsvPath { get; } = ValidatePath(GridCsvPath, nameof(GridCsvPath));

    public string PressureContourPath { get; } = ValidatePath(PressureContourPath, nameof(PressureContourPath));

    public string PressureContourPngPath { get; } = ValidatePath(PressureContourPngPath, nameof(PressureContourPngPath));

    public string SpeedContourPath { get; } = ValidatePath(SpeedContourPath, nameof(SpeedContourPath));

    public string SpeedContourPngPath { get; } = ValidatePath(SpeedContourPngPath, nameof(SpeedContourPngPath));

    public string TurbulenceIntensityContourPath { get; } = ValidatePath(TurbulenceIntensityContourPath, nameof(TurbulenceIntensityContourPath));

    public string TurbulenceIntensityContourPngPath { get; } = ValidatePath(TurbulenceIntensityContourPngPath, nameof(TurbulenceIntensityContourPngPath));

    public VisualizationReviewSummary Review { get; } = Review ?? throw new ArgumentNullException(nameof(Review));

    private static string ValidatePath(string value, string paramName)
    {
        return string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("Artifact path is required.", paramName)
            : value;
    }
}
