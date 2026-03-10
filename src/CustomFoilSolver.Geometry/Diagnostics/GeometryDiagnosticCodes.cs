namespace CustomFoilSolver.Geometry.Diagnostics;

public static class GeometryDiagnosticCodes
{
    public const string ParseInvalidCoordinate = "GEOM_PARSE_INVALID_COORDINATE";
    public const string ParseUnsupportedFormat = "GEOM_PARSE_UNSUPPORTED_FORMAT";
    public const string ParseTooFewPoints = "GEOM_PARSE_TOO_FEW_POINTS";

    public const string NormalizeDuplicatePoint = "GEOM_NORMALIZE_DUPLICATE_POINT";
    public const string NormalizeDuplicateTrailingEdge = "GEOM_NORMALIZE_DUPLICATE_TRAILING_EDGE";
    public const string NormalizeReversedTraversal = "GEOM_NORMALIZE_REVERSED_TRAVERSAL";

    public const string TopologySelfIntersection = "GEOM_TOPOLOGY_SELF_INTERSECTION";
    public const string TopologyDisconnectedInterior = "GEOM_TOPOLOGY_DISCONNECTED_INTERIOR";

    public const string ReferenceAxisAmbiguous = "GEOM_REFERENCE_AXIS_AMBIGUOUS";
    public const string ReferenceChordMissing = "GEOM_REFERENCE_CHORD_MISSING";

    public const string MultiGapBelowTolerance = "GEOM_MULTI_GAP_BELOW_TOLERANCE";
    public const string MultiElementOverlap = "GEOM_MULTI_ELEMENT_OVERLAP";
    public const string MultiElementContained = "GEOM_MULTI_ELEMENT_CONTAINED";
}
