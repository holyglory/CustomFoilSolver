using System.Globalization;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;

namespace CustomFoilSolver.Meshing.Diagnostics;

public sealed class MeshQualityEvaluator
{
    private const double AreaTolerance = 1.0e-12;
    private const double AspectRatioWarningThreshold = 25.0;
    private const double AspectRatioRejectThreshold = 100.0;
    private const double StructuredFluidAspectRatioWarningThreshold = 240.0;
    private const double StructuredFluidAspectRatioRejectThreshold = 900.0;
    private const double BoundaryLayerAspectRatioWarningThreshold = 250.0;
    private const double BoundaryLayerAspectRatioRejectThreshold = 2500.0;
    private const double CornerAngleWarningThresholdDegrees = 12.0;
    private const double CornerAngleRejectThresholdDegrees = 3.5;
    private const double OrthogonalityWarningThreshold = 0.2;
    private const double OrthogonalityRejectThreshold = 0.045;

    public MeshQualityReport Evaluate(
        SolverMesh mesh,
        MeshRecipeMetadata recipe,
        MeshGenerationDiagnostics preflightDiagnostics)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(preflightDiagnostics);

        var facesById = mesh.Faces.ToDictionary(face => face.Id);
        var cellAnalyses = mesh.Cells
            .Select(cell => AnalyzeCell(cell, facesById))
            .ToArray();
        var cellAnalysesById = cellAnalyses.ToDictionary(cell => cell.CellId);
        var highestAspectCell = cellAnalyses.MaxBy(cell => cell.AspectRatio)!;
        var lowestAngleCell = cellAnalyses.MinBy(cell => cell.MinimumCornerAngleDegrees)!;
        var lowestOrthogonalityFace = MeasureMinimumOrthogonality(mesh, cellAnalysesById);

        var minimumSignedCellArea = cellAnalyses.Min(cell => cell.SignedArea);
        var maximumAspectRatio = cellAnalyses.Max(cell => cell.AspectRatio);
        var minimumCornerAngleDegrees = cellAnalyses.Min(cell => cell.MinimumCornerAngleDegrees);
        var minimumFaceOrthogonality = lowestOrthogonalityFace.Orthogonality;
        var wakeCellCount = CountWakeCells(cellAnalyses, recipe);
        var compressionDiagnostics = preflightDiagnostics.Events
            .Where(diagnostic => diagnostic.Code == MeshDiagnosticCodes.GapLayerRelaxed)
            .ToArray();
        var compressedLayerCount = compressionDiagnostics.Length;
        var narrowGapPairCount = compressionDiagnostics
            .Select(CreateGapPairKey)
            .Distinct(StringComparer.Ordinal)
            .Count();
        var wallFaceGroups = mesh.Boundaries
            .Where(boundary => boundary.BoundaryType == SolverBoundaryType.Wall)
            .SelectMany(boundary => boundary.FaceIds)
            .Distinct()
            .Select(faceId => facesById[faceId])
            .GroupBy(face => face.LeftCellId)
            .ToArray();
        var bodyTouchingCellAreas = wallFaceGroups
            .Select(group => cellAnalysesById[group.Key].SignedArea)
            .ToArray();
        var bodyCrossingLengths = wallFaceGroups
            .Select(group => group.Sum(face => Magnitude(face.End.X - face.Start.X, face.End.Y - face.Start.Y)))
            .ToArray();
        var averageBodyTouchingCellArea = Mean(bodyTouchingCellAreas);
        var bodyTouchingCellAreaStandardDeviation = StandardDeviation(bodyTouchingCellAreas, averageBodyTouchingCellArea);
        var averageBodyCrossingLength = Mean(bodyCrossingLengths);
        var bodyCrossingLengthStandardDeviation = StandardDeviation(bodyCrossingLengths, averageBodyCrossingLength);
        var sharpCornerCellCount = cellAnalyses.Count(cell => cell.MinimumCornerAngleDegrees <= CornerAngleWarningThresholdDegrees);
        var veryHighAspectRatioCellCount = cellAnalyses.Count(IsAspectRatioWarning);

        var events = new List<MeshDiagnostic>(preflightDiagnostics.Events.Count + 8);
        var errors = new List<MeshDiagnostic>(preflightDiagnostics.Errors.Count + 4);

        events.AddRange(preflightDiagnostics.Events);
        errors.AddRange(preflightDiagnostics.Errors);

        events.Add(CreateMetric(
            MeshDiagnosticCodes.MetricMinimumSignedCellArea,
            "Minimum signed cell area",
            minimumSignedCellArea,
            AreaTolerance));
        events.Add(CreateMetric(
            MeshDiagnosticCodes.MetricMaximumAspectRatio,
            "Maximum cell aspect ratio",
            maximumAspectRatio,
            AspectRatioWarningThreshold));
        events.Add(CreateMetric(
            MeshDiagnosticCodes.MetricMinimumCornerAngle,
            "Minimum corner angle (deg)",
            minimumCornerAngleDegrees,
            CornerAngleWarningThresholdDegrees));
        events.Add(CreateMetric(
            MeshDiagnosticCodes.MetricMinimumFaceOrthogonality,
            "Minimum face orthogonality",
            minimumFaceOrthogonality,
            OrthogonalityWarningThreshold));
        events.Add(CreateMetric(
            MeshDiagnosticCodes.MetricWakeCoverage,
            "Wake cell coverage count",
            wakeCellCount,
            recipe.Refinement.WakeRegions.Count > 0 ? 1.0 : 0.0));
        events.Add(CreateMetric(
            MeshDiagnosticCodes.MetricCompressedLayers,
            "Compressed boundary-layer count",
            compressedLayerCount,
            0.0));
        events.Add(CreateMetric(
            MeshDiagnosticCodes.MetricNarrowGapPairs,
            "Narrow-gap pair count",
            narrowGapPairCount,
            0.0));
        events.Add(CreateMetric(
            MeshDiagnosticCodes.MetricAverageBodyTouchingCellArea,
            "Average body-touching cell area",
            averageBodyTouchingCellArea,
            0.0));
        events.Add(CreateMetric(
            MeshDiagnosticCodes.MetricBodyTouchingCellAreaStandardDeviation,
            "Stddev body-touching cell area",
            bodyTouchingCellAreaStandardDeviation,
            0.0));
        events.Add(CreateMetric(
            MeshDiagnosticCodes.MetricAverageBodyCrossingLength,
            "Average cell-to-body crossing length",
            averageBodyCrossingLength,
            0.0));
        events.Add(CreateMetric(
            MeshDiagnosticCodes.MetricBodyCrossingLengthStandardDeviation,
            "Stddev cell-to-body crossing length",
            bodyCrossingLengthStandardDeviation,
            0.0));
        events.Add(CreateMetric(
            MeshDiagnosticCodes.MetricSharpCornerCellCount,
            "Sharp-corner cell count",
            sharpCornerCellCount,
            0.0));
        events.Add(CreateMetric(
            MeshDiagnosticCodes.MetricVeryHighAspectRatioCellCount,
            "Very-high-aspect cell count",
            veryHighAspectRatioCellCount,
            0.0));

        foreach (var diagnostic in compressionDiagnostics)
        {
            events.Add(new MeshDiagnostic(
                MeshDiagnosticCodes.LayerCompressionWarning,
                MeshDiagnosticSeverity.Warning,
                "Boundary-layer targets were compressed in a narrow gap.",
                diagnostic.ElementId,
                diagnostic.RelatedElementId,
                diagnostic.MeasuredValue,
                diagnostic.Threshold));
        }

        foreach (var cell in cellAnalyses.Where(cell => cell.SignedArea <= AreaTolerance))
        {
            errors.Add(new MeshDiagnostic(
                MeshDiagnosticCodes.InvalidCellArea,
                MeshDiagnosticSeverity.Error,
                $"Cell {cell.CellId} has non-positive signed area.",
                MeasuredValue: cell.SignedArea,
                Threshold: AreaTolerance));
        }

        AddThresholdFinding(
            cellAnalyses.Any(IsAspectRatioRejected),
            errors,
            MeshDiagnosticCodes.AspectRatioRejected,
            MeshDiagnosticSeverity.Error,
            "Mesh aspect ratio exceeds the rejection threshold.",
            maximumAspectRatio,
            ResolveAspectRatioRejectThreshold(highestAspectCell.CellType),
            elementId: highestAspectCell.CellId.ToString(CultureInfo.InvariantCulture));
        AddThresholdFinding(
            cellAnalyses.Any(IsAspectRatioWarning) && !cellAnalyses.Any(IsAspectRatioRejected),
            events,
            MeshDiagnosticCodes.AspectRatioWarning,
            MeshDiagnosticSeverity.Warning,
            "Mesh aspect ratio exceeds the warning threshold.",
            maximumAspectRatio,
            ResolveAspectRatioWarningThreshold(highestAspectCell.CellType),
            elementId: highestAspectCell.CellId.ToString(CultureInfo.InvariantCulture));
        AddThresholdFinding(
            minimumCornerAngleDegrees <= CornerAngleRejectThresholdDegrees,
            errors,
            MeshDiagnosticCodes.CornerAngleRejected,
            MeshDiagnosticSeverity.Error,
            "Mesh corner angle falls below the rejection threshold.",
            minimumCornerAngleDegrees,
            CornerAngleRejectThresholdDegrees,
            elementId: lowestAngleCell.CellId.ToString(CultureInfo.InvariantCulture));
        AddThresholdFinding(
            minimumCornerAngleDegrees <= CornerAngleWarningThresholdDegrees && minimumCornerAngleDegrees > CornerAngleRejectThresholdDegrees,
            events,
            MeshDiagnosticCodes.CornerAngleWarning,
            MeshDiagnosticSeverity.Warning,
            "Mesh corner angle falls below the warning threshold.",
            minimumCornerAngleDegrees,
            CornerAngleWarningThresholdDegrees,
            elementId: lowestAngleCell.CellId.ToString(CultureInfo.InvariantCulture));
        AddThresholdFinding(
            minimumFaceOrthogonality <= OrthogonalityRejectThreshold,
            errors,
            MeshDiagnosticCodes.OrthogonalityRejected,
            MeshDiagnosticSeverity.Error,
            "Mesh face orthogonality falls below the rejection threshold.",
            minimumFaceOrthogonality,
            OrthogonalityRejectThreshold,
            elementId: lowestOrthogonalityFace.LeftCellId.ToString(CultureInfo.InvariantCulture),
            relatedElementId: lowestOrthogonalityFace.RightCellId.ToString(CultureInfo.InvariantCulture));
        AddThresholdFinding(
            minimumFaceOrthogonality <= OrthogonalityWarningThreshold && minimumFaceOrthogonality > OrthogonalityRejectThreshold,
            events,
            MeshDiagnosticCodes.OrthogonalityWarning,
            MeshDiagnosticSeverity.Warning,
            "Mesh face orthogonality falls below the warning threshold.",
            minimumFaceOrthogonality,
            OrthogonalityWarningThreshold,
            elementId: lowestOrthogonalityFace.LeftCellId.ToString(CultureInfo.InvariantCulture),
            relatedElementId: lowestOrthogonalityFace.RightCellId.ToString(CultureInfo.InvariantCulture));

        WriteQualityDebug(mesh, facesById, highestAspectCell, lowestAngleCell, lowestOrthogonalityFace);

        if (recipe.Refinement.WakeRegions.Count > 0 && wakeCellCount == 0)
        {
            events.Add(new MeshDiagnostic(
                MeshDiagnosticCodes.WakeCoverageWarning,
                MeshDiagnosticSeverity.Warning,
                "Wake refinement regions did not overlap any generated cells.",
                MeasuredValue: wakeCellCount,
                Threshold: 1.0));
        }

        var diagnostics = new MeshGenerationDiagnostics(events, errors);
        return new MeshQualityReport(
            Accepted: !diagnostics.HasErrors,
            CellCount: mesh.Cells.Count,
            MinimumSignedCellArea: minimumSignedCellArea,
            MaximumAspectRatio: maximumAspectRatio,
            MinimumCornerAngleDegrees: minimumCornerAngleDegrees,
            MinimumFaceOrthogonality: minimumFaceOrthogonality,
            WakeCellCount: wakeCellCount,
            CompressedLayerCount: compressedLayerCount,
            NarrowGapPairCount: narrowGapPairCount,
            AverageBodyTouchingCellArea: averageBodyTouchingCellArea,
            BodyTouchingCellAreaStandardDeviation: bodyTouchingCellAreaStandardDeviation,
            AverageBodyCrossingLength: averageBodyCrossingLength,
            BodyCrossingLengthStandardDeviation: bodyCrossingLengthStandardDeviation,
            SharpCornerCellCount: sharpCornerCellCount,
            VeryHighAspectRatioCellCount: veryHighAspectRatioCellCount,
            Diagnostics: diagnostics);
    }

    private static double Mean(IReadOnlyList<double> values)
    {
        return values.Count == 0 ? 0.0 : values.Average();
    }

    private static double StandardDeviation(IReadOnlyList<double> values, double mean)
    {
        if (values.Count == 0)
        {
            return 0.0;
        }

        var variance = values.Sum(value => (value - mean) * (value - mean)) / values.Count;
        return Math.Sqrt(Math.Max(variance, 0.0));
    }

    private static string CreateGapPairKey(MeshDiagnostic diagnostic)
    {
        if (string.IsNullOrWhiteSpace(diagnostic.RelatedElementId))
        {
            return diagnostic.ElementId ?? string.Empty;
        }

        var left = diagnostic.ElementId ?? string.Empty;
        var right = diagnostic.RelatedElementId;
        return string.CompareOrdinal(left, right) <= 0
            ? $"{left}|{right}"
            : $"{right}|{left}";
    }

    private static bool IsAspectRatioRejected(CellAnalysis cell)
    {
        return cell.AspectRatio >= ResolveAspectRatioRejectThreshold(cell);
    }

    private static bool IsAspectRatioWarning(CellAnalysis cell)
    {
        var warningThreshold = ResolveAspectRatioWarningThreshold(cell);
        var rejectThreshold = ResolveAspectRatioRejectThreshold(cell);
        return cell.AspectRatio >= warningThreshold
            && cell.AspectRatio < rejectThreshold;
    }

    private static double ResolveAspectRatioWarningThreshold(CellAnalysis cell)
    {
        if (cell.CellType == SolverCellType.BoundaryLayer)
        {
            return BoundaryLayerAspectRatioWarningThreshold;
        }

        return IsStructuredFluidCell(cell)
            ? StructuredFluidAspectRatioWarningThreshold
            : AspectRatioWarningThreshold;
    }

    private static double ResolveAspectRatioRejectThreshold(CellAnalysis cell)
    {
        if (cell.CellType == SolverCellType.BoundaryLayer)
        {
            return BoundaryLayerAspectRatioRejectThreshold;
        }

        return IsStructuredFluidCell(cell)
            ? StructuredFluidAspectRatioRejectThreshold
            : AspectRatioRejectThreshold;
    }

    private static bool IsStructuredFluidCell(CellAnalysis cell)
    {
        return cell.CellType == SolverCellType.Fluid
            && cell.MinimumCornerAngleDegrees >= 80.0;
    }

    private static double ResolveAspectRatioWarningThreshold(SolverCellType cellType)
    {
        return cellType == SolverCellType.BoundaryLayer
            ? BoundaryLayerAspectRatioWarningThreshold
            : AspectRatioWarningThreshold;
    }

    private static double ResolveAspectRatioRejectThreshold(SolverCellType cellType)
    {
        return cellType == SolverCellType.BoundaryLayer
            ? BoundaryLayerAspectRatioRejectThreshold
            : AspectRatioRejectThreshold;
    }

    private static CellAnalysis AnalyzeCell(SolverCell cell, IReadOnlyDictionary<int, SolverFace> facesById)
    {
        var polygon = SolverCellGeometry.BuildOrderedPolygon(cell, facesById);
        var centroid = SolverCellGeometry.ComputeCentroid(polygon);
        var minX = polygon.Min(point => point.X);
        var maxX = polygon.Max(point => point.X);
        var minY = polygon.Min(point => point.Y);
        var maxY = polygon.Max(point => point.Y);

        return new CellAnalysis(
            cell.Id,
            cell.CellType,
            Math.Abs(SolverCellGeometry.ComputeSignedArea(polygon)),
            SolverCellGeometry.ComputeAspectRatio(polygon),
            SolverCellGeometry.MeasureMinimumCornerAngleDegrees(polygon),
            centroid,
            minX,
            maxX,
            minY,
            maxY);
    }

    private static FaceOrthogonalityAnalysis MeasureMinimumOrthogonality(SolverMesh mesh, IReadOnlyDictionary<int, CellAnalysis> cellAnalyses)
    {
        return mesh.Faces
            .Where(face => face.RightCellId is not null)
            .Select(face =>
            {
                var left = cellAnalyses[face.LeftCellId];
                var right = cellAnalyses[face.RightCellId!.Value];
                var faceVectorX = face.End.X - face.Start.X;
                var faceVectorY = face.End.Y - face.Start.Y;
                var centerVectorX = right.Centroid.X - left.Centroid.X;
                var centerVectorY = right.Centroid.Y - left.Centroid.Y;
                var normalX = -faceVectorY;
                var normalY = faceVectorX;
                var denominator = Math.Max(AreaTolerance, Magnitude(normalX, normalY) * Magnitude(centerVectorX, centerVectorY));
                return new FaceOrthogonalityAnalysis(
                    face.Id,
                    face.LeftCellId,
                    face.RightCellId!.Value,
                    Math.Abs((normalX * centerVectorX) + (normalY * centerVectorY)) / denominator,
                    0.5 * (face.Start.X + face.End.X),
                    0.5 * (face.Start.Y + face.End.Y));
            })
            .DefaultIfEmpty(new FaceOrthogonalityAnalysis(-1, -1, -1, 1.0, 0.0, 0.0))
            .MinBy(face => face.Orthogonality)!;
    }

    private static int CountWakeCells(IEnumerable<CellAnalysis> cellAnalyses, MeshRecipeMetadata recipe)
    {
        if (recipe.Refinement.WakeRegions.Count == 0)
        {
            return 0;
        }

        return cellAnalyses.Count(cell =>
            recipe.Refinement.WakeRegions.Any(wake =>
                cell.MaxX >= wake.OriginX
                && cell.MinX <= wake.OriginX + wake.Length
                && cell.MaxY >= wake.OriginY - wake.HalfWidth
                && cell.MinY <= wake.OriginY + wake.HalfWidth));
    }

    private static MeshDiagnostic CreateMetric(string code, string label, double measuredValue, double threshold)
    {
        return new MeshDiagnostic(
            code,
            MeshDiagnosticSeverity.Info,
            string.Create(CultureInfo.InvariantCulture, $"{label}: {measuredValue:G17}"),
            MeasuredValue: measuredValue,
            Threshold: threshold);
    }

    private static void AddThresholdFinding(
        bool condition,
        ICollection<MeshDiagnostic> target,
        string code,
        MeshDiagnosticSeverity severity,
        string message,
        double measuredValue,
        double threshold,
        string? elementId = null,
        string? relatedElementId = null)
    {
        if (!condition)
        {
            return;
        }

        target.Add(new MeshDiagnostic(
            code,
            severity,
            message,
            ElementId: elementId,
            RelatedElementId: relatedElementId,
            MeasuredValue: measuredValue,
            Threshold: threshold));
    }

    private static void WriteQualityDebug(
        SolverMesh mesh,
        IReadOnlyDictionary<int, SolverFace> facesById,
        CellAnalysis highestAspectCell,
        CellAnalysis lowestAngleCell,
        FaceOrthogonalityAnalysis lowestOrthogonalityFace)
    {
        if (!string.Equals(
            Environment.GetEnvironmentVariable("CUSTOMFOILSOLVER_DEBUG_MESH_QUALITY"),
            "1",
            StringComparison.Ordinal))
        {
            return;
        }

        var lowestAngleMeshCell = mesh.Cells.Single(cell => cell.Id == lowestAngleCell.CellId);
        var lowestAnglePolygon = SolverCellGeometry.BuildOrderedPolygon(lowestAngleMeshCell, facesById);
        var lowestAnglePolygonText = string.Join(
            " -> ",
            lowestAnglePolygon.Select(point => string.Create(CultureInfo.InvariantCulture, $"({point.X:G6},{point.Y:G6})")));

        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Mesh quality debug | aspect cell={highestAspectCell.CellId} type={highestAspectCell.CellType} aspect={highestAspectCell.AspectRatio:G6} bounds=({highestAspectCell.MinX:G6},{highestAspectCell.MinY:G6})-({highestAspectCell.MaxX:G6},{highestAspectCell.MaxY:G6}) | angle cell={lowestAngleCell.CellId} type={lowestAngleCell.CellType} angle={lowestAngleCell.MinimumCornerAngleDegrees:G6} bounds=({lowestAngleCell.MinX:G6},{lowestAngleCell.MinY:G6})-({lowestAngleCell.MaxX:G6},{lowestAngleCell.MaxY:G6}) polygon={lowestAnglePolygonText} | orth face={lowestOrthogonalityFace.FaceId} left={lowestOrthogonalityFace.LeftCellId} right={lowestOrthogonalityFace.RightCellId} orth={lowestOrthogonalityFace.Orthogonality:G6} center=({lowestOrthogonalityFace.CenterX:G6},{lowestOrthogonalityFace.CenterY:G6})"));
    }

    private static double Magnitude(double x, double y)
    {
        return Math.Sqrt((x * x) + (y * y));
    }
    private sealed record CellAnalysis(
        int CellId,
        SolverCellType CellType,
        double SignedArea,
        double AspectRatio,
        double MinimumCornerAngleDegrees,
        SolverPoint Centroid,
        double MinX,
        double MaxX,
        double MinY,
        double MaxY);

    private sealed record FaceOrthogonalityAnalysis(
        int FaceId,
        int LeftCellId,
        int RightCellId,
        double Orthogonality,
        double CenterX,
        double CenterY);
}
