using CustomFoilSolver.Cases.Contracts;

namespace CustomFoilSolver.Numerics.Export;

public sealed record FieldExportPoint(double X, double Y)
{
    public double X { get; } = double.IsFinite(X)
        ? X
        : throw new ArgumentOutOfRangeException(nameof(X), "Point X must be finite.");

    public double Y { get; } = double.IsFinite(Y)
        ? Y
        : throw new ArgumentOutOfRangeException(nameof(Y), "Point Y must be finite.");
}

public sealed record FieldExportCell(
    int CellIndex,
    int OriginalCellId,
    double CenterX,
    double CenterY,
    double Area,
    double VelocityX,
    double VelocityY,
    double SpeedMagnitude,
    double Pressure,
    double TurbulentKineticEnergy,
    double TurbulenceIntensityPercent,
    double SpecificDissipationRate,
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

    public double VelocityX { get; } = double.IsFinite(VelocityX)
        ? VelocityX
        : throw new ArgumentOutOfRangeException(nameof(VelocityX), "Cell velocity X must be finite.");

    public double VelocityY { get; } = double.IsFinite(VelocityY)
        ? VelocityY
        : throw new ArgumentOutOfRangeException(nameof(VelocityY), "Cell velocity Y must be finite.");

    public double SpeedMagnitude { get; } = SpeedMagnitude >= 0.0 && double.IsFinite(SpeedMagnitude)
        ? SpeedMagnitude
        : throw new ArgumentOutOfRangeException(nameof(SpeedMagnitude), "Cell speed magnitude must be finite and zero or greater.");

    public double Pressure { get; } = Pressure >= 0.0 && double.IsFinite(Pressure)
        ? Pressure
        : throw new ArgumentOutOfRangeException(nameof(Pressure), "Cell pressure must be finite and zero or greater.");

    public double TurbulentKineticEnergy { get; } = TurbulentKineticEnergy >= 0.0 && double.IsFinite(TurbulentKineticEnergy)
        ? TurbulentKineticEnergy
        : throw new ArgumentOutOfRangeException(nameof(TurbulentKineticEnergy), "Cell turbulent kinetic energy must be finite and zero or greater.");

    public double TurbulenceIntensityPercent { get; } = TurbulenceIntensityPercent >= 0.0 && double.IsFinite(TurbulenceIntensityPercent)
        ? TurbulenceIntensityPercent
        : throw new ArgumentOutOfRangeException(nameof(TurbulenceIntensityPercent), "Cell turbulence intensity must be finite and zero or greater.");

    public double SpecificDissipationRate { get; } = SpecificDissipationRate >= 0.0 && double.IsFinite(SpecificDissipationRate)
        ? SpecificDissipationRate
        : throw new ArgumentOutOfRangeException(nameof(SpecificDissipationRate), "Cell specific dissipation rate must be finite and zero or greater.");

    public IReadOnlyList<FieldExportPoint> Vertices { get; } = Vertices is { Count: >= 3 }
        ? Vertices
        : throw new ArgumentException("Field export cells must carry at least three vertices.", nameof(Vertices));
}

public sealed record FieldExportSurfacePoint(
    double X,
    double Y,
    double Cp,
    double ApproximateWallShearStressMagnitudePascal)
{
    public double X { get; } = double.IsFinite(X)
        ? X
        : throw new ArgumentOutOfRangeException(nameof(X), "Surface sample X must be finite.");

    public double Y { get; } = double.IsFinite(Y)
        ? Y
        : throw new ArgumentOutOfRangeException(nameof(Y), "Surface sample Y must be finite.");

    public double Cp { get; } = double.IsFinite(Cp)
        ? Cp
        : throw new ArgumentOutOfRangeException(nameof(Cp), "Surface pressure coefficient must be finite.");

    public double ApproximateWallShearStressMagnitudePascal { get; } = ApproximateWallShearStressMagnitudePascal >= 0.0 && double.IsFinite(ApproximateWallShearStressMagnitudePascal)
        ? ApproximateWallShearStressMagnitudePascal
        : throw new ArgumentOutOfRangeException(
            nameof(ApproximateWallShearStressMagnitudePascal),
            "Approximate wall shear stress magnitude must be finite and zero or greater.");
}

public sealed record FieldExportSurfaceSeries(
    string BodyId,
    string DisplayName,
    int InputOrder,
    IReadOnlyList<FieldExportSurfacePoint> Samples)
{
    public string BodyId { get; } = string.IsNullOrWhiteSpace(BodyId)
        ? throw new ArgumentException("Surface series body id is required.", nameof(BodyId))
        : BodyId;

    public string DisplayName { get; } = string.IsNullOrWhiteSpace(DisplayName)
        ? throw new ArgumentException("Surface series display name is required.", nameof(DisplayName))
        : DisplayName;

    public int InputOrder { get; } = InputOrder >= 0
        ? InputOrder
        : throw new ArgumentOutOfRangeException(nameof(InputOrder), "Surface series input order must be zero or greater.");

    public IReadOnlyList<FieldExportSurfacePoint> Samples { get; } = Samples is { Count: > 0 }
        ? Samples
        : throw new ArgumentException("Surface series must contain at least one sample.", nameof(Samples));
}

public sealed record FieldExportMeshMetadata(
    int CellCount,
    int FaceCount,
    int BoundaryZoneCount)
{
    public int CellCount { get; } = CellCount > 0
        ? CellCount
        : throw new ArgumentOutOfRangeException(nameof(CellCount), "Cell count must be positive.");

    public int FaceCount { get; } = FaceCount > 0
        ? FaceCount
        : throw new ArgumentOutOfRangeException(nameof(FaceCount), "Face count must be positive.");

    public int BoundaryZoneCount { get; } = BoundaryZoneCount > 0
        ? BoundaryZoneCount
        : throw new ArgumentOutOfRangeException(nameof(BoundaryZoneCount), "Boundary zone count must be positive.");
}

public sealed record FieldExportMetadata(
    TurbulenceModelKind ModelKind,
    string ModelId,
    double ReferenceArea,
    string WallShearQuantityId,
    string WallShearQuantityDescription,
    FieldExportMeshMetadata Mesh)
{
    public TurbulenceModelKind ModelKind { get; } = Enum.IsDefined(ModelKind)
        ? ModelKind
        : throw new ArgumentOutOfRangeException(nameof(ModelKind), "Model kind must be a known enum value.");

    public string ModelId { get; } = string.IsNullOrWhiteSpace(ModelId)
        ? throw new ArgumentException("Model id is required.", nameof(ModelId))
        : ModelId;

    public double ReferenceArea { get; } = ReferenceArea > 0.0 && double.IsFinite(ReferenceArea)
        ? ReferenceArea
        : throw new ArgumentOutOfRangeException(nameof(ReferenceArea), "Reference area must be finite and positive.");

    public string WallShearQuantityId { get; } = string.IsNullOrWhiteSpace(WallShearQuantityId)
        ? throw new ArgumentException("Wall shear quantity id is required.", nameof(WallShearQuantityId))
        : WallShearQuantityId;

    public string WallShearQuantityDescription { get; } = string.IsNullOrWhiteSpace(WallShearQuantityDescription)
        ? throw new ArgumentException("Wall shear quantity description is required.", nameof(WallShearQuantityDescription))
        : WallShearQuantityDescription;

    public FieldExportMeshMetadata Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));
}

public sealed record FieldExportSnapshot(
    IReadOnlyList<FieldExportCell> Cells,
    IReadOnlyList<FieldExportSurfaceSeries> Surfaces,
    FieldExportMetadata Metadata)
{
    public IReadOnlyList<FieldExportCell> Cells { get; } = Cells is { Count: > 0 }
        ? Cells
        : throw new ArgumentException("Field export snapshots must contain at least one cell.", nameof(Cells));

    public IReadOnlyList<FieldExportSurfaceSeries> Surfaces { get; } = Surfaces is { Count: > 0 }
        ? Surfaces
        : throw new ArgumentException("Field export snapshots must contain at least one surface series.", nameof(Surfaces));

    public FieldExportMetadata Metadata { get; } = Metadata ?? throw new ArgumentNullException(nameof(Metadata));
}
