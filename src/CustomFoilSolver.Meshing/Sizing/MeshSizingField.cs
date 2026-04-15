using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Sizing;

public sealed record MeshSizingIntentOverrides(
    int? TargetSurfacePointsPerBody,
    int? MaximumBackgroundIntervalsPerAxis,
    MeshTopologyKind? TopologyKind,
    double? FirstLayerHeight,
    double? LayerGrowthFactor,
    int? WallLayerCount,
    double? WakeLengthInReferenceChords,
    double? WakeHalfWidthInReferenceChords,
    double? WakeTargetCellSizeInReferenceChords,
    double? FarfieldRadiusInReferenceChords,
    double? UpstreamFarfieldExtentInReferenceChords = null,
    double? DownstreamFarfieldExtentInReferenceChords = null,
    double? LateralFarfieldExtentInReferenceChords = null,
    double? GapTargetCellSize = null,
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
    double? WakeAngleOfAttackMaximumDegrees = null);

public sealed record MeshFarfieldSizingRule(
    double Radius,
    double UpstreamExtent,
    double DownstreamExtent,
    double LateralExtent)
{
    public double Radius { get; } = Radius > 0.0
        ? Radius
        : throw new ArgumentOutOfRangeException(nameof(Radius), "Farfield radius must be positive.");

    public double UpstreamExtent { get; } = UpstreamExtent > 0.0
        ? UpstreamExtent
        : throw new ArgumentOutOfRangeException(nameof(UpstreamExtent), "Upstream extent must be positive.");

    public double DownstreamExtent { get; } = DownstreamExtent > 0.0
        ? DownstreamExtent
        : throw new ArgumentOutOfRangeException(nameof(DownstreamExtent), "Downstream extent must be positive.");

    public double LateralExtent { get; } = LateralExtent > 0.0
        ? LateralExtent
        : throw new ArgumentOutOfRangeException(nameof(LateralExtent), "Lateral extent must be positive.");
}

public sealed record MeshWallTransitionRule(
    int LayerCount,
    double GrowthFactor,
    double TargetThickness,
    double TransitionCellSize)
{
    public int LayerCount { get; } = LayerCount > 0
        ? LayerCount
        : throw new ArgumentOutOfRangeException(nameof(LayerCount), "Layer count must be positive.");

    public double GrowthFactor { get; } = GrowthFactor > 1.0
        ? GrowthFactor
        : throw new ArgumentOutOfRangeException(nameof(GrowthFactor), "Growth factor must be greater than 1.0.");

    public double TargetThickness { get; } = TargetThickness > 0.0
        ? TargetThickness
        : throw new ArgumentOutOfRangeException(nameof(TargetThickness), "Target thickness must be positive.");

    public double TransitionCellSize { get; } = TransitionCellSize > 0.0
        ? TransitionCellSize
        : throw new ArgumentOutOfRangeException(nameof(TransitionCellSize), "Transition cell size must be positive.");
}

public sealed record MeshWakeSizingRule(
    double Length,
    double HalfWidth,
    double StreamwiseCellSize,
    double CrossStreamCellSize)
{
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

public sealed record MeshGapSizingRule(
    double TargetCellSize,
    double RelaxationTriggerClearance)
{
    public double TargetCellSize { get; } = TargetCellSize > 0.0
        ? TargetCellSize
        : throw new ArgumentOutOfRangeException(nameof(TargetCellSize), "Gap target cell size must be positive.");

    public double RelaxationTriggerClearance { get; } = RelaxationTriggerClearance > 0.0
        ? RelaxationTriggerClearance
        : throw new ArgumentOutOfRangeException(nameof(RelaxationTriggerClearance), "Gap relaxation trigger clearance must be positive.");
}

public sealed record MeshSurfaceSizingRule(
    double BandThickness,
    double SurfaceCellSize,
    double GlobalXAxisBandThickness,
    double GlobalYAxisBandThickness,
    double GlobalXAxisCellSize,
    double GlobalYAxisCellSize,
    double BodyIntersectingCellMaximumSizeRatio,
    double LeadingEdgeRadius,
    double LeadingEdgeCellSize,
    double TrailingEdgeRadius,
    double TrailingEdgeCellSize)
{
    public double BandThickness { get; } = BandThickness > 0.0
        ? BandThickness
        : throw new ArgumentOutOfRangeException(nameof(BandThickness), "Surface refinement band thickness must be positive.");

    public double SurfaceCellSize { get; } = SurfaceCellSize > 0.0
        ? SurfaceCellSize
        : throw new ArgumentOutOfRangeException(nameof(SurfaceCellSize), "Surface target cell size must be positive.");

    public double GlobalXAxisBandThickness { get; } = GlobalXAxisBandThickness > 0.0
        ? GlobalXAxisBandThickness
        : throw new ArgumentOutOfRangeException(nameof(GlobalXAxisBandThickness), "Near-body global x-axis band thickness must be positive.");

    public double GlobalYAxisBandThickness { get; } = GlobalYAxisBandThickness > 0.0
        ? GlobalYAxisBandThickness
        : throw new ArgumentOutOfRangeException(nameof(GlobalYAxisBandThickness), "Near-body global y-axis band thickness must be positive.");

    public double GlobalXAxisCellSize { get; } = GlobalXAxisCellSize > 0.0
        ? GlobalXAxisCellSize
        : throw new ArgumentOutOfRangeException(nameof(GlobalXAxisCellSize), "Near-body global x-axis target cell size must be positive.");

    public double GlobalYAxisCellSize { get; } = GlobalYAxisCellSize > 0.0
        ? GlobalYAxisCellSize
        : throw new ArgumentOutOfRangeException(nameof(GlobalYAxisCellSize), "Near-body global y-axis target cell size must be positive.");

    public double BodyIntersectingCellMaximumSizeRatio { get; } = BodyIntersectingCellMaximumSizeRatio > 1.0
        ? BodyIntersectingCellMaximumSizeRatio
        : throw new ArgumentOutOfRangeException(nameof(BodyIntersectingCellMaximumSizeRatio), "Body-intersecting cell maximum size ratio must be greater than 1.0.");

    public double LeadingEdgeRadius { get; } = LeadingEdgeRadius > 0.0
        ? LeadingEdgeRadius
        : throw new ArgumentOutOfRangeException(nameof(LeadingEdgeRadius), "Leading-edge refinement radius must be positive.");

    public double LeadingEdgeCellSize { get; } = LeadingEdgeCellSize > 0.0
        ? LeadingEdgeCellSize
        : throw new ArgumentOutOfRangeException(nameof(LeadingEdgeCellSize), "Leading-edge target cell size must be positive.");

    public double TrailingEdgeRadius { get; } = TrailingEdgeRadius > 0.0
        ? TrailingEdgeRadius
        : throw new ArgumentOutOfRangeException(nameof(TrailingEdgeRadius), "Trailing-edge refinement radius must be positive.");

    public double TrailingEdgeCellSize { get; } = TrailingEdgeCellSize > 0.0
        ? TrailingEdgeCellSize
        : throw new ArgumentOutOfRangeException(nameof(TrailingEdgeCellSize), "Trailing-edge target cell size must be positive.");
}

public sealed record MeshAdaptiveRefinementRule(
    double GlobalTargetCellSize,
    int MaximumLocalRefinementDepth,
    IReadOnlyList<MeshDistanceRefinementBand> BoundaryLayerBands,
    IReadOnlyList<MeshDistanceRefinementBand> WakeBands,
    double WakeSpreadAngleDegrees,
    double WakeAngleOfAttackMinimumDegrees,
    double WakeAngleOfAttackMaximumDegrees)
{
    public double GlobalTargetCellSize { get; } = GlobalTargetCellSize > 0.0
        ? GlobalTargetCellSize
        : throw new ArgumentOutOfRangeException(nameof(GlobalTargetCellSize), "Global target cell size must be positive.");

    public int MaximumLocalRefinementDepth { get; } = MaximumLocalRefinementDepth >= 0
        ? MaximumLocalRefinementDepth
        : throw new ArgumentOutOfRangeException(nameof(MaximumLocalRefinementDepth), "Maximum local refinement depth must be zero or greater.");

    public IReadOnlyList<MeshDistanceRefinementBand> BoundaryLayerBands { get; } = BoundaryLayerBands is { Count: > 0 }
        ? BoundaryLayerBands
        : throw new ArgumentException("Boundary-layer refinement bands are required.", nameof(BoundaryLayerBands));

    public IReadOnlyList<MeshDistanceRefinementBand> WakeBands { get; } = WakeBands is { Count: > 0 }
        ? WakeBands
        : throw new ArgumentException("Wake refinement bands are required.", nameof(WakeBands));

    public double WakeSpreadAngleDegrees { get; } = WakeSpreadAngleDegrees >= 0.0
        ? WakeSpreadAngleDegrees
        : throw new ArgumentOutOfRangeException(nameof(WakeSpreadAngleDegrees), "Wake spread angle must be zero or greater.");
}

public sealed record MeshSizingField(
    MeshGenerationPreset Preset,
    double SectionReferenceChord,
    MeshWallSpacingAssumption WallSpacing,
    int TargetSurfacePointsPerBody,
    int BackgroundIntervalsPerAxis,
    double BaseCellSize,
    MeshWallTransitionRule WallTransition,
    MeshFarfieldSizingRule Farfield,
    MeshWakeSizingRule Wake,
    MeshGapSizingRule Gap,
    MeshSurfaceSizingRule Surface,
    MeshAdaptiveRefinementRule Adaptive,
    MeshSizingIntentOverrides? IntentOverrides,
    MeshRecipeMetadata Recipe,
    string DeterministicSignature)
{
    public MeshGenerationPreset Preset { get; } = Enum.IsDefined(Preset)
        ? Preset
        : throw new ArgumentOutOfRangeException(nameof(Preset), "Mesh preset must be known.");

    public double SectionReferenceChord { get; } = SectionReferenceChord > 0.0
        ? SectionReferenceChord
        : throw new ArgumentOutOfRangeException(nameof(SectionReferenceChord), "Section reference chord must be positive.");

    public MeshWallSpacingAssumption WallSpacing { get; } = WallSpacing ?? throw new ArgumentNullException(nameof(WallSpacing));

    public int TargetSurfacePointsPerBody { get; } = TargetSurfacePointsPerBody > 0
        ? TargetSurfacePointsPerBody
        : throw new ArgumentOutOfRangeException(nameof(TargetSurfacePointsPerBody), "Surface target must be positive.");

    public int BackgroundIntervalsPerAxis { get; } = BackgroundIntervalsPerAxis > 0
        ? BackgroundIntervalsPerAxis
        : throw new ArgumentOutOfRangeException(nameof(BackgroundIntervalsPerAxis), "Background intervals per axis must be positive.");

    public double BaseCellSize { get; } = BaseCellSize > 0.0
        ? BaseCellSize
        : throw new ArgumentOutOfRangeException(nameof(BaseCellSize), "Base cell size must be positive.");

    public MeshWallTransitionRule WallTransition { get; } = WallTransition ?? throw new ArgumentNullException(nameof(WallTransition));

    public MeshFarfieldSizingRule Farfield { get; } = Farfield ?? throw new ArgumentNullException(nameof(Farfield));

    public MeshWakeSizingRule Wake { get; } = Wake ?? throw new ArgumentNullException(nameof(Wake));

    public MeshGapSizingRule Gap { get; } = Gap ?? throw new ArgumentNullException(nameof(Gap));

    public MeshSurfaceSizingRule Surface { get; } = Surface ?? throw new ArgumentNullException(nameof(Surface));

    public MeshAdaptiveRefinementRule Adaptive { get; } = Adaptive ?? throw new ArgumentNullException(nameof(Adaptive));

    public MeshRecipeMetadata Recipe { get; } = Recipe ?? throw new ArgumentNullException(nameof(Recipe));

    public string DeterministicSignature { get; } = string.IsNullOrWhiteSpace(DeterministicSignature)
        ? throw new ArgumentException("Deterministic signature is required.", nameof(DeterministicSignature))
        : DeterministicSignature;

    public static MeshSizingField Compose(
        SectionSurfaceDiscretization surfaces,
        MeshGenerationPreset preset,
        MeshGenerationOverrides? overrides = null,
        MeshOperatingPointHint? operatingPointHint = null)
    {
        ArgumentNullException.ThrowIfNull(surfaces);

        var sectionReferenceChord = surfaces.SectionReferenceChord;
        var wallSpacing = ResolveWallSpacing(sectionReferenceChord, overrides, operatingPointHint);
        var targetSurfacePointsPerBody = overrides?.TargetSurfacePointsPerBody ?? GetDefaultSurfacePointTarget(preset);
        var backgroundIntervalsPerAxis = overrides?.MaximumBackgroundIntervalsPerAxis ?? GetDefaultBackgroundIntervalsPerAxis(preset);
        var layerCount = overrides?.WallLayerCount ?? GetDefaultLayerCount(preset);
        var growthFactor = overrides?.LayerGrowthFactor ?? GetDefaultGrowthFactor(preset);
        var wakeLengthInChords = overrides?.WakeLengthInReferenceChords ?? GetDefaultWakeLengthInChords(preset);
        var wakeHalfWidthInChords = overrides?.WakeHalfWidthInReferenceChords ?? GetWakeHalfWidthInChords(preset);
        var farfieldRadiusInChords = overrides?.FarfieldRadiusInReferenceChords ?? GetDefaultFarfieldRadiusInChords(preset);

        ValidateOverrideEnvelope(
            sectionReferenceChord,
            wallSpacing.FirstLayerHeight,
            layerCount,
            growthFactor,
            farfieldRadiusInChords,
            overrides?.UpstreamFarfieldExtentInReferenceChords,
            overrides?.DownstreamFarfieldExtentInReferenceChords,
            overrides?.LateralFarfieldExtentInReferenceChords);

        var baseCellSize = sectionReferenceChord / (targetSurfacePointsPerBody / GetBaseCellDivisor(preset));
        var wallThickness = ComputeTotalThickness(wallSpacing.FirstLayerHeight, growthFactor, layerCount);
        var wallTransition = new MeshWallTransitionRule(
            layerCount,
            growthFactor,
            wallThickness,
            Math.Max(baseCellSize * 0.7, wallThickness / Math.Max(1.0, layerCount * 0.55)));

        var farfieldRadius = farfieldRadiusInChords * sectionReferenceChord;
        var farfield = CreateFarfieldRule(
            preset,
            sectionReferenceChord,
            farfieldRadius,
            overrides?.UpstreamFarfieldExtentInReferenceChords,
            overrides?.DownstreamFarfieldExtentInReferenceChords,
            overrides?.LateralFarfieldExtentInReferenceChords);
        var wake = new MeshWakeSizingRule(
            wakeLengthInChords * sectionReferenceChord,
            wakeHalfWidthInChords * sectionReferenceChord,
            overrides?.WakeTargetCellSizeInReferenceChords is double explicitWakeTargetCellSize
                ? explicitWakeTargetCellSize * sectionReferenceChord
                : Math.Min(baseCellSize, sectionReferenceChord / GetWakeStreamwiseTarget(preset)),
            overrides?.WakeTargetCellSizeInReferenceChords is double explicitWakeTargetCrossCellSize
                ? explicitWakeTargetCrossCellSize * sectionReferenceChord
                : Math.Min(baseCellSize * 0.9, sectionReferenceChord / GetWakeCrossStreamTarget(preset)));
        var gap = new MeshGapSizingRule(
            overrides?.TargetSurfacePointsPerBody is null
                ? baseCellSize * GetGapTighteningFactor(preset)
                : Math.Min(baseCellSize * GetGapTighteningFactor(preset), sectionReferenceChord / (targetSurfacePointsPerBody * 1.1)),
            Math.Max(wallThickness * 2.0, baseCellSize * 2.5));
        var nearBodyTargetCellSize = overrides?.NearBodyTargetCellSizeInReferenceChords is double explicitNearBodyTarget
            ? explicitNearBodyTarget * sectionReferenceChord
            : Math.Min(
                baseCellSize * GetSurfaceTighteningFactor(preset),
                sectionReferenceChord / (targetSurfacePointsPerBody * GetSurfaceTargetDivisor(preset)));
        var nearBodyBandThickness = overrides?.NearBodyRefinementBandThicknessInReferenceChords is double explicitNearBodyBand
            ? explicitNearBodyBand * sectionReferenceChord
            : Math.Max(
                wallThickness * GetSurfaceBandWallThicknessFactor(preset),
                nearBodyTargetCellSize * GetSurfaceBandCellDepth(preset));
        var globalXAxisBandThickness = overrides?.NearBodyGlobalXAxisBandThicknessInReferenceChords is double explicitGlobalXBand
            ? explicitGlobalXBand * sectionReferenceChord
            : Math.Max(nearBodyBandThickness * 1.35, nearBodyTargetCellSize * 10.0);
        var globalYAxisBandThickness = overrides?.NearBodyGlobalYAxisBandThicknessInReferenceChords is double explicitGlobalYBand
            ? explicitGlobalYBand * sectionReferenceChord
            : Math.Max(nearBodyBandThickness * 1.50, nearBodyTargetCellSize * 10.5);
        var globalXAxisCellSize = overrides?.NearBodyGlobalXAxisTargetCellSizeInReferenceChords is double explicitGlobalXTarget
            ? explicitGlobalXTarget * sectionReferenceChord
            : Math.Min(
                nearBodyTargetCellSize * 0.50,
                sectionReferenceChord / (targetSurfacePointsPerBody * 1.75));
        var globalYAxisCellSize = overrides?.NearBodyGlobalYAxisTargetCellSizeInReferenceChords is double explicitGlobalYTarget
            ? explicitGlobalYTarget * sectionReferenceChord
            : Math.Min(
                nearBodyTargetCellSize * 0.60,
                sectionReferenceChord / (targetSurfacePointsPerBody * 1.35));
        var bodyIntersectingCellMaximumSizeRatio = overrides?.BodyIntersectingCellMaximumSizeRatio ?? 1.85;
        var surface = new MeshSurfaceSizingRule(
            nearBodyBandThickness,
            nearBodyTargetCellSize,
            globalXAxisBandThickness,
            globalYAxisBandThickness,
            globalXAxisCellSize,
            globalYAxisCellSize,
            bodyIntersectingCellMaximumSizeRatio,
            overrides?.LeadingEdgeRefinementRadiusInReferenceChords is double explicitLeadingEdgeRadius
                ? explicitLeadingEdgeRadius * sectionReferenceChord
                : Math.Max(sectionReferenceChord * GetLeadingEdgeRadiusInChords(preset), nearBodyBandThickness * 0.85),
            Math.Min(
                nearBodyTargetCellSize * GetLeadingEdgeTighteningFactor(preset),
                sectionReferenceChord / (targetSurfacePointsPerBody * GetLeadingEdgeTargetDivisor(preset))),
            overrides?.TrailingEdgeRefinementRadiusInReferenceChords is double explicitTrailingEdgeRadius
                ? explicitTrailingEdgeRadius * sectionReferenceChord
                : Math.Max(sectionReferenceChord * GetTrailingEdgeRadiusInChords(preset), nearBodyBandThickness * 0.65),
            Math.Min(
                nearBodyTargetCellSize * GetTrailingEdgeTighteningFactor(preset),
                sectionReferenceChord / (targetSurfacePointsPerBody * GetTrailingEdgeTargetDivisor(preset))));
        var adaptive = CreateAdaptiveRefinementRule(
            preset,
            sectionReferenceChord,
            baseCellSize,
            nearBodyBandThickness,
            wakeLengthInChords,
            wakeHalfWidthInChords,
            overrides);
        var intentOverrides = new MeshSizingIntentOverrides(
            overrides?.TargetSurfacePointsPerBody,
            overrides?.MaximumBackgroundIntervalsPerAxis,
            overrides?.TopologyKind,
            overrides?.FirstLayerHeight,
            overrides?.LayerGrowthFactor,
            overrides?.WallLayerCount,
            overrides?.WakeLengthInReferenceChords,
            overrides?.WakeHalfWidthInReferenceChords,
            overrides?.WakeTargetCellSizeInReferenceChords,
            overrides?.FarfieldRadiusInReferenceChords,
            UpstreamFarfieldExtentInReferenceChords: overrides?.UpstreamFarfieldExtentInReferenceChords,
            DownstreamFarfieldExtentInReferenceChords: overrides?.DownstreamFarfieldExtentInReferenceChords,
            LateralFarfieldExtentInReferenceChords: overrides?.LateralFarfieldExtentInReferenceChords,
            NearBodyRefinementBandThicknessInReferenceChords: overrides?.NearBodyRefinementBandThicknessInReferenceChords,
            NearBodyTargetCellSizeInReferenceChords: overrides?.NearBodyTargetCellSizeInReferenceChords,
            NearBodyGlobalXAxisBandThicknessInReferenceChords: overrides?.NearBodyGlobalXAxisBandThicknessInReferenceChords,
            NearBodyGlobalYAxisBandThicknessInReferenceChords: overrides?.NearBodyGlobalYAxisBandThicknessInReferenceChords,
            NearBodyGlobalXAxisTargetCellSizeInReferenceChords: overrides?.NearBodyGlobalXAxisTargetCellSizeInReferenceChords,
            NearBodyGlobalYAxisTargetCellSizeInReferenceChords: overrides?.NearBodyGlobalYAxisTargetCellSizeInReferenceChords,
            BodyIntersectingCellMaximumSizeRatio: overrides?.BodyIntersectingCellMaximumSizeRatio,
            LeadingEdgeRefinementRadiusInReferenceChords: overrides?.LeadingEdgeRefinementRadiusInReferenceChords,
            TrailingEdgeRefinementRadiusInReferenceChords: overrides?.TrailingEdgeRefinementRadiusInReferenceChords,
            GlobalTargetCellSizeInReferenceChords: overrides?.GlobalTargetCellSizeInReferenceChords,
            MaximumLocalRefinementDepth: overrides?.MaximumLocalRefinementDepth,
            BoundaryLayerRefinementBands: overrides?.BoundaryLayerRefinementBands,
            WakeRefinementBands: overrides?.WakeRefinementBands,
            WakeSpreadAngleDegrees: overrides?.WakeSpreadAngleDegrees,
            WakeAngleOfAttackMinimumDegrees: overrides?.WakeAngleOfAttackMinimumDegrees,
            WakeAngleOfAttackMaximumDegrees: overrides?.WakeAngleOfAttackMaximumDegrees);
        var overrideSummary = BuildOverrideSummary(overrides);
        var recipe = MeshRecipeMetadata.ForAcceptedMesh(
            preset,
            wallSpacing,
            sectionReferenceChord,
            warningsIssued: false,
            overrideSummary,
            referenceConventions: surfaces.ReferenceConventions);

        return new MeshSizingField(
            preset,
            sectionReferenceChord,
            wallSpacing,
            targetSurfacePointsPerBody,
            backgroundIntervalsPerAxis,
            baseCellSize,
            wallTransition,
            farfield,
            wake,
            gap,
            surface,
            adaptive,
            intentOverrides,
            recipe,
            CreateSignature(
                surfaces.DeterministicSignature,
                preset.ToString(),
                targetSurfacePointsPerBody.ToString(CultureInfo.InvariantCulture),
                backgroundIntervalsPerAxis.ToString(CultureInfo.InvariantCulture),
                baseCellSize.ToString("G17", CultureInfo.InvariantCulture),
                wallThickness.ToString("G17", CultureInfo.InvariantCulture),
                farfield.Radius.ToString("G17", CultureInfo.InvariantCulture),
                farfield.UpstreamExtent.ToString("G17", CultureInfo.InvariantCulture),
                farfield.DownstreamExtent.ToString("G17", CultureInfo.InvariantCulture),
                farfield.LateralExtent.ToString("G17", CultureInfo.InvariantCulture),
                wake.Length.ToString("G17", CultureInfo.InvariantCulture),
                gap.TargetCellSize.ToString("G17", CultureInfo.InvariantCulture),
                surface.BandThickness.ToString("G17", CultureInfo.InvariantCulture),
                surface.SurfaceCellSize.ToString("G17", CultureInfo.InvariantCulture),
                surface.GlobalXAxisBandThickness.ToString("G17", CultureInfo.InvariantCulture),
                surface.GlobalYAxisBandThickness.ToString("G17", CultureInfo.InvariantCulture),
                surface.GlobalXAxisCellSize.ToString("G17", CultureInfo.InvariantCulture),
                surface.GlobalYAxisCellSize.ToString("G17", CultureInfo.InvariantCulture),
                surface.BodyIntersectingCellMaximumSizeRatio.ToString("G17", CultureInfo.InvariantCulture),
                surface.LeadingEdgeRadius.ToString("G17", CultureInfo.InvariantCulture),
                surface.LeadingEdgeCellSize.ToString("G17", CultureInfo.InvariantCulture),
                surface.TrailingEdgeRadius.ToString("G17", CultureInfo.InvariantCulture),
                surface.TrailingEdgeCellSize.ToString("G17", CultureInfo.InvariantCulture),
                adaptive.GlobalTargetCellSize.ToString("G17", CultureInfo.InvariantCulture),
                adaptive.MaximumLocalRefinementDepth.ToString(CultureInfo.InvariantCulture),
                string.Join(",", adaptive.BoundaryLayerBands.Select(FormatBand)),
                string.Join(",", adaptive.WakeBands.Select(FormatBand)),
                adaptive.WakeSpreadAngleDegrees.ToString("G17", CultureInfo.InvariantCulture),
                adaptive.WakeAngleOfAttackMinimumDegrees.ToString("G17", CultureInfo.InvariantCulture),
                adaptive.WakeAngleOfAttackMaximumDegrees.ToString("G17", CultureInfo.InvariantCulture),
                overrideSummary));
    }

    internal static MeshWallSpacingAssumption ResolveWallSpacing(
        double sectionReferenceChord,
        MeshGenerationOverrides? overrides,
        MeshOperatingPointHint? operatingPointHint)
    {
        var defaultEnvelope = BoundaryLayerDefaults.ConservativeEnvelope;
        if (operatingPointHint is null)
        {
            return overrides?.FirstLayerHeight is double explicitFirstLayerHeight
                ? new MeshWallSpacingAssumption(
                    defaultEnvelope.AssumptionId,
                    defaultEnvelope.ReferenceReynoldsNumber,
                    defaultEnvelope.TargetWallYPlus,
                    explicitFirstLayerHeight,
                    defaultEnvelope.Notes)
                : defaultEnvelope;
        }

        var estimatedFirstLayerHeight = overrides?.FirstLayerHeight
            ?? Math.Max(
                sectionReferenceChord * 1.0e-6,
                defaultEnvelope.FirstLayerHeight
                * Math.Sqrt(defaultEnvelope.ReferenceReynoldsNumber / operatingPointHint.ReferenceReynoldsNumber)
                * (operatingPointHint.TargetWallYPlus / defaultEnvelope.TargetWallYPlus));

        return new MeshWallSpacingAssumption(
            AssumptionId: "BL_OPERATING_POINT_HINT",
            ReferenceReynoldsNumber: operatingPointHint.ReferenceReynoldsNumber,
            TargetWallYPlus: operatingPointHint.TargetWallYPlus,
            FirstLayerHeight: estimatedFirstLayerHeight,
            Notes: operatingPointHint.Notes ?? "Derived from meshing operating-point hint.");
    }

    internal static double ComputeTotalThickness(double firstLayerHeight, double growthFactor, int layerCount)
    {
        if (layerCount == 1)
        {
            return firstLayerHeight;
        }

        return firstLayerHeight * ((Math.Pow(growthFactor, layerCount) - 1.0) / (growthFactor - 1.0));
    }

    private static MeshFarfieldSizingRule CreateFarfieldRule(
        MeshGenerationPreset preset,
        double sectionReferenceChord,
        double farfieldRadius,
        double? upstreamExtentInChords,
        double? downstreamExtentInChords,
        double? lateralExtentInChords)
    {
        var (upstreamFactor, downstreamFactor, lateralFactor) = preset switch
        {
            MeshGenerationPreset.SolverDefault => (0.45, 0.95, 0.68),
            MeshGenerationPreset.HighLiftGapAware => (0.55, 1.10, 0.78),
            MeshGenerationPreset.ValidationFarfield => (0.90, 1.35, 1.10),
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };

        var upstreamExtent = upstreamExtentInChords is double explicitUpstreamExtent
            ? explicitUpstreamExtent * sectionReferenceChord
            : farfieldRadius * upstreamFactor;
        var downstreamExtent = downstreamExtentInChords is double explicitDownstreamExtent
            ? explicitDownstreamExtent * sectionReferenceChord
            : farfieldRadius * downstreamFactor;
        var lateralExtent = lateralExtentInChords is double explicitLateralExtent
            ? explicitLateralExtent * sectionReferenceChord
            : farfieldRadius * lateralFactor;

        return new MeshFarfieldSizingRule(
            farfieldRadius,
            upstreamExtent,
            downstreamExtent,
            lateralExtent);
    }

    private static void ValidateOverrideEnvelope(
        double sectionReferenceChord,
        double firstLayerHeight,
        int layerCount,
        double growthFactor,
        double farfieldRadiusInChords,
        double? upstreamExtentInChords,
        double? downstreamExtentInChords,
        double? lateralExtentInChords)
    {
        var totalThickness = ComputeTotalThickness(firstLayerHeight, growthFactor, layerCount);
        if (farfieldRadiusInChords < 3.0)
        {
            throw new ArgumentException("Farfield overrides must keep the outer boundary at least 3 reference chords away.", nameof(farfieldRadiusInChords));
        }

        if (upstreamExtentInChords is double explicitUpstreamExtent && explicitUpstreamExtent < 0.1)
        {
            throw new ArgumentException("Upstream farfield extent overrides must keep the inlet at least 0.1 reference chords ahead of the geometry.", nameof(upstreamExtentInChords));
        }

        if (downstreamExtentInChords is double explicitDownstreamExtent && explicitDownstreamExtent < 2.0)
        {
            throw new ArgumentException("Downstream farfield extent overrides must keep the outlet at least 2.0 reference chords behind the geometry.", nameof(downstreamExtentInChords));
        }

        if (lateralExtentInChords is double explicitLateralExtent && explicitLateralExtent < 1.0)
        {
            throw new ArgumentException("Lateral farfield extent overrides must keep the top and bottom boundaries at least 1.0 reference chords from the geometry centerline.", nameof(lateralExtentInChords));
        }

        if (totalThickness >= sectionReferenceChord * 0.12)
        {
            throw new ArgumentException("Wall-transition overrides produce a wall envelope that is too thick for the selected farfield policy.");
        }
    }

    private static MeshAdaptiveRefinementRule CreateAdaptiveRefinementRule(
        MeshGenerationPreset preset,
        double sectionReferenceChord,
        double baseCellSize,
        double nearBodyBandThickness,
        double wakeLengthInChords,
        double wakeHalfWidthInChords,
        MeshGenerationOverrides? overrides)
    {
        var globalTargetCellSize = overrides?.GlobalTargetCellSizeInReferenceChords is double explicitGlobalTarget
            ? explicitGlobalTarget * sectionReferenceChord
            : baseCellSize;
        var maximumLocalRefinementDepth = Math.Clamp(overrides?.MaximumLocalRefinementDepth ?? GetDefaultAdaptiveDepth(preset), 0, 8);
        var boundaryLayerBands = (overrides?.BoundaryLayerRefinementBands is { Count: > 0 } explicitBoundaryBands
                ? explicitBoundaryBands
                : CreateDefaultBoundaryLayerBands(sectionReferenceChord, nearBodyBandThickness, maximumLocalRefinementDepth))
            .Where(band => band.RefinementLevel <= maximumLocalRefinementDepth)
            .DefaultIfEmpty(new MeshDistanceRefinementBand(Math.Max(nearBodyBandThickness / sectionReferenceChord, 0.02), Math.Min(maximumLocalRefinementDepth, 1)))
            .OrderBy(band => band.DistanceInReferenceChords)
            .ThenByDescending(band => band.RefinementLevel)
            .ToArray();
        var wakeBands = (overrides?.WakeRefinementBands is { Count: > 0 } explicitWakeBands
                ? explicitWakeBands
                : CreateDefaultWakeBands(wakeLengthInChords, wakeHalfWidthInChords, maximumLocalRefinementDepth))
            .Where(band => band.RefinementLevel <= maximumLocalRefinementDepth)
            .DefaultIfEmpty(new MeshDistanceRefinementBand(Math.Max(1.0, wakeLengthInChords), Math.Min(maximumLocalRefinementDepth, 1)))
            .OrderBy(band => band.DistanceInReferenceChords)
            .ThenByDescending(band => band.RefinementLevel)
            .ToArray();

        var angleMinimum = overrides?.WakeAngleOfAttackMinimumDegrees ?? 0.0;
        var angleMaximum = overrides?.WakeAngleOfAttackMaximumDegrees ?? angleMinimum;
        if (angleMaximum < angleMinimum)
        {
            (angleMinimum, angleMaximum) = (angleMaximum, angleMinimum);
        }

        return new MeshAdaptiveRefinementRule(
            globalTargetCellSize,
            maximumLocalRefinementDepth,
            boundaryLayerBands,
            wakeBands,
            overrides?.WakeSpreadAngleDegrees ?? 8.0,
            angleMinimum,
            angleMaximum);
    }

    private static IReadOnlyList<MeshDistanceRefinementBand> CreateDefaultBoundaryLayerBands(
        double sectionReferenceChord,
        double nearBodyBandThickness,
        int maximumLocalRefinementDepth)
    {
        var nearBodyBandInChords = Math.Max(nearBodyBandThickness / sectionReferenceChord, 0.02);
        return
        [
            new MeshDistanceRefinementBand(Math.Min(nearBodyBandInChords * 0.30, 0.025), Math.Min(maximumLocalRefinementDepth, 3)),
            new MeshDistanceRefinementBand(Math.Min(nearBodyBandInChords * 0.65, 0.08), Math.Min(maximumLocalRefinementDepth, 2)),
            new MeshDistanceRefinementBand(Math.Max(nearBodyBandInChords, 0.12), Math.Min(maximumLocalRefinementDepth, 1)),
        ];
    }

    private static IReadOnlyList<MeshDistanceRefinementBand> CreateDefaultWakeBands(
        double wakeLengthInChords,
        double wakeHalfWidthInChords,
        int maximumLocalRefinementDepth)
    {
        var nearWakeDistance = Math.Max(Math.Min(0.75, wakeLengthInChords * 0.18), wakeHalfWidthInChords * 0.75);
        var midWakeDistance = Math.Max(Math.Min(2.0, wakeLengthInChords * 0.45), nearWakeDistance + 0.5);
        return
        [
            new MeshDistanceRefinementBand(nearWakeDistance, Math.Min(maximumLocalRefinementDepth, 3)),
            new MeshDistanceRefinementBand(midWakeDistance, Math.Min(maximumLocalRefinementDepth, 2)),
            new MeshDistanceRefinementBand(Math.Max(wakeLengthInChords, midWakeDistance + 0.5), Math.Min(maximumLocalRefinementDepth, 1)),
        ];
    }

    private static int GetDefaultAdaptiveDepth(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 4,
            MeshGenerationPreset.HighLiftGapAware => 4,
            MeshGenerationPreset.ValidationFarfield => 5,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static string FormatBand(MeshDistanceRefinementBand band)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{band.DistanceInReferenceChords:G17}:{band.RefinementLevel}");
    }

    private static string BuildOverrideSummary(MeshGenerationOverrides? overrides)
    {
        if (overrides is null)
        {
            return "Preset only";
        }

        var entries = new List<string>();
        Add(entries, nameof(MeshGenerationOverrides.TargetSurfacePointsPerBody), overrides.TargetSurfacePointsPerBody);
        Add(entries, nameof(MeshGenerationOverrides.MaximumBackgroundIntervalsPerAxis), overrides.MaximumBackgroundIntervalsPerAxis);
        Add(entries, nameof(MeshGenerationOverrides.TopologyKind), overrides.TopologyKind);
        Add(entries, nameof(MeshGenerationOverrides.FirstLayerHeight), overrides.FirstLayerHeight);
        Add(entries, nameof(MeshGenerationOverrides.LayerGrowthFactor), overrides.LayerGrowthFactor);
        Add(entries, nameof(MeshGenerationOverrides.WallLayerCount), overrides.WallLayerCount);
        Add(entries, nameof(MeshGenerationOverrides.WakeLengthInReferenceChords), overrides.WakeLengthInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.WakeHalfWidthInReferenceChords), overrides.WakeHalfWidthInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.WakeTargetCellSizeInReferenceChords), overrides.WakeTargetCellSizeInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.FarfieldRadiusInReferenceChords), overrides.FarfieldRadiusInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.UpstreamFarfieldExtentInReferenceChords), overrides.UpstreamFarfieldExtentInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.DownstreamFarfieldExtentInReferenceChords), overrides.DownstreamFarfieldExtentInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.LateralFarfieldExtentInReferenceChords), overrides.LateralFarfieldExtentInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.NearBodyRefinementBandThicknessInReferenceChords), overrides.NearBodyRefinementBandThicknessInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.NearBodyTargetCellSizeInReferenceChords), overrides.NearBodyTargetCellSizeInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.NearBodyGlobalXAxisBandThicknessInReferenceChords), overrides.NearBodyGlobalXAxisBandThicknessInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.NearBodyGlobalYAxisBandThicknessInReferenceChords), overrides.NearBodyGlobalYAxisBandThicknessInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.NearBodyGlobalXAxisTargetCellSizeInReferenceChords), overrides.NearBodyGlobalXAxisTargetCellSizeInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.NearBodyGlobalYAxisTargetCellSizeInReferenceChords), overrides.NearBodyGlobalYAxisTargetCellSizeInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.BodyIntersectingCellMaximumSizeRatio), overrides.BodyIntersectingCellMaximumSizeRatio);
        Add(entries, nameof(MeshGenerationOverrides.LeadingEdgeRefinementRadiusInReferenceChords), overrides.LeadingEdgeRefinementRadiusInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.TrailingEdgeRefinementRadiusInReferenceChords), overrides.TrailingEdgeRefinementRadiusInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.GlobalTargetCellSizeInReferenceChords), overrides.GlobalTargetCellSizeInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.MaximumLocalRefinementDepth), overrides.MaximumLocalRefinementDepth);
        Add(entries, nameof(MeshGenerationOverrides.WakeSpreadAngleDegrees), overrides.WakeSpreadAngleDegrees);
        Add(entries, nameof(MeshGenerationOverrides.WakeAngleOfAttackMinimumDegrees), overrides.WakeAngleOfAttackMinimumDegrees);
        Add(entries, nameof(MeshGenerationOverrides.WakeAngleOfAttackMaximumDegrees), overrides.WakeAngleOfAttackMaximumDegrees);
        AddBands(entries, nameof(MeshGenerationOverrides.BoundaryLayerRefinementBands), overrides.BoundaryLayerRefinementBands);
        AddBands(entries, nameof(MeshGenerationOverrides.WakeRefinementBands), overrides.WakeRefinementBands);

        return entries.Count == 0
            ? "Preset only"
            : string.Join("; ", entries);
    }

    private static void Add<T>(ICollection<string> entries, string name, T? value)
    {
        if (value is null)
        {
            return;
        }

        entries.Add(string.Create(
            CultureInfo.InvariantCulture,
            $"{name}={value}"));
    }

    private static void AddBands(
        ICollection<string> entries,
        string name,
        IReadOnlyList<MeshDistanceRefinementBand>? bands)
    {
        if (bands is null || bands.Count == 0)
        {
            return;
        }

        entries.Add(string.Create(
            CultureInfo.InvariantCulture,
            $"{name}=[{string.Join(",", bands.Select(FormatBand))}]"));
    }

    private static int GetDefaultSurfacePointTarget(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 300,
            MeshGenerationPreset.HighLiftGapAware => 300,
            MeshGenerationPreset.ValidationFarfield => 300,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static int GetDefaultLayerCount(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 18,
            MeshGenerationPreset.HighLiftGapAware => 22,
            MeshGenerationPreset.ValidationFarfield => 20,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static int GetDefaultBackgroundIntervalsPerAxis(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 96,
            MeshGenerationPreset.HighLiftGapAware => 112,
            MeshGenerationPreset.ValidationFarfield => 128,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetDefaultGrowthFactor(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 1.22,
            MeshGenerationPreset.HighLiftGapAware => 1.18,
            MeshGenerationPreset.ValidationFarfield => 1.20,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetDefaultWakeLengthInChords(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 8.0,
            MeshGenerationPreset.HighLiftGapAware => 12.0,
            MeshGenerationPreset.ValidationFarfield => 20.0,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetDefaultFarfieldRadiusInChords(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 8.0,
            MeshGenerationPreset.HighLiftGapAware => 14.0,
            MeshGenerationPreset.ValidationFarfield => 30.0,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetBaseCellDivisor(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 3.6,
            MeshGenerationPreset.HighLiftGapAware => 4.0,
            MeshGenerationPreset.ValidationFarfield => 4.3,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetWakeHalfWidthInChords(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 0.60,
            MeshGenerationPreset.HighLiftGapAware => 0.75,
            MeshGenerationPreset.ValidationFarfield => 0.70,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetWakeStreamwiseTarget(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 95.0,
            MeshGenerationPreset.HighLiftGapAware => 110.0,
            MeshGenerationPreset.ValidationFarfield => 120.0,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetWakeCrossStreamTarget(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 85.0,
            MeshGenerationPreset.HighLiftGapAware => 100.0,
            MeshGenerationPreset.ValidationFarfield => 105.0,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetGapTighteningFactor(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 0.80,
            MeshGenerationPreset.HighLiftGapAware => 0.55,
            MeshGenerationPreset.ValidationFarfield => 0.70,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetSurfaceTighteningFactor(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 0.72,
            MeshGenerationPreset.HighLiftGapAware => 0.66,
            MeshGenerationPreset.ValidationFarfield => 0.70,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetSurfaceTargetDivisor(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 0.75,
            MeshGenerationPreset.HighLiftGapAware => 0.85,
            MeshGenerationPreset.ValidationFarfield => 0.80,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetSurfaceBandWallThicknessFactor(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 2.5,
            MeshGenerationPreset.HighLiftGapAware => 2.8,
            MeshGenerationPreset.ValidationFarfield => 2.7,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetSurfaceBandCellDepth(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 5.0,
            MeshGenerationPreset.HighLiftGapAware => 6.0,
            MeshGenerationPreset.ValidationFarfield => 5.5,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetLeadingEdgeRadiusInChords(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 0.045,
            MeshGenerationPreset.HighLiftGapAware => 0.055,
            MeshGenerationPreset.ValidationFarfield => 0.050,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetLeadingEdgeTighteningFactor(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 0.56,
            MeshGenerationPreset.HighLiftGapAware => 0.50,
            MeshGenerationPreset.ValidationFarfield => 0.54,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetLeadingEdgeTargetDivisor(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 1.15,
            MeshGenerationPreset.HighLiftGapAware => 1.30,
            MeshGenerationPreset.ValidationFarfield => 1.20,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetTrailingEdgeRadiusInChords(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 0.028,
            MeshGenerationPreset.HighLiftGapAware => 0.035,
            MeshGenerationPreset.ValidationFarfield => 0.032,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetTrailingEdgeTighteningFactor(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 0.68,
            MeshGenerationPreset.HighLiftGapAware => 0.62,
            MeshGenerationPreset.ValidationFarfield => 0.65,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetTrailingEdgeTargetDivisor(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 0.95,
            MeshGenerationPreset.HighLiftGapAware => 1.10,
            MeshGenerationPreset.ValidationFarfield => 1.00,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static string CreateSignature(params string[] parts)
    {
        var payload = string.Join("||", parts);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes);
    }
}
