using CustomFoilSolver.Meshing.Contracts;

namespace CustomFoilSolver.Meshing.Domain;

public readonly record struct SolverPoint(double X, double Y);

public enum SolverCellType
{
    Fluid,
    CutCell,
    BoundaryLayer,
}

public enum SolverBoundaryType
{
    Wall,
    Wake,
    Farfield,
    Symmetry,
}

public sealed record SolverCell(int Id, IReadOnlyList<int> FaceIds, SolverCellType CellType)
{
    public int Id { get; } = Id >= 0
        ? Id
        : throw new ArgumentOutOfRangeException(nameof(Id), "Cell id must be zero or greater.");

    public IReadOnlyList<int> FaceIds { get; } = FaceIds is { Count: >= 3 }
        ? FaceIds
        : throw new ArgumentException("A solver cell must reference at least three faces.", nameof(FaceIds));

    public SolverCellType CellType { get; } = Enum.IsDefined(CellType)
        ? CellType
        : throw new ArgumentOutOfRangeException(nameof(CellType), "Cell type must be a known enum value.");
}

public sealed record SolverFace(
    int Id,
    SolverPoint Start,
    SolverPoint End,
    int LeftCellId,
    int? RightCellId,
    string? BoundarySegmentId = null)
{
    public int Id { get; } = Id >= 0
        ? Id
        : throw new ArgumentOutOfRangeException(nameof(Id), "Face id must be zero or greater.");

    public int LeftCellId { get; } = LeftCellId >= 0
        ? LeftCellId
        : throw new ArgumentOutOfRangeException(nameof(LeftCellId), "Left cell id must be zero or greater.");

    public int? RightCellId { get; } = RightCellId is null || RightCellId >= 0
        ? RightCellId
        : throw new ArgumentOutOfRangeException(nameof(RightCellId), "Right cell id must be zero or greater when present.");
}

public sealed record SolverBoundarySegment(
    string SegmentId,
    SolverBoundaryType BoundaryType,
    string? BodyId,
    IReadOnlyList<int> FaceIds)
{
    public string SegmentId { get; } = string.IsNullOrWhiteSpace(SegmentId)
        ? throw new ArgumentException("Boundary segment id is required.", nameof(SegmentId))
        : SegmentId;

    public SolverBoundaryType BoundaryType { get; } = Enum.IsDefined(BoundaryType)
        ? BoundaryType
        : throw new ArgumentOutOfRangeException(nameof(BoundaryType), "Boundary type must be a known enum value.");

    public IReadOnlyList<int> FaceIds { get; } = FaceIds is { Count: > 0 }
        ? FaceIds
        : throw new ArgumentException("Boundary segment must reference at least one face.", nameof(FaceIds));
}

public sealed record SolverBodyIdentity(string BodyId, string DisplayName, int InputOrder)
{
    public string BodyId { get; } = string.IsNullOrWhiteSpace(BodyId)
        ? throw new ArgumentException("Body id is required.", nameof(BodyId))
        : BodyId;

    public string DisplayName { get; } = string.IsNullOrWhiteSpace(DisplayName)
        ? throw new ArgumentException("Display name is required.", nameof(DisplayName))
        : DisplayName;

    public int InputOrder { get; } = InputOrder >= 0
        ? InputOrder
        : throw new ArgumentOutOfRangeException(nameof(InputOrder), "Input order must be zero or greater.");
}

public sealed record SolverMesh(
    IReadOnlyList<SolverCell> Cells,
    IReadOnlyList<SolverFace> Faces,
    IReadOnlyList<SolverBoundarySegment> Boundaries,
    IReadOnlyList<SolverBodyIdentity> BodyIdentities,
    MeshRecipeMetadata Recipe)
{
    public IReadOnlyList<SolverCell> Cells { get; } = Cells ?? throw new ArgumentNullException(nameof(Cells));

    public IReadOnlyList<SolverFace> Faces { get; } = Faces ?? throw new ArgumentNullException(nameof(Faces));

    public IReadOnlyList<SolverBoundarySegment> Boundaries { get; } = Boundaries ?? throw new ArgumentNullException(nameof(Boundaries));

    public IReadOnlyList<SolverBodyIdentity> BodyIdentities { get; } = BodyIdentities ?? throw new ArgumentNullException(nameof(BodyIdentities));

    public MeshRecipeMetadata Recipe { get; } = Recipe ?? throw new ArgumentNullException(nameof(Recipe));
}
