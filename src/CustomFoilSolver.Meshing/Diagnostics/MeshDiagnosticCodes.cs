namespace CustomFoilSolver.Meshing.Diagnostics;

public static class MeshDiagnosticCodes
{
    public const string GapLayerRelaxed = "MESH_GAP_LAYER_RELAXED";
    public const string UnsafeOverrideRejected = "MESH_UNSAFE_OVERRIDE_REJECTED";

    public const string MetricMinimumSignedCellArea = "MESH_METRIC_MIN_SIGNED_CELL_AREA";
    public const string MetricMaximumAspectRatio = "MESH_METRIC_MAX_ASPECT_RATIO";
    public const string MetricMinimumCornerAngle = "MESH_METRIC_MIN_CORNER_ANGLE_DEG";
    public const string MetricMinimumFaceOrthogonality = "MESH_METRIC_MIN_FACE_ORTHOGONALITY";
    public const string MetricWakeCoverage = "MESH_METRIC_WAKE_CELL_COUNT";
    public const string MetricCompressedLayers = "MESH_METRIC_COMPRESSED_LAYER_COUNT";
    public const string MetricNarrowGapPairs = "MESH_METRIC_NARROW_GAP_PAIR_COUNT";
    public const string MetricAverageBodyTouchingCellArea = "MESH_METRIC_AVG_BODY_TOUCH_CELL_AREA";
    public const string MetricBodyTouchingCellAreaStandardDeviation = "MESH_METRIC_STDDEV_BODY_TOUCH_CELL_AREA";
    public const string MetricAverageBodyCrossingLength = "MESH_METRIC_AVG_BODY_CROSSING_LENGTH";
    public const string MetricBodyCrossingLengthStandardDeviation = "MESH_METRIC_STDDEV_BODY_CROSSING_LENGTH";
    public const string MetricSharpCornerCellCount = "MESH_METRIC_SHARP_CORNER_CELL_COUNT";
    public const string MetricVeryHighAspectRatioCellCount = "MESH_METRIC_VERY_HIGH_ASPECT_CELL_COUNT";

    public const string InvalidCellArea = "MESH_INVALID_CELL_AREA";
    public const string AspectRatioWarning = "MESH_ASPECT_RATIO_WARNING";
    public const string AspectRatioRejected = "MESH_ASPECT_RATIO_REJECTED";
    public const string CornerAngleWarning = "MESH_CORNER_ANGLE_WARNING";
    public const string CornerAngleRejected = "MESH_CORNER_ANGLE_REJECTED";
    public const string OrthogonalityWarning = "MESH_FACE_ORTHOGONALITY_WARNING";
    public const string OrthogonalityRejected = "MESH_FACE_ORTHOGONALITY_REJECTED";
    public const string WakeCoverageWarning = "MESH_WAKE_COVERAGE_WARNING";
    public const string LayerCompressionWarning = "MESH_LAYER_COMPRESSION_WARNING";
}
