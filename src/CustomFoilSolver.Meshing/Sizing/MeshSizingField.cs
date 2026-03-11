using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Sizing;

public sealed record MeshSizingIntentOverrides(
    int? TargetSurfacePointsPerBody,
    double? FirstLayerHeight,
    double? LayerGrowthFactor,
    int? WallLayerCount,
    double? WakeLengthInReferenceChords,
    double? FarfieldRadiusInReferenceChords,
    double? GapTargetCellSize = null);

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

public sealed record MeshSizingField(
    MeshGenerationPreset Preset,
    double SectionReferenceChord,
    MeshWallSpacingAssumption WallSpacing,
    int TargetSurfacePointsPerBody,
    double BaseCellSize,
    MeshWallTransitionRule WallTransition,
    MeshFarfieldSizingRule Farfield,
    MeshWakeSizingRule Wake,
    MeshGapSizingRule Gap,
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

    public double BaseCellSize { get; } = BaseCellSize > 0.0
        ? BaseCellSize
        : throw new ArgumentOutOfRangeException(nameof(BaseCellSize), "Base cell size must be positive.");

    public MeshWallTransitionRule WallTransition { get; } = WallTransition ?? throw new ArgumentNullException(nameof(WallTransition));

    public MeshFarfieldSizingRule Farfield { get; } = Farfield ?? throw new ArgumentNullException(nameof(Farfield));

    public MeshWakeSizingRule Wake { get; } = Wake ?? throw new ArgumentNullException(nameof(Wake));

    public MeshGapSizingRule Gap { get; } = Gap ?? throw new ArgumentNullException(nameof(Gap));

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
        var layerCount = overrides?.WallLayerCount ?? GetDefaultLayerCount(preset);
        var growthFactor = overrides?.LayerGrowthFactor ?? GetDefaultGrowthFactor(preset);
        var wakeLengthInChords = overrides?.WakeLengthInReferenceChords ?? GetDefaultWakeLengthInChords(preset);
        var farfieldRadiusInChords = overrides?.FarfieldRadiusInReferenceChords ?? GetDefaultFarfieldRadiusInChords(preset);

        ValidateOverrideEnvelope(
            sectionReferenceChord,
            wallSpacing.FirstLayerHeight,
            layerCount,
            growthFactor,
            farfieldRadiusInChords);

        var baseCellSize = sectionReferenceChord / (targetSurfacePointsPerBody / GetBaseCellDivisor(preset));
        var wallThickness = ComputeTotalThickness(wallSpacing.FirstLayerHeight, growthFactor, layerCount);
        var wallTransition = new MeshWallTransitionRule(
            layerCount,
            growthFactor,
            wallThickness,
            Math.Max(baseCellSize * 0.7, wallThickness / Math.Max(1.0, layerCount * 0.55)));

        var farfieldRadius = farfieldRadiusInChords * sectionReferenceChord;
        var farfield = CreateFarfieldRule(preset, farfieldRadius);
        var wake = new MeshWakeSizingRule(
            wakeLengthInChords * sectionReferenceChord,
            GetWakeHalfWidthInChords(preset) * sectionReferenceChord,
            Math.Min(baseCellSize, sectionReferenceChord / GetWakeStreamwiseTarget(preset)),
            Math.Min(baseCellSize * 0.9, sectionReferenceChord / GetWakeCrossStreamTarget(preset)));
        var gap = new MeshGapSizingRule(
            overrides?.TargetSurfacePointsPerBody is null
                ? baseCellSize * GetGapTighteningFactor(preset)
                : Math.Min(baseCellSize * GetGapTighteningFactor(preset), sectionReferenceChord / (targetSurfacePointsPerBody * 1.1)),
            Math.Max(wallThickness * 2.0, baseCellSize * 2.5));
        var intentOverrides = new MeshSizingIntentOverrides(
            overrides?.TargetSurfacePointsPerBody,
            overrides?.FirstLayerHeight,
            overrides?.LayerGrowthFactor,
            overrides?.WallLayerCount,
            overrides?.WakeLengthInReferenceChords,
            overrides?.FarfieldRadiusInReferenceChords);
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
            baseCellSize,
            wallTransition,
            farfield,
            wake,
            gap,
            intentOverrides,
            recipe,
            CreateSignature(
                surfaces.DeterministicSignature,
                preset.ToString(),
                targetSurfacePointsPerBody.ToString(CultureInfo.InvariantCulture),
                baseCellSize.ToString("G17", CultureInfo.InvariantCulture),
                wallThickness.ToString("G17", CultureInfo.InvariantCulture),
                farfield.Radius.ToString("G17", CultureInfo.InvariantCulture),
                wake.Length.ToString("G17", CultureInfo.InvariantCulture),
                gap.TargetCellSize.ToString("G17", CultureInfo.InvariantCulture),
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

    private static MeshFarfieldSizingRule CreateFarfieldRule(MeshGenerationPreset preset, double farfieldRadius)
    {
        var (upstreamFactor, downstreamFactor, lateralFactor) = preset switch
        {
            MeshGenerationPreset.SolverDefault => (0.65, 1.10, 0.85),
            MeshGenerationPreset.HighLiftGapAware => (0.70, 1.15, 0.90),
            MeshGenerationPreset.ValidationFarfield => (0.90, 1.35, 1.10),
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };

        return new MeshFarfieldSizingRule(
            farfieldRadius,
            farfieldRadius * upstreamFactor,
            farfieldRadius * downstreamFactor,
            farfieldRadius * lateralFactor);
    }

    private static void ValidateOverrideEnvelope(
        double sectionReferenceChord,
        double firstLayerHeight,
        int layerCount,
        double growthFactor,
        double farfieldRadiusInChords)
    {
        var totalThickness = ComputeTotalThickness(firstLayerHeight, growthFactor, layerCount);
        if (farfieldRadiusInChords < 6.0)
        {
            throw new ArgumentException("Farfield overrides must keep the outer boundary at least 6 reference chords away.", nameof(farfieldRadiusInChords));
        }

        if (totalThickness >= sectionReferenceChord * 0.12)
        {
            throw new ArgumentException("Wall-transition overrides produce a wall envelope that is too thick for the selected farfield policy.");
        }
    }

    private static string BuildOverrideSummary(MeshGenerationOverrides? overrides)
    {
        if (overrides is null)
        {
            return "Preset only";
        }

        var entries = new List<string>();
        Add(entries, nameof(MeshGenerationOverrides.TargetSurfacePointsPerBody), overrides.TargetSurfacePointsPerBody);
        Add(entries, nameof(MeshGenerationOverrides.FirstLayerHeight), overrides.FirstLayerHeight);
        Add(entries, nameof(MeshGenerationOverrides.LayerGrowthFactor), overrides.LayerGrowthFactor);
        Add(entries, nameof(MeshGenerationOverrides.WallLayerCount), overrides.WallLayerCount);
        Add(entries, nameof(MeshGenerationOverrides.WakeLengthInReferenceChords), overrides.WakeLengthInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.FarfieldRadiusInReferenceChords), overrides.FarfieldRadiusInReferenceChords);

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

    private static int GetDefaultSurfacePointTarget(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 220,
            MeshGenerationPreset.HighLiftGapAware => 260,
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
            MeshGenerationPreset.SolverDefault => 14.0,
            MeshGenerationPreset.HighLiftGapAware => 18.0,
            MeshGenerationPreset.ValidationFarfield => 20.0,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static double GetDefaultFarfieldRadiusInChords(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 18.0,
            MeshGenerationPreset.HighLiftGapAware => 24.0,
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

    private static string CreateSignature(params string[] parts)
    {
        var payload = string.Join("||", parts);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes);
    }
}
