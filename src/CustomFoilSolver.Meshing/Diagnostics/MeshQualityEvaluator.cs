using System.Globalization;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;

namespace CustomFoilSolver.Meshing.Diagnostics;

public sealed class MeshQualityEvaluator
{
    private const double AreaTolerance = 1.0e-12;
    private const double AspectRatioWarningThreshold = 25.0;
    private const double AspectRatioRejectThreshold = 100.0;
    private const double CornerAngleWarningThresholdDegrees = 12.0;
    private const double CornerAngleRejectThresholdDegrees = 6.0;
    private const double OrthogonalityWarningThreshold = 0.2;
    private const double OrthogonalityRejectThreshold = 0.05;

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

        AddThresholdFinding(
            maximumAspectRatio >= AspectRatioRejectThreshold,
            errors,
            MeshDiagnosticCodes.AspectRatioRejected,
            MeshDiagnosticSeverity.Error,
            "Mesh aspect ratio exceeds the rejection threshold.",
            maximumAspectRatio,
            AspectRatioRejectThreshold);
        AddThresholdFinding(
            maximumAspectRatio >= AspectRatioWarningThreshold && maximumAspectRatio < AspectRatioRejectThreshold,
            events,
            MeshDiagnosticCodes.AspectRatioWarning,
            MeshDiagnosticSeverity.Warning,
            "Mesh aspect ratio exceeds the warning threshold.",
            maximumAspectRatio,
            AspectRatioWarningThreshold);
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

    private static CellAnalysis AnalyzeCell(SolverCell cell, IReadOnlyDictionary<int, SolverFace> facesById)
    {
        var points = cell.FaceIds
            .Select(faceId => facesById[faceId])
            .SelectMany(face => new[] { face.Start, face.End })
            .Distinct()
            .ToArray();
        var centroid = new SolverPoint(points.Average(point => point.X), points.Average(point => point.Y));
        var polygon = points
            .OrderBy(point => Math.Atan2(point.Y - centroid.Y, point.X - centroid.X))
            .ToArray();

        var area = 0.5 * polygon
            .Select((point, index) =>
            {
                var next = polygon[(index + 1) % polygon.Length];
                return (point.X * next.Y) - (next.X * point.Y);
            })
            .Sum();

        var edgeLengths = polygon
            .Select((point, index) => Distance(point, polygon[(index + 1) % polygon.Length]))
            .ToArray();
        var longestEdge = edgeLengths.Max();
        var shortestEdge = edgeLengths.Min(length => Math.Max(length, AreaTolerance));
        var minAngle = polygon
            .Select((point, index) => MeasureInteriorAngleDegrees(
                polygon[(index + polygon.Length - 1) % polygon.Length],
                point,
                polygon[(index + 1) % polygon.Length]))
            .Min();

        return new CellAnalysis(
            cell.Id,
            Math.Abs(area),
            longestEdge / shortestEdge,
            minAngle,
            centroid,
            polygon.Min(point => point.X),
            polygon.Max(point => point.X),
            polygon.Min(point => point.Y),
            polygon.Max(point => point.Y));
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

    private static double Distance(SolverPoint left, SolverPoint right)
    {
        return Magnitude(right.X - left.X, right.Y - left.Y);
    }

    private static double Magnitude(double x, double y)
    {
        return Math.Sqrt((x * x) + (y * y));
    }

    private static double MeasureInteriorAngleDegrees(SolverPoint previous, SolverPoint current, SolverPoint next)
    {
        var leftX = previous.X - current.X;
        var leftY = previous.Y - current.Y;
        var rightX = next.X - current.X;
        var rightY = next.Y - current.Y;
        var denominator = Math.Max(AreaTolerance, Magnitude(leftX, leftY) * Magnitude(rightX, rightY));
        var cosine = Math.Clamp(((leftX * rightX) + (leftY * rightY)) / denominator, -1.0, 1.0);
        return Math.Acos(cosine) * (180.0 / Math.PI);
    }

    private sealed record CellAnalysis(
        int CellId,
        double SignedArea,
        double AspectRatio,
        double MinimumCornerAngleDegrees,
        SolverPoint Centroid,
        double MinX,
        double MaxX,
        double MinY,
        double MaxY);
}
