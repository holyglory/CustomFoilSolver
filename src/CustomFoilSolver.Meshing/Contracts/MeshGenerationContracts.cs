using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.Domain;

namespace CustomFoilSolver.Meshing.Contracts;

public enum MeshGenerationPreset
{
    SolverDefault,
    HighLiftGapAware,
    ValidationFarfield,
}

public enum MeshTopologyKind
{
    Auto,
    BodyFitted,
    CartesianCutCell,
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

public sealed record MeshDistanceRefinementBand(
    double DistanceInReferenceChords,
    int RefinementLevel)
{
    public double DistanceInReferenceChords { get; } = DistanceInReferenceChords > 0.0
        ? DistanceInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(DistanceInReferenceChords), "Refinement-band distance must be positive.");

    public int RefinementLevel { get; } = RefinementLevel >= 0
        ? RefinementLevel
        : throw new ArgumentOutOfRangeException(nameof(RefinementLevel), "Refinement level must be zero or greater.");
}

public sealed record MeshGenerationOverrides(
    int? TargetSurfacePointsPerBody = null,
    int? MaximumBackgroundIntervalsPerAxis = null,
    MeshTopologyKind? TopologyKind = null,
    double? FirstLayerHeight = null,
    double? LayerGrowthFactor = null,
    int? WallLayerCount = null,
    double? WakeLengthInReferenceChords = null,
    double? WakeHalfWidthInReferenceChords = null,
    double? WakeTargetCellSizeInReferenceChords = null,
    double? FarfieldRadiusInReferenceChords = null,
    double? UpstreamFarfieldExtentInReferenceChords = null,
    double? DownstreamFarfieldExtentInReferenceChords = null,
    double? LateralFarfieldExtentInReferenceChords = null,
    double? NearBodyRefinementBandThicknessInReferenceChords = null,
    double? NearBodyTargetCellSizeInReferenceChords = null,
    double? NearBodyGlobalXAxisBandThicknessInReferenceChords = null,
    double? NearBodyGlobalYAxisBandThicknessInReferenceChords = null,
    double? NearBodyGlobalXAxisTargetCellSizeInReferenceChords = null,
    double? NearBodyGlobalYAxisTargetCellSizeInReferenceChords = null,
    double? BodyIntersectingCellMaximumSizeRatio = null,
    double? LeadingEdgeRefinementRadiusInReferenceChords = null,
    double? TrailingEdgeRefinementRadiusInReferenceChords = null,
    double? GlobalTargetCellSizeInReferenceChords = null,
    int? MaximumLocalRefinementDepth = null,
    IReadOnlyList<MeshDistanceRefinementBand>? BoundaryLayerRefinementBands = null,
    IReadOnlyList<MeshDistanceRefinementBand>? WakeRefinementBands = null,
    double? WakeSpreadAngleDegrees = null,
    double? WakeAngleOfAttackMinimumDegrees = null,
    double? WakeAngleOfAttackMaximumDegrees = null)
{
    public int? TargetSurfacePointsPerBody { get; } = TargetSurfacePointsPerBody is null or > 0
        ? TargetSurfacePointsPerBody
        : throw new ArgumentOutOfRangeException(nameof(TargetSurfacePointsPerBody), "Target surface points per body must be positive.");

    public int? MaximumBackgroundIntervalsPerAxis { get; } = MaximumBackgroundIntervalsPerAxis is null or > 0
        ? MaximumBackgroundIntervalsPerAxis
        : throw new ArgumentOutOfRangeException(nameof(MaximumBackgroundIntervalsPerAxis), "Maximum background intervals per axis must be positive.");

    public MeshTopologyKind? TopologyKind { get; } = TopologyKind is null || Enum.IsDefined(TopologyKind.Value)
        ? TopologyKind
        : throw new ArgumentOutOfRangeException(nameof(TopologyKind), "Mesh topology kind must be known when specified.");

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

    public double? WakeHalfWidthInReferenceChords { get; } = WakeHalfWidthInReferenceChords is null || WakeHalfWidthInReferenceChords > 0.0
        ? WakeHalfWidthInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(WakeHalfWidthInReferenceChords), "Wake half-width must be positive.");

    public double? WakeTargetCellSizeInReferenceChords { get; } = WakeTargetCellSizeInReferenceChords is null || WakeTargetCellSizeInReferenceChords > 0.0
        ? WakeTargetCellSizeInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(WakeTargetCellSizeInReferenceChords), "Wake target cell size must be positive.");

    public double? FarfieldRadiusInReferenceChords { get; } = FarfieldRadiusInReferenceChords is null || FarfieldRadiusInReferenceChords > 0.0
        ? FarfieldRadiusInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(FarfieldRadiusInReferenceChords), "Farfield radius must be positive.");

    public double? UpstreamFarfieldExtentInReferenceChords { get; } = UpstreamFarfieldExtentInReferenceChords is null || UpstreamFarfieldExtentInReferenceChords > 0.0
        ? UpstreamFarfieldExtentInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(UpstreamFarfieldExtentInReferenceChords), "Upstream farfield extent must be positive.");

    public double? DownstreamFarfieldExtentInReferenceChords { get; } = DownstreamFarfieldExtentInReferenceChords is null || DownstreamFarfieldExtentInReferenceChords > 0.0
        ? DownstreamFarfieldExtentInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(DownstreamFarfieldExtentInReferenceChords), "Downstream farfield extent must be positive.");

    public double? LateralFarfieldExtentInReferenceChords { get; } = LateralFarfieldExtentInReferenceChords is null || LateralFarfieldExtentInReferenceChords > 0.0
        ? LateralFarfieldExtentInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(LateralFarfieldExtentInReferenceChords), "Lateral farfield extent must be positive.");

    public double? NearBodyRefinementBandThicknessInReferenceChords { get; } = NearBodyRefinementBandThicknessInReferenceChords is null || NearBodyRefinementBandThicknessInReferenceChords > 0.0
        ? NearBodyRefinementBandThicknessInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(NearBodyRefinementBandThicknessInReferenceChords), "Near-body refinement band thickness must be positive.");

    public double? NearBodyTargetCellSizeInReferenceChords { get; } = NearBodyTargetCellSizeInReferenceChords is null || NearBodyTargetCellSizeInReferenceChords > 0.0
        ? NearBodyTargetCellSizeInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(NearBodyTargetCellSizeInReferenceChords), "Near-body target cell size must be positive.");

    public double? NearBodyGlobalXAxisBandThicknessInReferenceChords { get; } = NearBodyGlobalXAxisBandThicknessInReferenceChords is null || NearBodyGlobalXAxisBandThicknessInReferenceChords > 0.0
        ? NearBodyGlobalXAxisBandThicknessInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(NearBodyGlobalXAxisBandThicknessInReferenceChords), "Near-body global x-axis band thickness must be positive.");

    public double? NearBodyGlobalYAxisBandThicknessInReferenceChords { get; } = NearBodyGlobalYAxisBandThicknessInReferenceChords is null || NearBodyGlobalYAxisBandThicknessInReferenceChords > 0.0
        ? NearBodyGlobalYAxisBandThicknessInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(NearBodyGlobalYAxisBandThicknessInReferenceChords), "Near-body global y-axis band thickness must be positive.");

    public double? NearBodyGlobalXAxisTargetCellSizeInReferenceChords { get; } = NearBodyGlobalXAxisTargetCellSizeInReferenceChords is null || NearBodyGlobalXAxisTargetCellSizeInReferenceChords > 0.0
        ? NearBodyGlobalXAxisTargetCellSizeInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(NearBodyGlobalXAxisTargetCellSizeInReferenceChords), "Near-body global x-axis target cell size must be positive.");

    public double? NearBodyGlobalYAxisTargetCellSizeInReferenceChords { get; } = NearBodyGlobalYAxisTargetCellSizeInReferenceChords is null || NearBodyGlobalYAxisTargetCellSizeInReferenceChords > 0.0
        ? NearBodyGlobalYAxisTargetCellSizeInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(NearBodyGlobalYAxisTargetCellSizeInReferenceChords), "Near-body global y-axis target cell size must be positive.");

    public double? BodyIntersectingCellMaximumSizeRatio { get; } = BodyIntersectingCellMaximumSizeRatio is null || BodyIntersectingCellMaximumSizeRatio > 1.0
        ? BodyIntersectingCellMaximumSizeRatio
        : throw new ArgumentOutOfRangeException(nameof(BodyIntersectingCellMaximumSizeRatio), "Body-intersecting cell maximum size ratio must be greater than 1.0.");

    public double? LeadingEdgeRefinementRadiusInReferenceChords { get; } = LeadingEdgeRefinementRadiusInReferenceChords is null || LeadingEdgeRefinementRadiusInReferenceChords > 0.0
        ? LeadingEdgeRefinementRadiusInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(LeadingEdgeRefinementRadiusInReferenceChords), "Leading-edge refinement radius must be positive.");

    public double? TrailingEdgeRefinementRadiusInReferenceChords { get; } = TrailingEdgeRefinementRadiusInReferenceChords is null || TrailingEdgeRefinementRadiusInReferenceChords > 0.0
        ? TrailingEdgeRefinementRadiusInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(TrailingEdgeRefinementRadiusInReferenceChords), "Trailing-edge refinement radius must be positive.");

    public double? GlobalTargetCellSizeInReferenceChords { get; } = GlobalTargetCellSizeInReferenceChords is null || GlobalTargetCellSizeInReferenceChords > 0.0
        ? GlobalTargetCellSizeInReferenceChords
        : throw new ArgumentOutOfRangeException(nameof(GlobalTargetCellSizeInReferenceChords), "Global target cell size must be positive.");

    public int? MaximumLocalRefinementDepth { get; } = MaximumLocalRefinementDepth is null or >= 0
        ? MaximumLocalRefinementDepth
        : throw new ArgumentOutOfRangeException(nameof(MaximumLocalRefinementDepth), "Maximum local refinement depth must be zero or greater.");

    public IReadOnlyList<MeshDistanceRefinementBand>? BoundaryLayerRefinementBands { get; } = BoundaryLayerRefinementBands is null
        ? null
        : ValidateBands(nameof(BoundaryLayerRefinementBands), BoundaryLayerRefinementBands);

    public IReadOnlyList<MeshDistanceRefinementBand>? WakeRefinementBands { get; } = WakeRefinementBands is null
        ? null
        : ValidateBands(nameof(WakeRefinementBands), WakeRefinementBands);

    public double? WakeSpreadAngleDegrees { get; } = WakeSpreadAngleDegrees is null || WakeSpreadAngleDegrees >= 0.0
        ? WakeSpreadAngleDegrees
        : throw new ArgumentOutOfRangeException(nameof(WakeSpreadAngleDegrees), "Wake spread angle must be zero or greater.");

    public double? WakeAngleOfAttackMinimumDegrees { get; } = WakeAngleOfAttackMinimumDegrees;

    public double? WakeAngleOfAttackMaximumDegrees { get; } = WakeAngleOfAttackMaximumDegrees;

    private static IReadOnlyList<MeshDistanceRefinementBand> ValidateBands(
        string parameterName,
        IReadOnlyList<MeshDistanceRefinementBand> bands)
    {
        if (bands.Count == 0)
        {
            throw new ArgumentException("Refinement-band lists must contain at least one entry when provided.", parameterName);
        }

        return bands
            .OrderBy(band => band.DistanceInReferenceChords)
            .ThenBy(band => band.RefinementLevel)
            .ToArray();
    }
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

public sealed record MeshWakeRecipeEntry(
    string BodyId,
    int InputOrder,
    double OriginX,
    double OriginY,
    double Length,
    double HalfWidth,
    double StreamwiseCellSize,
    double CrossStreamCellSize)
{
    public string BodyId { get; } = string.IsNullOrWhiteSpace(BodyId)
        ? throw new ArgumentException("Body id is required.", nameof(BodyId))
        : BodyId;

    public int InputOrder { get; } = InputOrder >= 0
        ? InputOrder
        : throw new ArgumentOutOfRangeException(nameof(InputOrder), "Input order must be zero or greater.");

    public double Length { get; } = Length > 0.0
        ? Length
        : throw new ArgumentOutOfRangeException(nameof(Length), "Wake length must be positive.");

    public double HalfWidth { get; } = HalfWidth > 0.0
        ? HalfWidth
        : throw new ArgumentOutOfRangeException(nameof(HalfWidth), "Wake half-width must be positive.");

    public double StreamwiseCellSize { get; } = StreamwiseCellSize > 0.0
        ? StreamwiseCellSize
        : throw new ArgumentOutOfRangeException(nameof(StreamwiseCellSize), "Wake streamwise cell size must be positive.");

    public double CrossStreamCellSize { get; } = CrossStreamCellSize > 0.0
        ? CrossStreamCellSize
        : throw new ArgumentOutOfRangeException(nameof(CrossStreamCellSize), "Wake cross-stream cell size must be positive.");
}

public sealed record MeshGapRecipeEntry(
    string BodyId,
    string RelatedBodyId,
    double MinimumClearance,
    double RelaxationFactor,
    double TargetCellSize,
    double TransitionCellSize)
{
    public string BodyId { get; } = string.IsNullOrWhiteSpace(BodyId)
        ? throw new ArgumentException("Body id is required.", nameof(BodyId))
        : BodyId;

    public string RelatedBodyId { get; } = string.IsNullOrWhiteSpace(RelatedBodyId)
        ? throw new ArgumentException("Related body id is required.", nameof(RelatedBodyId))
        : RelatedBodyId;

    public double MinimumClearance { get; } = MinimumClearance > 0.0
        ? MinimumClearance
        : throw new ArgumentOutOfRangeException(nameof(MinimumClearance), "Minimum clearance must be positive.");

    public double RelaxationFactor { get; } = RelaxationFactor > 0.0 && RelaxationFactor <= 1.0
        ? RelaxationFactor
        : throw new ArgumentOutOfRangeException(nameof(RelaxationFactor), "Relaxation factor must be in (0, 1].");

    public double TargetCellSize { get; } = TargetCellSize > 0.0
        ? TargetCellSize
        : throw new ArgumentOutOfRangeException(nameof(TargetCellSize), "Target cell size must be positive.");

    public double TransitionCellSize { get; } = TransitionCellSize > 0.0
        ? TransitionCellSize
        : throw new ArgumentOutOfRangeException(nameof(TransitionCellSize), "Transition cell size must be positive.");
}

public sealed record MeshRefinementRecipe(
    IReadOnlyList<MeshWakeRecipeEntry> WakeRegions,
    IReadOnlyList<MeshGapRecipeEntry> GapRegions,
    string DeterministicSignature)
{
    public static MeshRefinementRecipe Empty { get; } = new([], [], "NONE");

    public IReadOnlyList<MeshWakeRecipeEntry> WakeRegions { get; } = WakeRegions ?? throw new ArgumentNullException(nameof(WakeRegions));

    public IReadOnlyList<MeshGapRecipeEntry> GapRegions { get; } = GapRegions ?? throw new ArgumentNullException(nameof(GapRegions));

    public string DeterministicSignature { get; } = string.IsNullOrWhiteSpace(DeterministicSignature)
        ? throw new ArgumentException("Deterministic signature is required.", nameof(DeterministicSignature))
        : DeterministicSignature;
}

public sealed record MeshReferenceConventions(
    double ReferenceArea,
    double UnitSpan,
    string ChordSource,
    string AreaConvention,
    string AxisConvention)
{
    public double ReferenceArea { get; } = ReferenceArea > 0.0
        ? ReferenceArea
        : throw new ArgumentOutOfRangeException(nameof(ReferenceArea), "Reference area must be positive.");

    public double UnitSpan { get; } = UnitSpan > 0.0
        ? UnitSpan
        : throw new ArgumentOutOfRangeException(nameof(UnitSpan), "Unit span must be positive.");

    public string ChordSource { get; } = string.IsNullOrWhiteSpace(ChordSource)
        ? throw new ArgumentException("Chord source is required.", nameof(ChordSource))
        : ChordSource;

    public string AreaConvention { get; } = string.IsNullOrWhiteSpace(AreaConvention)
        ? throw new ArgumentException("Area convention is required.", nameof(AreaConvention))
        : AreaConvention;

    public string AxisConvention { get; } = string.IsNullOrWhiteSpace(AxisConvention)
        ? throw new ArgumentException("Axis convention is required.", nameof(AxisConvention))
        : AxisConvention;

    public static MeshReferenceConventions FromGeometryReference(GeometryReferenceMetadata referenceMetadata)
    {
        ArgumentNullException.ThrowIfNull(referenceMetadata);

        return new MeshReferenceConventions(
            referenceMetadata.ReferenceArea,
            referenceMetadata.UnitSpan,
            referenceMetadata.ChordSource,
            referenceMetadata.AreaConvention,
            referenceMetadata.AxisConvention);
    }
}

public sealed record MeshRecipeMetadata(
    MeshGenerationPreset Preset,
    MeshWallSpacingAssumption WallSpacing,
    double ReferenceChord,
    bool WarningsIssued,
    string OverrideSummary,
    MeshRefinementRecipe Refinement,
    MeshReferenceConventions ReferenceConventions)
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

    public MeshRefinementRecipe Refinement { get; } = Refinement ?? throw new ArgumentNullException(nameof(Refinement));

    public MeshReferenceConventions ReferenceConventions { get; } = ReferenceConventions ?? throw new ArgumentNullException(nameof(ReferenceConventions));

    public static MeshRecipeMetadata ForAcceptedMesh(
        MeshGenerationPreset preset,
        MeshWallSpacingAssumption wallSpacing,
        double referenceChord,
        bool warningsIssued,
        string overrideSummary,
        MeshRefinementRecipe? refinement = null,
        MeshReferenceConventions? referenceConventions = null)
    {
        return new MeshRecipeMetadata(
            preset,
            wallSpacing,
            referenceChord,
            warningsIssued,
            overrideSummary,
            refinement ?? MeshRefinementRecipe.Empty,
            referenceConventions ?? throw new ArgumentNullException(nameof(referenceConventions), "Reference conventions are required."));
    }
}

public sealed record MeshGenerationRequest(
    SectionGeometry Section,
    MeshGenerationPreset Preset,
    MeshGenerationOverrides? Overrides = null,
    MeshOperatingPointHint? OperatingPointHint = null,
    double? AngleOfAttackDegrees = null)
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
