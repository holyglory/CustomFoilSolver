using System.Globalization;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;

namespace CustomFoilSolver.Meshing.Diagnostics;

public sealed class MeshQualityEvaluator
{
    private const double AreaTolerance = 1.0e-12;
    private const double AspectRatioWarningThreshold = 25.0;
    private const double AspectRatioRejectThreshold = 100.0;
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

        var minimumSignedCellArea = cellAnalyses.Min(cell => cell.SignedArea);
        var maximumAspectRatio = cellAnalyses.Max(cell => cell.AspectRatio);
        var minimumCornerAngleDegrees = cellAnalyses.Min(cell => cell.MinimumCornerAngleDegrees);
        var minimumFaceOrthogonality = MeasureMinimumOrthogonality(mesh, cellAnalysesById);
        var wakeCellCount = CountWakeCells(cellAnalyses, recipe);
        var compressionDiagnostics = preflightDiagnostics.Events
            .Where(diagnostic => diagnostic.Code == MeshDiagnosticCodes.GapLayerRelaxed)
            .ToArray();
        var compressedLayerCount = compressionDiagnostics.Length;
        var narrowGapPairCount = compressionDiagnostics
            .Select(CreateGapPairKey)
            .Distinct(StringComparer.Ordinal)
            .Count();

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

        var highestAspectCell = cellAnalyses.MaxBy(cell => cell.AspectRatio)!;
        AddThresholdFinding(
            cellAnalyses.Any(IsAspectRatioRejected),
            errors,
            MeshDiagnosticCodes.AspectRatioRejected,
            MeshDiagnosticSeverity.Error,
            "Mesh aspect ratio exceeds the rejection threshold.",
            maximumAspectRatio,
            ResolveAspectRatioRejectThreshold(highestAspectCell.CellType));
        AddThresholdFinding(
            cellAnalyses.Any(IsAspectRatioWarning) && !cellAnalyses.Any(IsAspectRatioRejected),
            events,
            MeshDiagnosticCodes.AspectRatioWarning,
            MeshDiagnosticSeverity.Warning,
            "Mesh aspect ratio exceeds the warning threshold.",
            maximumAspectRatio,
            ResolveAspectRatioWarningThreshold(highestAspectCell.CellType));
        AddThresholdFinding(
            minimumCornerAngleDegrees <= CornerAngleRejectThresholdDegrees,
            errors,
            MeshDiagnosticCodes.CornerAngleRejected,
            MeshDiagnosticSeverity.Error,
            "Mesh corner angle falls below the rejection threshold.",
            minimumCornerAngleDegrees,
            CornerAngleRejectThresholdDegrees);
        AddThresholdFinding(
            minimumCornerAngleDegrees <= CornerAngleWarningThresholdDegrees && minimumCornerAngleDegrees > CornerAngleRejectThresholdDegrees,
            events,
            MeshDiagnosticCodes.CornerAngleWarning,
            MeshDiagnosticSeverity.Warning,
            "Mesh corner angle falls below the warning threshold.",
            minimumCornerAngleDegrees,
            CornerAngleWarningThresholdDegrees);
        AddThresholdFinding(
            minimumFaceOrthogonality <= OrthogonalityRejectThreshold,
            errors,
            MeshDiagnosticCodes.OrthogonalityRejected,
            MeshDiagnosticSeverity.Error,
            "Mesh face orthogonality falls below the rejection threshold.",
            minimumFaceOrthogonality,
            OrthogonalityRejectThreshold);
        AddThresholdFinding(
            minimumFaceOrthogonality <= OrthogonalityWarningThreshold && minimumFaceOrthogonality > OrthogonalityRejectThreshold,
            events,
            MeshDiagnosticCodes.OrthogonalityWarning,
            MeshDiagnosticSeverity.Warning,
            "Mesh face orthogonality falls below the warning threshold.",
            minimumFaceOrthogonality,
            OrthogonalityWarningThreshold);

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
            Diagnostics: diagnostics);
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
        return cell.AspectRatio >= ResolveAspectRatioRejectThreshold(cell.CellType);
    }

    private static bool IsAspectRatioWarning(CellAnalysis cell)
    {
        var warningThreshold = ResolveAspectRatioWarningThreshold(cell.CellType);
        var rejectThreshold = ResolveAspectRatioRejectThreshold(cell.CellType);
        return cell.AspectRatio >= warningThreshold
            && cell.AspectRatio < rejectThreshold;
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

    private static double MeasureMinimumOrthogonality(SolverMesh mesh, IReadOnlyDictionary<int, CellAnalysis> cellAnalyses)
    {
        var values = mesh.Faces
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
                return Math.Abs((normalX * centerVectorX) + (normalY * centerVectorY)) / denominator;
            })
            .DefaultIfEmpty(1.0);

        return values.Min();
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
        double threshold)
    {
        if (!condition)
        {
            return;
        }

        target.Add(new MeshDiagnostic(
            code,
            severity,
            message,
            MeasuredValue: measuredValue,
            Threshold: threshold));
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
}
