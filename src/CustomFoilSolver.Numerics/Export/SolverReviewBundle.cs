using CustomFoilSolver.Numerics.Results;

namespace CustomFoilSolver.Numerics.Export;

public sealed record SolverReviewBounds(
    double MinX,
    double MaxX,
    double MinY,
    double MaxY)
{
    public double MinX { get; } = double.IsFinite(MinX)
        ? MinX
        : throw new ArgumentOutOfRangeException(nameof(MinX), "Minimum X must be finite.");

    public double MaxX { get; } = double.IsFinite(MaxX) && MaxX >= MinX
        ? MaxX
        : throw new ArgumentOutOfRangeException(nameof(MaxX), "Maximum X must be finite and greater than or equal to minimum X.");

    public double MinY { get; } = double.IsFinite(MinY)
        ? MinY
        : throw new ArgumentOutOfRangeException(nameof(MinY), "Minimum Y must be finite.");

    public double MaxY { get; } = double.IsFinite(MaxY) && MaxY >= MinY
        ? MaxY
        : throw new ArgumentOutOfRangeException(nameof(MaxY), "Maximum Y must be finite and greater than or equal to minimum Y.");
}

public sealed record SolverReviewCellGeometry(
    int CellIndex,
    int OriginalCellId,
    double CenterX,
    double CenterY,
    double Area,
    IReadOnlyList<FieldExportPoint> Vertices)
{
    public int CellIndex { get; } = CellIndex >= 0
        ? CellIndex
        : throw new ArgumentOutOfRangeException(nameof(CellIndex), "Cell index must be zero or greater.");

    public int OriginalCellId { get; } = OriginalCellId >= 0
        ? OriginalCellId
        : throw new ArgumentOutOfRangeException(nameof(OriginalCellId), "Original cell id must be zero or greater.");

    public double CenterX { get; } = double.IsFinite(CenterX)
        ? CenterX
        : throw new ArgumentOutOfRangeException(nameof(CenterX), "Cell center X must be finite.");

    public double CenterY { get; } = double.IsFinite(CenterY)
        ? CenterY
        : throw new ArgumentOutOfRangeException(nameof(CenterY), "Cell center Y must be finite.");

    public double Area { get; } = Area > 0.0 && double.IsFinite(Area)
        ? Area
        : throw new ArgumentOutOfRangeException(nameof(Area), "Cell area must be finite and positive.");

    public IReadOnlyList<FieldExportPoint> Vertices { get; } = Vertices is { Count: >= 3 }
        ? Vertices
        : throw new ArgumentException("Review-cell geometry must carry at least three vertices.", nameof(Vertices));
}

public sealed record SolverReviewFaceSegment(
    int FaceIndex,
    int OriginalFaceId,
    double StartX,
    double StartY,
    double EndX,
    double EndY,
    int LeftCellIndex,
    int RightCellIndex,
    bool IsBoundary,
    bool IsWall,
    string BoundaryType,
    string? BodyId)
{
    public int FaceIndex { get; } = FaceIndex >= 0
        ? FaceIndex
        : throw new ArgumentOutOfRangeException(nameof(FaceIndex), "Face index must be zero or greater.");

    public int OriginalFaceId { get; } = OriginalFaceId >= 0
        ? OriginalFaceId
        : throw new ArgumentOutOfRangeException(nameof(OriginalFaceId), "Original face id must be zero or greater.");

    public double StartX { get; } = double.IsFinite(StartX)
        ? StartX
        : throw new ArgumentOutOfRangeException(nameof(StartX), "Face start X must be finite.");

    public double StartY { get; } = double.IsFinite(StartY)
        ? StartY
        : throw new ArgumentOutOfRangeException(nameof(StartY), "Face start Y must be finite.");

    public double EndX { get; } = double.IsFinite(EndX)
        ? EndX
        : throw new ArgumentOutOfRangeException(nameof(EndX), "Face end X must be finite.");

    public double EndY { get; } = double.IsFinite(EndY)
        ? EndY
        : throw new ArgumentOutOfRangeException(nameof(EndY), "Face end Y must be finite.");

    public int LeftCellIndex { get; } = LeftCellIndex >= 0
        ? LeftCellIndex
        : throw new ArgumentOutOfRangeException(nameof(LeftCellIndex), "Left cell index must be zero or greater.");

    public int RightCellIndex { get; } = RightCellIndex >= -1
        ? RightCellIndex
        : throw new ArgumentOutOfRangeException(nameof(RightCellIndex), "Right cell index must be -1 or greater.");

    public bool IsBoundary { get; } = IsBoundary;

    public bool IsWall { get; } = IsWall;

    public string BoundaryType { get; } = string.IsNullOrWhiteSpace(BoundaryType)
        ? throw new ArgumentException("Boundary type is required.", nameof(BoundaryType))
        : BoundaryType;

    public string? BodyId { get; } = BodyId;
}

public sealed record SolverReviewScalarField(
    string Id,
    string DisplayName,
    string Unit,
    double Minimum,
    double Maximum,
    IReadOnlyList<double> Values)
{
    public string Id { get; } = string.IsNullOrWhiteSpace(Id)
        ? throw new ArgumentException("Scalar field id is required.", nameof(Id))
        : Id;

    public string DisplayName { get; } = string.IsNullOrWhiteSpace(DisplayName)
        ? throw new ArgumentException("Scalar field display name is required.", nameof(DisplayName))
        : DisplayName;

    public string Unit { get; } = Unit ?? string.Empty;

    public double Minimum { get; } = double.IsFinite(Minimum)
        ? Minimum
        : throw new ArgumentOutOfRangeException(nameof(Minimum), "Scalar field minimum must be finite.");

    public double Maximum { get; } = double.IsFinite(Maximum) && Maximum >= Minimum
        ? Maximum
        : throw new ArgumentOutOfRangeException(nameof(Maximum), "Scalar field maximum must be finite and greater than or equal to minimum.");

    public IReadOnlyList<double> Values { get; } = Values ?? throw new ArgumentNullException(nameof(Values));
}

public sealed record SolverReviewReferencePoint(
    double AngleOfAttackDegrees,
    string? ExpectedRuntimeStatus,
    double? Lift,
    double? Drag,
    double? Cx,
    double? Cy,
    string? Notes)
{
    public double AngleOfAttackDegrees { get; } = double.IsFinite(AngleOfAttackDegrees)
        ? AngleOfAttackDegrees
        : throw new ArgumentOutOfRangeException(nameof(AngleOfAttackDegrees), "Reference-point angle of attack must be finite.");

    public string? ExpectedRuntimeStatus { get; } = string.IsNullOrWhiteSpace(ExpectedRuntimeStatus)
        ? null
        : ExpectedRuntimeStatus;

    public double? Lift { get; } = Lift is null || double.IsFinite(Lift.Value)
        ? Lift
        : throw new ArgumentOutOfRangeException(nameof(Lift), "Reference lift must be finite when present.");

    public double? Drag { get; } = Drag is null || double.IsFinite(Drag.Value)
        ? Drag
        : throw new ArgumentOutOfRangeException(nameof(Drag), "Reference drag must be finite when present.");

    public double? Cx { get; } = Cx is null || double.IsFinite(Cx.Value)
        ? Cx
        : throw new ArgumentOutOfRangeException(nameof(Cx), "Reference Cx must be finite when present.");

    public double? Cy { get; } = Cy is null || double.IsFinite(Cy.Value)
        ? Cy
        : throw new ArgumentOutOfRangeException(nameof(Cy), "Reference Cy must be finite when present.");

    public string? Notes { get; } = string.IsNullOrWhiteSpace(Notes)
        ? null
        : Notes;
}

public sealed record SolverReviewRunSummary(
    double? Lift,
    double? Drag,
    double? Cx,
    double? Cy,
    double ReferenceArea)
{
    public double? Lift { get; } = Lift is null || double.IsFinite(Lift.Value)
        ? Lift
        : throw new ArgumentOutOfRangeException(nameof(Lift), "Run-summary lift must be finite when present.");

    public double? Drag { get; } = Drag is null || double.IsFinite(Drag.Value)
        ? Drag
        : throw new ArgumentOutOfRangeException(nameof(Drag), "Run-summary drag must be finite when present.");

    public double? Cx { get; } = Cx is null || double.IsFinite(Cx.Value)
        ? Cx
        : throw new ArgumentOutOfRangeException(nameof(Cx), "Run-summary Cx must be finite when present.");

    public double? Cy { get; } = Cy is null || double.IsFinite(Cy.Value)
        ? Cy
        : throw new ArgumentOutOfRangeException(nameof(Cy), "Run-summary Cy must be finite when present.");

    public double ReferenceArea { get; } = ReferenceArea > 0.0 && double.IsFinite(ReferenceArea)
        ? ReferenceArea
        : throw new ArgumentOutOfRangeException(nameof(ReferenceArea), "Run-summary reference area must be finite and positive.");
}

public sealed record SolverReviewMetadata(
    string CaseId,
    string DisplayName,
    string GeneratedUtcIso8601,
    double AngleOfAttackDegrees,
    string ModelId,
    string ModelKind,
    string Status,
    double ReferenceArea,
    int CellCount,
    int FaceCount,
    int BoundaryZoneCount,
    int CompletedIterations,
    IReadOnlyList<string> Warnings)
{
    public string CaseId { get; } = string.IsNullOrWhiteSpace(CaseId)
        ? throw new ArgumentException("Case id is required.", nameof(CaseId))
        : CaseId;

    public string DisplayName { get; } = string.IsNullOrWhiteSpace(DisplayName)
        ? throw new ArgumentException("Display name is required.", nameof(DisplayName))
        : DisplayName;

    public string GeneratedUtcIso8601 { get; } = string.IsNullOrWhiteSpace(GeneratedUtcIso8601)
        ? throw new ArgumentException("Generated timestamp is required.", nameof(GeneratedUtcIso8601))
        : GeneratedUtcIso8601;

    public double AngleOfAttackDegrees { get; } = double.IsFinite(AngleOfAttackDegrees)
        ? AngleOfAttackDegrees
        : throw new ArgumentOutOfRangeException(nameof(AngleOfAttackDegrees), "Angle of attack must be finite.");

    public string ModelId { get; } = string.IsNullOrWhiteSpace(ModelId)
        ? throw new ArgumentException("Model id is required.", nameof(ModelId))
        : ModelId;

    public string ModelKind { get; } = string.IsNullOrWhiteSpace(ModelKind)
        ? throw new ArgumentException("Model kind is required.", nameof(ModelKind))
        : ModelKind;

    public string Status { get; } = string.IsNullOrWhiteSpace(Status)
        ? throw new ArgumentException("Status is required.", nameof(Status))
        : Status;

    public double ReferenceArea { get; } = ReferenceArea > 0.0 && double.IsFinite(ReferenceArea)
        ? ReferenceArea
        : throw new ArgumentOutOfRangeException(nameof(ReferenceArea), "Reference area must be finite and positive.");

    public int CellCount { get; } = CellCount > 0
        ? CellCount
        : throw new ArgumentOutOfRangeException(nameof(CellCount), "Cell count must be positive.");

    public int FaceCount { get; } = FaceCount > 0
        ? FaceCount
        : throw new ArgumentOutOfRangeException(nameof(FaceCount), "Face count must be positive.");

    public int BoundaryZoneCount { get; } = BoundaryZoneCount > 0
        ? BoundaryZoneCount
        : throw new ArgumentOutOfRangeException(nameof(BoundaryZoneCount), "Boundary-zone count must be positive.");

    public int CompletedIterations { get; } = CompletedIterations >= 0
        ? CompletedIterations
        : throw new ArgumentOutOfRangeException(nameof(CompletedIterations), "Completed iterations must be zero or greater.");

    public IReadOnlyList<string> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));
}

public sealed record SolverReviewBundle(
    SolverReviewMetadata Metadata,
    SolverReviewBounds Bounds,
    SolverReviewRunSummary RunSummary,
    SolverReviewReferencePoint? ReferencePoint,
    IReadOnlyList<SolverReviewCellGeometry> Cells,
    IReadOnlyList<SolverReviewFaceSegment> Faces,
    IReadOnlyList<SolverReviewScalarField> ScalarFields,
    IReadOnlyList<FieldExportSurfaceSeries> Surfaces,
    IReadOnlyList<SingleRunResidualSample> ResidualHistory,
    IReadOnlyList<SingleRunForceSample> ForceHistory)
{
    public SolverReviewMetadata Metadata { get; } = Metadata ?? throw new ArgumentNullException(nameof(Metadata));

    public SolverReviewBounds Bounds { get; } = Bounds ?? throw new ArgumentNullException(nameof(Bounds));

    public SolverReviewRunSummary RunSummary { get; } = RunSummary ?? throw new ArgumentNullException(nameof(RunSummary));

    public SolverReviewReferencePoint? ReferencePoint { get; } = ReferencePoint;

    public IReadOnlyList<SolverReviewCellGeometry> Cells { get; } = Cells is { Count: > 0 }
        ? Cells
        : throw new ArgumentException("Review bundle must contain at least one cell.", nameof(Cells));

    public IReadOnlyList<SolverReviewFaceSegment> Faces { get; } = Faces is { Count: > 0 }
        ? Faces
        : throw new ArgumentException("Review bundle must contain at least one face segment.", nameof(Faces));

    public IReadOnlyList<SolverReviewScalarField> ScalarFields { get; } = ScalarFields is { Count: > 0 }
        ? ScalarFields
        : throw new ArgumentException("Review bundle must contain at least one scalar field.", nameof(ScalarFields));

    public IReadOnlyList<FieldExportSurfaceSeries> Surfaces { get; } = Surfaces is { Count: > 0 }
        ? Surfaces
        : throw new ArgumentException("Review bundle must contain at least one surface series.", nameof(Surfaces));

    public IReadOnlyList<SingleRunResidualSample> ResidualHistory { get; } = ResidualHistory ?? throw new ArgumentNullException(nameof(ResidualHistory));

    public IReadOnlyList<SingleRunForceSample> ForceHistory { get; } = ForceHistory ?? throw new ArgumentNullException(nameof(ForceHistory));
}
