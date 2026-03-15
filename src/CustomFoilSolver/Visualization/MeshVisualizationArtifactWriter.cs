using System.Globalization;
using System.Text;
using System.Text.Json;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Diagnostics;
using CustomFoilSolver.Meshing.Domain;

namespace CustomFoilSolver.Visualization;

public sealed class MeshVisualizationArtifactWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
    };

    public MeshVisualizationBundle Write(
        SolverMesh mesh,
        MeshGenerationResult meshResult,
        MeshVisualizationRequestOptions options,
        string outputRoot,
        string artifactId)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(meshResult);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(artifactId);

        var safeArtifactId = VisualizationPathUtilities.SanitizePathSegment(artifactId);
        var outputDirectory = Path.Combine(outputRoot, safeArtifactId);
        Directory.CreateDirectory(outputDirectory);

        var analysis = MeshVisualizationAnalysis.Create(mesh, meshResult);
        var fullDomainSvgPath = Path.Combine(outputDirectory, $"{safeArtifactId}-mesh-full-domain.svg");
        var nearBodySvgPath = Path.Combine(outputDirectory, $"{safeArtifactId}-mesh-near-body.svg");
        var boundaryLayerSvgPath = Path.Combine(outputDirectory, $"{safeArtifactId}-mesh-boundary-layer.svg");
        var wakeGapSvgPath = Path.Combine(outputDirectory, $"{safeArtifactId}-mesh-wake-gap.svg");
        var qualityOverlaySvgPath = Path.Combine(outputDirectory, $"{safeArtifactId}-mesh-quality-overlay.svg");
        var jsonSummaryPath = Path.Combine(outputDirectory, $"{safeArtifactId}-mesh-summary.json");
        var markdownReportPath = Path.Combine(outputDirectory, $"{safeArtifactId}-mesh-report.md");

        File.WriteAllText(fullDomainSvgPath, BuildMeshSvg(mesh, analysis, analysis.Summary.FullDomainViewport, options, "Mesh Review: Full Domain", "Full domain mesh topology and boundary coverage.", qualityOverlay: false));
        File.WriteAllText(nearBodySvgPath, BuildMeshSvg(mesh, analysis, analysis.Summary.NearBodyViewport, options, "Mesh Review: Near Body", "Near-body mesh framing with the airfoil occupying a visible share of the canvas.", qualityOverlay: false));
        File.WriteAllText(boundaryLayerSvgPath, BuildMeshSvg(mesh, analysis, analysis.Summary.BoundaryLayerViewport, options, "Mesh Review: Boundary Layer", "Tight wall-layer framing for surface spacing and collar inspection.", qualityOverlay: false));
        File.WriteAllText(wakeGapSvgPath, BuildMeshSvg(mesh, analysis, analysis.Summary.WakeGapViewport, options, "Mesh Review: Wake / Gap", "Wake strip and narrow-gap framing for downstream alignment checks.", qualityOverlay: false));
        File.WriteAllText(qualityOverlaySvgPath, BuildMeshSvg(mesh, analysis, analysis.Summary.NearBodyViewport, options, "Mesh Review: Quality Overlay", "Near-body quality overlay colored by corner-angle and aspect-ratio stress.", qualityOverlay: true));
        File.WriteAllText(jsonSummaryPath, JsonSerializer.Serialize(ToSerializableSummary(mesh, meshResult, analysis, options), SerializerOptions));
        File.WriteAllText(markdownReportPath, BuildMarkdown(mesh, meshResult, analysis, options, safeArtifactId));

        return new MeshVisualizationBundle(
            new MeshVisualizationArtifacts(
                outputDirectory,
                jsonSummaryPath,
                markdownReportPath,
                fullDomainSvgPath,
                nearBodySvgPath,
                boundaryLayerSvgPath,
                wakeGapSvgPath,
                qualityOverlaySvgPath),
            analysis.Summary);
    }

    private static object ToSerializableSummary(
        SolverMesh mesh,
        MeshGenerationResult meshResult,
        MeshVisualizationAnalysis analysis,
        MeshVisualizationRequestOptions options)
    {
        return new
        {
            accepted = meshResult.Accepted,
            mesh = new
            {
                cellCount = mesh.Cells.Count,
                faceCount = mesh.Faces.Count,
                boundaryCount = mesh.Boundaries.Count,
                bodyCount = mesh.BodyIdentities.Count,
                cutCellCount = analysis.Summary.CutCellCount,
                nearBodyCellCount = analysis.Summary.NearBodyCellCount,
                nearBodyCutCellCount = analysis.Summary.NearBodyCutCellCount,
                nearBodyCutCellFraction = analysis.Summary.NearBodyCutCellFraction,
                preset = mesh.Recipe.Preset,
                referenceChord = mesh.Recipe.ReferenceChord,
                warningsIssued = mesh.Recipe.WarningsIssued,
                overrideSummary = mesh.Recipe.OverrideSummary,
                wallSpacing = new
                {
                    mesh.Recipe.WallSpacing.AssumptionId,
                    mesh.Recipe.WallSpacing.ReferenceReynoldsNumber,
                    mesh.Recipe.WallSpacing.TargetWallYPlus,
                    mesh.Recipe.WallSpacing.FirstLayerHeight,
                    mesh.Recipe.WallSpacing.Notes,
                },
                refinement = new
                {
                    wakeRegionCount = mesh.Recipe.Refinement.WakeRegions.Count,
                    gapRegionCount = mesh.Recipe.Refinement.GapRegions.Count,
                    signature = mesh.Recipe.Refinement.DeterministicSignature,
                },
            },
            options = new
            {
                options.Width,
                options.Height,
                options.ShowCellFill,
                options.ShowFaceWireframe,
                options.ShowBoundaryLabels,
                options.ShowQualityOverlay,
            },
            summary = new
            {
                analysis.Summary.CellCount,
                analysis.Summary.FaceCount,
                analysis.Summary.BoundaryCount,
                analysis.Summary.BodyCount,
                fullDomainViewport = analysis.Summary.FullDomainViewport,
                nearBodyViewport = analysis.Summary.NearBodyViewport,
                boundaryLayerViewport = analysis.Summary.BoundaryLayerViewport,
                wakeGapViewport = analysis.Summary.WakeGapViewport,
                analysis.Summary.Quality,
                diagnostics = analysis.Summary.Diagnostics.Select(diagnostic => new
                {
                    diagnostic.Code,
                    diagnostic.Severity,
                    diagnostic.Message,
                    diagnostic.ElementId,
                    diagnostic.RelatedElementId,
                    diagnostic.MeasuredValue,
                    diagnostic.Threshold,
                }),
            },
        };
    }

    private static string BuildMarkdown(
        SolverMesh mesh,
        MeshGenerationResult meshResult,
        MeshVisualizationAnalysis analysis,
        MeshVisualizationRequestOptions options,
        string safeArtifactId)
    {
        var quality = analysis.Summary.Quality;
        return string.Join(
            Environment.NewLine,
            [
                $"# Mesh Review: {mesh.BodyIdentities.FirstOrDefault()?.DisplayName ?? "Unnamed section"}",
                string.Empty,
                $"- Accepted: `{meshResult.Accepted}`",
                $"- Cells / Faces / Boundaries: `{analysis.Summary.CellCount}` / `{analysis.Summary.FaceCount}` / `{analysis.Summary.BoundaryCount}`",
                $"- Bodies: `{analysis.Summary.BodyCount}`",
                $"- Cut Cells: `{analysis.Summary.CutCellCount}`",
                $"- Near-Body Cells / Cut Cells: `{analysis.Summary.NearBodyCellCount}` / `{analysis.Summary.NearBodyCutCellCount}`",
                $"- Near-Body Cut-Cell Fraction: `{analysis.Summary.NearBodyCutCellFraction:P1}`",
                $"- Preset: `{mesh.Recipe.Preset}`",
                $"- Reference Chord: `{mesh.Recipe.ReferenceChord:G6}`",
                $"- Wall-Spacing Assumption: `{mesh.Recipe.WallSpacing.AssumptionId}`",
                $"- Target y+: `{mesh.Recipe.WallSpacing.TargetWallYPlus:G6}`",
                $"- First-Layer Height: `{mesh.Recipe.WallSpacing.FirstLayerHeight:G6}`",
                $"- Wake Regions / Gap Regions: `{mesh.Recipe.Refinement.WakeRegions.Count}` / `{mesh.Recipe.Refinement.GapRegions.Count}`",
                $"- Minimum Cell Area: `{quality.MinimumSignedCellArea:G6}`",
                $"- Maximum Aspect Ratio: `{quality.MaximumAspectRatio:G6}`",
                $"- Minimum Corner Angle (deg): `{quality.MinimumCornerAngleDegrees:G6}`",
                $"- Minimum Face Orthogonality: `{quality.MinimumFaceOrthogonality:G6}`",
                $"- Compressed Layers / Narrow Gap Pairs: `{quality.CompressedLayerCount}` / `{quality.NarrowGapPairCount}`",
                $"- Diagnostic Events / Errors: `{quality.WarningCount}` / `{quality.ErrorCount}`",
                $"- SVG Canvas: `{options.Width} x {options.Height}`",
                string.Empty,
                "## Files",
                string.Empty,
                $"- Full Domain SVG: `{safeArtifactId}-mesh-full-domain.svg`",
                $"- Near Body SVG: `{safeArtifactId}-mesh-near-body.svg`",
                $"- Boundary Layer SVG: `{safeArtifactId}-mesh-boundary-layer.svg`",
                $"- Wake / Gap SVG: `{safeArtifactId}-mesh-wake-gap.svg`",
                $"- Quality Overlay SVG: `{safeArtifactId}-mesh-quality-overlay.svg`",
                string.Empty,
                "## Diagnostics",
                string.Empty,
                .. analysis.Summary.Diagnostics.Select(diagnostic => $"- `{diagnostic.Code}` [{diagnostic.Severity}] {diagnostic.Message}"),
            ]);
    }

    private static string BuildMeshSvg(
        SolverMesh mesh,
        MeshVisualizationAnalysis analysis,
        MeshVisualizationViewport viewport,
        MeshVisualizationRequestOptions options,
        string title,
        string subtitle,
        bool qualityOverlay)
    {
        const double outerPadding = 28.0;
        const double cardPaddingX = 24.0;
        const double cardPaddingY = 20.0;
        const double headerHeight = 84.0;
        const double footerHeight = 28.0;
        const double legendWidth = 200.0;

        var plotX = outerPadding + cardPaddingX;
        var plotY = outerPadding + headerHeight;
        var plotWidth = Math.Max(160.0, options.Width - (outerPadding * 2.0) - legendWidth - (cardPaddingX * 2.0));
        var plotHeight = Math.Max(160.0, options.Height - (outerPadding * 2.0) - headerHeight - footerHeight - cardPaddingY);
        var layout = MeshSvgLayout.Create(viewport, plotX, plotY, plotWidth, plotHeight);
        var visibleCells = analysis.Cells
            .Where(cell => cell.Intersects(viewport))
            .ToArray();
        var builder = new StringBuilder();

        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{options.Width}\" height=\"{options.Height}\" viewBox=\"0 0 {options.Width} {options.Height}\">"));
        builder.AppendLine("  <rect width=\"100%\" height=\"100%\" fill=\"#efe7d8\" />");
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <rect x=\"{outerPadding:G}\" y=\"{outerPadding:G}\" width=\"{(options.Width - outerPadding * 2.0):G}\" height=\"{(options.Height - outerPadding * 2.0):G}\" rx=\"18\" fill=\"#fffdf7\" stroke=\"#d6c8ae\" stroke-width=\"1.4\" />"));
        builder.AppendLine($"  <text x=\"{plotX.ToString("G", CultureInfo.InvariantCulture)}\" y=\"54\" font-family=\"Georgia, serif\" font-size=\"25\" fill=\"#24312a\">{Escape(title)}</text>");
        builder.AppendLine($"  <text x=\"{plotX.ToString("G", CultureInfo.InvariantCulture)}\" y=\"78\" font-family=\"Consolas, monospace\" font-size=\"12\" fill=\"#51615a\">{Escape(subtitle)}</text>");
        builder.AppendLine($"  <text x=\"{plotX.ToString("G", CultureInfo.InvariantCulture)}\" y=\"95\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#69766d\">Cells: {mesh.Cells.Count} | Faces: {mesh.Faces.Count} | Boundaries: {mesh.Boundaries.Count} | Bodies: {mesh.BodyIdentities.Count}</text>");
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <rect x=\"{plotX:G}\" y=\"{plotY:G}\" width=\"{plotWidth:G}\" height=\"{plotHeight:G}\" fill=\"#fcfaf4\" stroke=\"#8c9080\" stroke-width=\"1.1\" />"));

        if (options.ShowCellFill)
        {
            foreach (var cell in visibleCells)
            {
                var fillColor = qualityOverlay && options.ShowQualityOverlay
                    ? GetQualityColor(cell)
                    : GetCellTypeColor(cell.Cell.CellType);
                var polygon = layout.BuildPolygon(cell.Points);
                builder.AppendLine($"  <polygon points=\"{polygon}\" fill=\"{fillColor}\" fill-opacity=\"0.82\" stroke=\"none\" />");
            }
        }

        if (options.ShowFaceWireframe)
        {
            foreach (var cell in visibleCells)
            {
                var polygon = layout.BuildPolygon(cell.Points);
                builder.AppendLine($"  <polygon points=\"{polygon}\" fill=\"none\" stroke=\"#d7ccb9\" stroke-width=\"0.55\" />");
            }
        }

        foreach (var segment in analysis.BoundarySegments.Where(segment => segment.Intersects(viewport)))
        {
            var start = layout.Project(segment.Start);
            var end = layout.Project(segment.End);
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"  <line x1=\"{start.X:G}\" y1=\"{start.Y:G}\" x2=\"{end.X:G}\" y2=\"{end.Y:G}\" stroke=\"{GetBoundaryStroke(segment.Boundary.BoundaryType)}\" stroke-width=\"{GetBoundaryStrokeWidth(segment.Boundary.BoundaryType):G}\" stroke-linecap=\"round\" />"));
        }

        if (options.ShowBoundaryLabels)
        {
            foreach (var label in analysis.BuildVisibleLabels(viewport).Take(12))
            {
                var location = layout.Project(label.Location);
                builder.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"  <text x=\"{location.X:G}\" y=\"{location.Y:G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#4f5c55\">{Escape(label.Text)}</text>"));
            }
        }

        AppendLegend(builder, analysis, options, plotX + plotWidth + 24.0, plotY, qualityOverlay);
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <text x=\"{plotX:G}\" y=\"{(plotY + plotHeight + 20.0):G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#6e786c\">Viewport: x=[{viewport.MinX:G4}, {viewport.MaxX:G4}]  y=[{viewport.MinY:G4}, {viewport.MaxY:G4}]</text>"));
        builder.AppendLine("</svg>");

        return builder.ToString();
    }

    private static void AppendLegend(
        StringBuilder builder,
        MeshVisualizationAnalysis analysis,
        MeshVisualizationRequestOptions options,
        double originX,
        double originY,
        bool qualityOverlay)
    {
        var quality = analysis.Summary.Quality;
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <rect x=\"{originX:G}\" y=\"{originY:G}\" width=\"184\" height=\"252\" rx=\"12\" fill=\"#f9f5ea\" stroke=\"#d4c4a7\" stroke-width=\"1\" />"));
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <text x=\"{(originX + 14.0):G}\" y=\"{(originY + 24.0):G}\" font-family=\"Georgia, serif\" font-size=\"18\" fill=\"#2c342f\">Legend</text>"));

        var rowY = originY + 48.0;
        AppendLegendRow(builder, originX + 14.0, rowY, GetCellTypeColor(SolverCellType.Fluid), "Fluid cells");
        rowY += 22.0;
        AppendLegendRow(builder, originX + 14.0, rowY, GetCellTypeColor(SolverCellType.CutCell), "Cut cells");
        rowY += 22.0;
        AppendLegendRow(builder, originX + 14.0, rowY, GetCellTypeColor(SolverCellType.BoundaryLayer), "Boundary-layer cells");
        rowY += 30.0;
        AppendLegendStroke(builder, originX + 14.0, rowY, GetBoundaryStroke(SolverBoundaryType.Wall), GetBoundaryStrokeWidth(SolverBoundaryType.Wall), "Wall boundary");
        rowY += 22.0;
        AppendLegendStroke(builder, originX + 14.0, rowY, GetBoundaryStroke(SolverBoundaryType.Wake), GetBoundaryStrokeWidth(SolverBoundaryType.Wake), "Wake boundary");
        rowY += 22.0;
        AppendLegendStroke(builder, originX + 14.0, rowY, GetBoundaryStroke(SolverBoundaryType.Farfield), GetBoundaryStrokeWidth(SolverBoundaryType.Farfield), "Farfield");

        if (qualityOverlay && options.ShowQualityOverlay)
        {
            rowY += 30.0;
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"  <text x=\"{(originX + 14.0):G}\" y=\"{rowY:G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#4f5c55\">Green = healthier cells</text>"));
            rowY += 16.0;
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"  <text x=\"{(originX + 14.0):G}\" y=\"{rowY:G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#4f5c55\">Orange/red = angle/aspect stress</text>"));
        }

        rowY = originY + 200.0;
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <text x=\"{(originX + 14.0):G}\" y=\"{rowY:G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#4f5c55\">Min angle: {quality.MinimumCornerAngleDegrees:G4} deg</text>"));
        rowY += 16.0;
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <text x=\"{(originX + 14.0):G}\" y=\"{rowY:G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#4f5c55\">Max aspect: {quality.MaximumAspectRatio:G4}</text>"));
        rowY += 16.0;
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <text x=\"{(originX + 14.0):G}\" y=\"{rowY:G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#4f5c55\">Min orthogonality: {quality.MinimumFaceOrthogonality:G4}</text>"));
        rowY += 16.0;
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <text x=\"{(originX + 14.0):G}\" y=\"{rowY:G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#4f5c55\">Wake cells: {quality.WakeCellCount} | Gap pairs: {quality.NarrowGapPairCount}</text>"));
    }

    private static void AppendLegendRow(StringBuilder builder, double x, double y, string color, string label)
    {
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <rect x=\"{x:G}\" y=\"{(y - 12.0):G}\" width=\"14\" height=\"14\" rx=\"3\" fill=\"{color}\" stroke=\"#d4c4a7\" stroke-width=\"0.8\" />"));
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <text x=\"{(x + 22.0):G}\" y=\"{y:G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#4f5c55\">{Escape(label)}</text>"));
    }

    private static void AppendLegendStroke(StringBuilder builder, double x, double y, string color, double strokeWidth, string label)
    {
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <line x1=\"{x:G}\" y1=\"{(y - 4.0):G}\" x2=\"{(x + 18.0):G}\" y2=\"{(y - 4.0):G}\" stroke=\"{color}\" stroke-width=\"{strokeWidth:G}\" stroke-linecap=\"round\" />"));
        builder.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"  <text x=\"{(x + 24.0):G}\" y=\"{y:G}\" font-family=\"Consolas, monospace\" font-size=\"11\" fill=\"#4f5c55\">{Escape(label)}</text>"));
    }

    private static string GetCellTypeColor(SolverCellType cellType)
    {
        return cellType switch
        {
            SolverCellType.Fluid => "#dbe7f1",
            SolverCellType.CutCell => "#f1d2a8",
            SolverCellType.BoundaryLayer => "#f0b77b",
            _ => "#dcdcdc",
        };
    }

    private static string GetQualityColor(MeshCellAnalysis cell)
    {
        var anglePenalty = Math.Clamp((12.0 - cell.MinimumCornerAngleDegrees) / 12.0, 0.0, 1.0);
        var aspectPenalty = Math.Clamp((cell.AspectRatio - 8.0) / 32.0, 0.0, 1.0);
        var stress = Math.Max(anglePenalty, aspectPenalty);
        var red = (int)Math.Round(58.0 + (stress * 180.0), MidpointRounding.AwayFromZero);
        var green = (int)Math.Round(134.0 - (stress * 74.0), MidpointRounding.AwayFromZero);
        var blue = (int)Math.Round(104.0 - (stress * 44.0), MidpointRounding.AwayFromZero);
        return $"#{red:X2}{green:X2}{blue:X2}";
    }

    private static string GetBoundaryStroke(SolverBoundaryType boundaryType)
    {
        return boundaryType switch
        {
            SolverBoundaryType.Wall => "#1e2f2d",
            SolverBoundaryType.Wake => "#c45d2e",
            SolverBoundaryType.Farfield => "#547b6b",
            SolverBoundaryType.Symmetry => "#60718b",
            _ => "#7a7a7a",
        };
    }

    private static double GetBoundaryStrokeWidth(SolverBoundaryType boundaryType)
    {
        return boundaryType switch
        {
            SolverBoundaryType.Wall => 2.2,
            SolverBoundaryType.Wake => 1.6,
            SolverBoundaryType.Farfield => 1.0,
            SolverBoundaryType.Symmetry => 1.0,
            _ => 0.9,
        };
    }

    private static string Escape(string value)
    {
        return value
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);
    }
}

public sealed record MeshVisualizationBundle(
    MeshVisualizationArtifacts Artifacts,
    MeshVisualizationSummary Summary)
{
    public MeshVisualizationArtifacts Artifacts { get; } = Artifacts ?? throw new ArgumentNullException(nameof(Artifacts));

    public MeshVisualizationSummary Summary { get; } = Summary ?? throw new ArgumentNullException(nameof(Summary));
}

internal sealed class MeshVisualizationAnalysis
{
    private MeshVisualizationAnalysis(
        IReadOnlyList<MeshCellAnalysis> cells,
        IReadOnlyList<MeshBoundarySegmentAnalysis> boundarySegments,
        MeshVisualizationSummary summary)
    {
        Cells = cells;
        BoundarySegments = boundarySegments;
        Summary = summary;
    }

    public IReadOnlyList<MeshCellAnalysis> Cells { get; }

    public IReadOnlyList<MeshBoundarySegmentAnalysis> BoundarySegments { get; }

    public MeshVisualizationSummary Summary { get; }

    public static MeshVisualizationAnalysis Create(
        SolverMesh mesh,
        MeshGenerationResult meshResult)
    {
        var facesById = mesh.Faces.ToDictionary(face => face.Id);
        var cells = mesh.Cells
            .Select(cell => MeshCellAnalysis.Create(cell, facesById))
            .ToArray();
        var boundarySegments = mesh.Boundaries
            .SelectMany(boundary => boundary.FaceIds.Select(faceId => new MeshBoundarySegmentAnalysis(boundary, facesById[faceId])))
            .ToArray();
        var allPoints = mesh.Faces
            .SelectMany(face => new[] { face.Start, face.End })
            .ToArray();
        var wallPoints = boundarySegments
            .Where(segment => segment.Boundary.BoundaryType == SolverBoundaryType.Wall)
            .SelectMany(segment => new[] { segment.Start, segment.End })
            .ToArray();
        var fullDomainViewport = CreateViewport(allPoints, mesh.Recipe.ReferenceChord * 0.08, mesh.Recipe.ReferenceChord * 0.08);
        var nearBodyViewport = CreateNearBodyViewport(wallPoints, mesh.Recipe.ReferenceChord);
        var boundaryLayerViewport = CreateBoundaryLayerViewport(wallPoints, mesh.Recipe.ReferenceChord, mesh.Recipe.WallSpacing.FirstLayerHeight);
        var wakeGapViewport = CreateWakeGapViewport(mesh, wallPoints, mesh.Recipe.ReferenceChord);
        var cutCellCount = cells.Count(cell => cell.Cell.CellType == SolverCellType.CutCell);
        var nearBodyCells = cells
            .Where(cell => cell.Intersects(nearBodyViewport))
            .ToArray();
        var nearBodyCellCount = nearBodyCells.Length;
        var nearBodyCutCellCount = nearBodyCells.Count(cell => cell.Cell.CellType == SolverCellType.CutCell);
        var qualityReport = new MeshQualityEvaluator().Evaluate(mesh, mesh.Recipe, meshResult.Diagnostics);
        var diagnostics = meshResult.Diagnostics.Events
            .Concat(meshResult.Diagnostics.Errors)
            .OrderBy(diagnostic => diagnostic.Severity)
            .ThenBy(diagnostic => diagnostic.Code, StringComparer.Ordinal)
            .ToArray();

        var summary = new MeshVisualizationSummary(
            mesh.Cells.Count,
            mesh.Faces.Count,
            mesh.Boundaries.Count,
            mesh.BodyIdentities.Count,
            cutCellCount,
            nearBodyCellCount,
            nearBodyCutCellCount,
            nearBodyCellCount == 0 ? 0.0 : nearBodyCutCellCount / (double)nearBodyCellCount,
            fullDomainViewport,
            nearBodyViewport,
            boundaryLayerViewport,
            wakeGapViewport,
            new MeshVisualizationQualitySummary(
                qualityReport.MinimumSignedCellArea,
                qualityReport.MaximumAspectRatio,
                qualityReport.MinimumCornerAngleDegrees,
                qualityReport.MinimumFaceOrthogonality,
                qualityReport.WakeCellCount,
                qualityReport.CompressedLayerCount,
                qualityReport.NarrowGapPairCount,
                meshResult.Diagnostics.Events.Count,
                meshResult.Diagnostics.Errors.Count),
            diagnostics);

        return new MeshVisualizationAnalysis(cells, boundarySegments, summary);
    }

    public IReadOnlyList<MeshLabelAnalysis> BuildVisibleLabels(MeshVisualizationViewport viewport)
    {
        var labels = new List<MeshLabelAnalysis>();

        var bodyLabels = BoundarySegments
            .Where(segment => segment.Boundary.BoundaryType == SolverBoundaryType.Wall && segment.Boundary.BodyId is not null)
            .GroupBy(segment => segment.Boundary.BodyId!, StringComparer.Ordinal);
        foreach (var body in bodyLabels)
        {
            var points = body
                .SelectMany(segment => new[] { segment.Start, segment.End })
                .ToArray();
            var anchor = new SolverPoint(points.Average(point => point.X), points.Average(point => point.Y));
            if (Contains(viewport, anchor))
            {
                labels.Add(new MeshLabelAnalysis($"{body.Key} wall", anchor));
            }
        }

        var segmentLabels = BoundarySegments
            .GroupBy(segment => segment.Boundary.SegmentId, StringComparer.Ordinal)
            .Select(group => new
            {
                group.First().Boundary.BoundaryType,
                Location = new SolverPoint(
                    group.Average(segment => 0.5 * (segment.Start.X + segment.End.X)),
                    group.Average(segment => 0.5 * (segment.Start.Y + segment.End.Y))),
            });

        foreach (var label in segmentLabels)
        {
            if (!Contains(viewport, label.Location))
            {
                continue;
            }

            labels.Add(new MeshLabelAnalysis(label.BoundaryType.ToString(), label.Location));
        }

        return labels;
    }

    private static MeshVisualizationViewport CreateNearBodyViewport(IReadOnlyList<SolverPoint> wallPoints, double referenceChord)
    {
        var basePoints = wallPoints.Count > 0 ? wallPoints : [new SolverPoint(0.0, 0.0), new SolverPoint(referenceChord, 0.0)];
        return CreateViewport(basePoints, referenceChord * 0.20, referenceChord * 0.18);
    }

    private static MeshVisualizationViewport CreateBoundaryLayerViewport(
        IReadOnlyList<SolverPoint> wallPoints,
        double referenceChord,
        double firstLayerHeight)
    {
        var verticalPadding = Math.Max(referenceChord * 0.04, firstLayerHeight * 60.0);
        var horizontalPadding = Math.Max(referenceChord * 0.04, firstLayerHeight * 80.0);
        var basePoints = wallPoints.Count > 0 ? wallPoints : [new SolverPoint(0.0, 0.0), new SolverPoint(referenceChord, 0.0)];
        return CreateViewport(basePoints, horizontalPadding, verticalPadding);
    }

    private static MeshVisualizationViewport CreateWakeGapViewport(
        SolverMesh mesh,
        IReadOnlyList<SolverPoint> wallPoints,
        double referenceChord)
    {
        var wakeRegions = mesh.Recipe.Refinement.WakeRegions;
        if (wakeRegions.Count > 0)
        {
            var points = wakeRegions
                .SelectMany(region => new[]
                {
                    new SolverPoint(region.OriginX, region.OriginY - region.HalfWidth),
                    new SolverPoint(region.OriginX + region.Length, region.OriginY + region.HalfWidth),
                })
                .ToArray();
            return CreateViewport(points, referenceChord * 0.10, referenceChord * 0.10);
        }

        var gapRegions = mesh.Recipe.Refinement.GapRegions;
        if (gapRegions.Count > 0 && wallPoints.Count > 0)
        {
            return CreateViewport(wallPoints, referenceChord * 0.12, referenceChord * 0.10);
        }

        var trailingEdgeX = wallPoints.Count == 0 ? referenceChord : wallPoints.Max(point => point.X);
        var trailingEdgeY = wallPoints.Count == 0
            ? 0.0
            : wallPoints
                .Where(point => Math.Abs(point.X - trailingEdgeX) <= referenceChord * 0.05)
                .DefaultIfEmpty(wallPoints.OrderByDescending(point => point.X).First())
                .Average(point => point.Y);

        return new MeshVisualizationViewport(
            trailingEdgeX - (referenceChord * 0.12),
            trailingEdgeX + (referenceChord * 1.10),
            trailingEdgeY - (referenceChord * 0.30),
            trailingEdgeY + (referenceChord * 0.30));
    }

    private static MeshVisualizationViewport CreateViewport(
        IReadOnlyList<SolverPoint> points,
        double paddingX,
        double paddingY)
    {
        var minX = points.Min(point => point.X);
        var maxX = points.Max(point => point.X);
        var minY = points.Min(point => point.Y);
        var maxY = points.Max(point => point.Y);
        var width = Math.Max(maxX - minX, 1.0e-6);
        var height = Math.Max(maxY - minY, 1.0e-6);
        var resolvedPaddingX = Math.Max(paddingX, width * 0.04);
        var resolvedPaddingY = Math.Max(paddingY, height * 0.08);

        return new MeshVisualizationViewport(
            minX - resolvedPaddingX,
            maxX + resolvedPaddingX,
            minY - resolvedPaddingY,
            maxY + resolvedPaddingY);
    }

    private static bool Contains(MeshVisualizationViewport viewport, SolverPoint point)
    {
        return point.X >= viewport.MinX
            && point.X <= viewport.MaxX
            && point.Y >= viewport.MinY
            && point.Y <= viewport.MaxY;
    }
}

internal sealed record MeshCellAnalysis(
    SolverCell Cell,
    IReadOnlyList<SolverPoint> Points,
    double MinX,
    double MaxX,
    double MinY,
    double MaxY,
    double AspectRatio,
    double MinimumCornerAngleDegrees)
{
    public static MeshCellAnalysis Create(
        SolverCell cell,
        IReadOnlyDictionary<int, SolverFace> facesById)
    {
        var polygon = SolverCellGeometry.BuildOrderedPolygon(cell, facesById);
        var minX = polygon.Min(point => point.X);
        var maxX = polygon.Max(point => point.X);
        var minY = polygon.Min(point => point.Y);
        var maxY = polygon.Max(point => point.Y);

        return new MeshCellAnalysis(
            cell,
            polygon,
            minX,
            maxX,
            minY,
            maxY,
            SolverCellGeometry.ComputeAspectRatio(polygon),
            SolverCellGeometry.MeasureMinimumCornerAngleDegrees(polygon));
    }

    public bool Intersects(MeshVisualizationViewport viewport)
    {
        return MaxX >= viewport.MinX
            && MinX <= viewport.MaxX
            && MaxY >= viewport.MinY
            && MinY <= viewport.MaxY;
    }
}

internal sealed record MeshBoundarySegmentAnalysis(
    SolverBoundarySegment Boundary,
    SolverFace Face)
{
    public SolverPoint Start => Face.Start;

    public SolverPoint End => Face.End;

    public bool Intersects(MeshVisualizationViewport viewport)
    {
        var minX = Math.Min(Start.X, End.X);
        var maxX = Math.Max(Start.X, End.X);
        var minY = Math.Min(Start.Y, End.Y);
        var maxY = Math.Max(Start.Y, End.Y);

        return maxX >= viewport.MinX
            && minX <= viewport.MaxX
            && maxY >= viewport.MinY
            && minY <= viewport.MaxY;
    }
}

internal sealed record MeshLabelAnalysis(
    string Text,
    SolverPoint Location);

internal sealed class MeshSvgLayout
{
    private MeshSvgLayout(
        MeshVisualizationViewport viewport,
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

    private readonly MeshVisualizationViewport viewport;
    private readonly double scale;
    private readonly double offsetX;
    private readonly double offsetY;

    public static MeshSvgLayout Create(
        MeshVisualizationViewport viewport,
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

        return new MeshSvgLayout(viewport, plotX, plotY, plotWidth, plotHeight, scale, offsetX, offsetY);
    }

    public SolverPoint Project(SolverPoint point)
    {
        var x = offsetX + ((point.X - viewport.MinX) * scale);
        var y = offsetY + ((viewport.MaxY - point.Y) * scale);
        return new SolverPoint(x, y);
    }

    public string BuildPolygon(IReadOnlyList<SolverPoint> points)
    {
        return string.Join(
            " ",
            points.Select(point =>
            {
                var projected = Project(point);
                return string.Create(
                    CultureInfo.InvariantCulture,
                    $"{projected.X:G},{projected.Y:G}");
            }));
    }
}
