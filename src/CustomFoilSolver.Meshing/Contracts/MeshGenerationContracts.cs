using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.Domain;

namespace CustomFoilSolver.Meshing.Contracts;

public enum MeshGenerationPreset
{
    SolverDefault,
    HighLiftGapAware,
    ValidationFarfield,
}

public enum MeshDiagnosticSeverity
{
    Info,
    Warning,
    Error,
}

public sealed record MeshOperatingPointHint(
    double ReferenceReynoldsNumber,
    double TargetWallYPlus,
    string? Notes = null)
{
    public double ReferenceReynoldsNumber { get; } = ReferenceReynoldsNumber > 0.0
        ? ReferenceReynoldsNumber
        : throw new ArgumentOutOfRangeException(nameof(ReferenceReynoldsNumber), "Reference Reynolds number must be positive.");

    public double TargetWallYPlus { get; } = TargetWallYPlus > 0.0
        ? TargetWallYPlus
        : throw new ArgumentOutOfRangeException(nameof(TargetWallYPlus), "Target wall y+ must be positive.");
}

public sealed record MeshGenerationOverrides(
    int? TargetSurfacePointsPerBody = null,
    double? FirstLayerHeight = null,
    double? LayerGrowthFactor = null,
    int? WallLayerCount = null,
    double? WakeLengthInReferenceChords = null,
    double? FarfieldRadiusInReferenceChords = null)
{
    public int? TargetSurfacePointsPerBody { get; } = TargetSurfacePointsPerBody is null or > 0
        ? TargetSurfacePointsPerBody
        : throw new ArgumentOutOfRangeException(nameof(TargetSurfacePointsPerBody), "Target surface points per body must be positive.");

    public double? FirstLayerHeight { get; } = FirstLayerHeight is null || FirstLayerHeight > 0.0
        ? FirstLayerHeight
        : throw new ArgumentOutOfRangeException(nameof(FirstLayerHeight), "First-layer height must be positive.");

    public double? LayerGrowthFactor { get; } = LayerGrowthFactor is null || LayerGrowthFactor > 1.0
        ? LayerGrowthFactor
        : throw new ArgumentOutOfRangeException(nameof(LayerGrowthFactor), "Layer growth factor must be greater than 1.0.");

    public int? WallLayerCount { get; } = WallLayerCount is null or > 0
        ? WallLayerCount
        : throw new ArgumentOutOfRangeException(nameof(WallLayerCount), "Wall-layer count must be positive.");

    public double? WakeLengthInReferenceChords { get; } = WakeLengthInReferenceChords is null || WakeLengthInReferenceChords > 0.0
        ? WakeLengthInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(WakeLengthInReferenceChords), "Wake length must be positive.");

    public double? FarfieldRadiusInReferenceChords { get; } = FarfieldRadiusInReferenceChords is null || FarfieldRadiusInReferenceChords > 0.0
        ? FarfieldRadiusInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(FarfieldRadiusInReferenceChords), "Farfield radius must be positive.");
}

public sealed record MeshDiagnostic(
    string Code,
    MeshDiagnosticSeverity Severity,
    string Message,
    string? ElementId = null,
    string? RelatedElementId = null,
    double? MeasuredValue = null,
    double? Threshold = null)
{
    public string Code { get; } = string.IsNullOrWhiteSpace(Code)
        ? throw new ArgumentException("Diagnostic code is required.", nameof(Code))
        : Code;

    public MeshDiagnosticSeverity Severity { get; } = Enum.IsDefined(Severity)
        ? Severity
        : throw new ArgumentOutOfRangeException(nameof(Severity), "Diagnostic severity must be a known enum value.");

    public string Message { get; } = string.IsNullOrWhiteSpace(Message)
        ? throw new ArgumentException("Diagnostic message is required.", nameof(Message))
        : Message;
}

public sealed record MeshGenerationDiagnostics
{
    public static MeshGenerationDiagnostics Empty { get; } = new([], []);

    public MeshGenerationDiagnostics(
        IReadOnlyList<MeshDiagnostic> Events,
        IReadOnlyList<MeshDiagnostic> Errors)
    {
        this.Events = Events ?? throw new ArgumentNullException(nameof(Events));
        this.Errors = Errors ?? throw new ArgumentNullException(nameof(Errors));
    }

    public IReadOnlyList<MeshDiagnostic> Events { get; }

    public IReadOnlyList<MeshDiagnostic> Errors { get; }

    public bool HasEvents => Events.Count > 0;

    public bool HasErrors => Errors.Count > 0;
}

public sealed record MeshWallSpacingAssumption(
    string AssumptionId,
    double ReferenceReynoldsNumber,
    double TargetWallYPlus,
    double FirstLayerHeight,
    string Notes)
{
    public string AssumptionId { get; } = string.IsNullOrWhiteSpace(AssumptionId)
        ? throw new ArgumentException("Wall-spacing assumption id is required.", nameof(AssumptionId))
        : AssumptionId;

    public double ReferenceReynoldsNumber { get; } = ReferenceReynoldsNumber > 0.0
        ? ReferenceReynoldsNumber
        : throw new ArgumentOutOfRangeException(nameof(ReferenceReynoldsNumber), "Reference Reynolds number must be positive.");

    public double TargetWallYPlus { get; } = TargetWallYPlus > 0.0
        ? TargetWallYPlus
        : throw new ArgumentOutOfRangeException(nameof(TargetWallYPlus), "Target wall y+ must be positive.");

    public double FirstLayerHeight { get; } = FirstLayerHeight > 0.0
        ? FirstLayerHeight
        : throw new ArgumentOutOfRangeException(nameof(FirstLayerHeight), "First-layer height must be positive.");

    public string Notes { get; } = string.IsNullOrWhiteSpace(Notes)
        ? throw new ArgumentException("Wall-spacing assumption notes are required.", nameof(Notes))
        : Notes;
}

public sealed record MeshRecipeMetadata(
    MeshGenerationPreset Preset,
    MeshWallSpacingAssumption WallSpacing,
    double ReferenceChord,
    bool WarningsIssued,
    string OverrideSummary)
{
    public MeshGenerationPreset Preset { get; } = Enum.IsDefined(Preset)
        ? Preset
        : throw new ArgumentOutOfRangeException(nameof(Preset), "Mesh preset must be a known enum value.");

    public MeshWallSpacingAssumption WallSpacing { get; } = WallSpacing ?? throw new ArgumentNullException(nameof(WallSpacing));

    public double ReferenceChord { get; } = ReferenceChord > 0.0
        ? ReferenceChord
        : throw new ArgumentOutOfRangeException(nameof(ReferenceChord), "Reference chord must be positive.");

    public string OverrideSummary { get; } = string.IsNullOrWhiteSpace(OverrideSummary)
        ? throw new ArgumentException("Override summary is required.", nameof(OverrideSummary))
        : OverrideSummary;

    public static MeshRecipeMetadata ForAcceptedMesh(
        MeshGenerationPreset preset,
        MeshWallSpacingAssumption wallSpacing,
        double referenceChord,
        bool warningsIssued,
        string overrideSummary)
    {
        return new MeshRecipeMetadata(preset, wallSpacing, referenceChord, warningsIssued, overrideSummary);
    }
}

public sealed record MeshGenerationRequest(
    SectionGeometry Section,
    MeshGenerationPreset Preset,
    MeshGenerationOverrides? Overrides = null,
    MeshOperatingPointHint? OperatingPointHint = null)
{
    public SectionGeometry Section { get; } = Section ?? throw new ArgumentNullException(nameof(Section));

    public MeshGenerationPreset Preset { get; } = Enum.IsDefined(Preset)
        ? Preset
        : throw new ArgumentOutOfRangeException(nameof(Preset), "Mesh preset must be a known enum value.");
}

public sealed record MeshGenerationResult(
    bool Accepted,
    SolverMesh? Mesh,
    MeshRecipeMetadata Recipe,
    MeshGenerationDiagnostics Diagnostics)
{
    public SolverMesh? Mesh { get; } = Mesh;

    public MeshRecipeMetadata Recipe { get; } = Recipe ?? throw new ArgumentNullException(nameof(Recipe));

    public MeshGenerationDiagnostics Diagnostics { get; } = Diagnostics ?? throw new ArgumentNullException(nameof(Diagnostics));
}
