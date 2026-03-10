using Clipper2Lib;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;
using NetTopologySuite.Geometries;

namespace CustomFoilSolver.Meshing.Layers;

public enum BoundaryLayerRelaxationMode
{
    None,
    GapCompression,
}

public sealed record BoundaryLayerCollar(
    string BodyId,
    int InputOrder,
    double FirstLayerHeight,
    double GrowthFactor,
    int LayerCount,
    double RequestedThickness,
    double AppliedThickness,
    double TotalThickness,
    double RelaxationFactor,
    BoundaryLayerRelaxationMode RelaxationMode,
    IReadOnlyList<SectionPoint> SurfaceLoop,
    IReadOnlyList<SectionPoint> Envelope)
{
    public string BodyId { get; } = string.IsNullOrWhiteSpace(BodyId)
        ? throw new ArgumentException("Body id is required.", nameof(BodyId))
        : BodyId;

    public int InputOrder { get; } = InputOrder >= 0
        ? InputOrder
        : throw new ArgumentOutOfRangeException(nameof(InputOrder), "Input order must be zero or greater.");

    public double FirstLayerHeight { get; } = FirstLayerHeight > 0.0
        ? FirstLayerHeight
        : throw new ArgumentOutOfRangeException(nameof(FirstLayerHeight), "First-layer height must be positive.");

    public double GrowthFactor { get; } = GrowthFactor > 1.0
        ? GrowthFactor
        : throw new ArgumentOutOfRangeException(nameof(GrowthFactor), "Growth factor must be greater than 1.0.");

    public int LayerCount { get; } = LayerCount > 0
        ? LayerCount
        : throw new ArgumentOutOfRangeException(nameof(LayerCount), "Layer count must be positive.");

    public double RequestedThickness { get; } = RequestedThickness > 0.0
        ? RequestedThickness
        : throw new ArgumentOutOfRangeException(nameof(RequestedThickness), "Requested thickness must be positive.");

    public double AppliedThickness { get; } = AppliedThickness > 0.0
        ? AppliedThickness
        : throw new ArgumentOutOfRangeException(nameof(AppliedThickness), "Applied thickness must be positive.");

    public double TotalThickness { get; } = TotalThickness > 0.0
        ? TotalThickness
        : throw new ArgumentOutOfRangeException(nameof(TotalThickness), "Total thickness must be positive.");

    public double RelaxationFactor { get; } = RelaxationFactor > 0.0 && RelaxationFactor <= 1.0
        ? RelaxationFactor
        : throw new ArgumentOutOfRangeException(nameof(RelaxationFactor), "Relaxation factor must be in (0, 1].");

    public BoundaryLayerRelaxationMode RelaxationMode { get; } = Enum.IsDefined(RelaxationMode)
        ? RelaxationMode
        : throw new ArgumentOutOfRangeException(nameof(RelaxationMode), "Relaxation mode must be known.");

    public IReadOnlyList<SectionPoint> SurfaceLoop { get; } = SurfaceLoop is { Count: >= 4 }
        ? SurfaceLoop
        : throw new ArgumentException("Surface loop must contain at least four points.", nameof(SurfaceLoop));

    public IReadOnlyList<SectionPoint> Envelope { get; } = Envelope is { Count: >= 3 }
        ? Envelope
        : throw new ArgumentException("Envelope must contain at least three points.", nameof(Envelope));
}

public sealed record BoundaryLayerGapProbe(
    string BodyId,
    string RelatedBodyId,
    double MinimumClearance,
    double RequestedCombinedThickness,
    double RelaxationFactor)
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

    public double RequestedCombinedThickness { get; } = RequestedCombinedThickness > 0.0
        ? RequestedCombinedThickness
        : throw new ArgumentOutOfRangeException(nameof(RequestedCombinedThickness), "Requested combined thickness must be positive.");

    public double RelaxationFactor { get; } = RelaxationFactor > 0.0 && RelaxationFactor <= 1.0
        ? RelaxationFactor
        : throw new ArgumentOutOfRangeException(nameof(RelaxationFactor), "Relaxation factor must be in (0, 1].");
}

public sealed record BoundaryLayerCollarPlan(
    MeshGenerationPreset Preset,
    MeshWallSpacingAssumption WallSpacing,
    IReadOnlyList<BoundaryLayerCollar> Collars,
    IReadOnlyList<BoundaryLayerGapProbe> GapProbes)
{
    public MeshGenerationPreset Preset { get; } = Enum.IsDefined(Preset)
        ? Preset
        : throw new ArgumentOutOfRangeException(nameof(Preset), "Mesh preset must be known.");

    public MeshWallSpacingAssumption WallSpacing { get; } = WallSpacing ?? throw new ArgumentNullException(nameof(WallSpacing));

    public IReadOnlyList<BoundaryLayerCollar> Collars { get; } = Collars is { Count: > 0 }
        ? Collars
        : throw new ArgumentException("At least one collar is required.", nameof(Collars));

    public IReadOnlyList<BoundaryLayerGapProbe> GapProbes { get; } = GapProbes ?? throw new ArgumentNullException(nameof(GapProbes));
}

public sealed class BoundaryLayerCollarBuilder
{
    private static readonly GeometryFactory GeometryFactory = new();

    public BoundaryLayerCollarPlan Build(
        SectionSurfaceDiscretization surfaces,
        MeshGenerationPreset preset,
        MeshGenerationOverrides? overrides = null,
        MeshOperatingPointHint? operatingPointHint = null)
    {
        ArgumentNullException.ThrowIfNull(surfaces);

        var wallSpacing = ResolveWallSpacing(surfaces.SectionReferenceChord, overrides, operatingPointHint);
        var nominalCollars = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .Select(chain => CreateNominalCollar(chain, preset, overrides, wallSpacing))
            .ToArray();

        var minimumRelaxationByBody = nominalCollars.ToDictionary(collar => collar.BodyId, _ => 1.0, StringComparer.Ordinal);
        var gapProbes = MeasureGaps(nominalCollars, minimumRelaxationByBody);

        var finalCollars = nominalCollars
            .Select(collar => ApplyRelaxation(collar, minimumRelaxationByBody[collar.BodyId]))
            .ToArray();

        return new BoundaryLayerCollarPlan(preset, wallSpacing, finalCollars, gapProbes);
    }

    private static MeshWallSpacingAssumption ResolveWallSpacing(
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

    private static BoundaryLayerCollar CreateNominalCollar(
        SectionSurfaceChain chain,
        MeshGenerationPreset preset,
        MeshGenerationOverrides? overrides,
        MeshWallSpacingAssumption wallSpacing)
    {
        var layerCount = overrides?.WallLayerCount ?? GetDefaultLayerCount(preset);
        var growthFactor = overrides?.LayerGrowthFactor ?? GetDefaultGrowthFactor(preset);
        var firstLayerHeight = overrides?.FirstLayerHeight ?? wallSpacing.FirstLayerHeight;
        var requestedThickness = ComputeTotalThickness(firstLayerHeight, growthFactor, layerCount);

        return new BoundaryLayerCollar(
            chain.BodyId,
            chain.InputOrder,
            firstLayerHeight,
            growthFactor,
            layerCount,
            requestedThickness,
            requestedThickness,
            requestedThickness,
            1.0,
            BoundaryLayerRelaxationMode.None,
            chain.Loop,
            BuildEnvelope(chain.Loop, requestedThickness));
    }

    private static IReadOnlyList<BoundaryLayerGapProbe> MeasureGaps(
        IReadOnlyList<BoundaryLayerCollar> collars,
        IDictionary<string, double> minimumRelaxationByBody)
    {
        if (collars.Count < 2)
        {
            return [];
        }

        var polygons = collars.ToDictionary(
            collar => collar.BodyId,
            CreatePolygon,
            StringComparer.Ordinal);
        var probes = new List<BoundaryLayerGapProbe>();

        for (var leftIndex = 0; leftIndex < collars.Count - 1; leftIndex++)
        {
            for (var rightIndex = leftIndex + 1; rightIndex < collars.Count; rightIndex++)
            {
                var left = collars[leftIndex];
                var right = collars[rightIndex];
                var minimumClearance = polygons[left.BodyId].Distance(polygons[right.BodyId]);
                if (minimumClearance <= 0.0)
                {
                    continue;
                }

                var requestedCombinedThickness = left.RequestedThickness + right.RequestedThickness;
                var relaxationFactor = Math.Min(1.0, minimumClearance / requestedCombinedThickness);

                minimumRelaxationByBody[left.BodyId] = Math.Min(minimumRelaxationByBody[left.BodyId], relaxationFactor);
                minimumRelaxationByBody[right.BodyId] = Math.Min(minimumRelaxationByBody[right.BodyId], relaxationFactor);

                probes.Add(new BoundaryLayerGapProbe(
                    left.BodyId,
                    right.BodyId,
                    minimumClearance,
                    requestedCombinedThickness,
                    relaxationFactor));
            }
        }

        return probes
            .OrderBy(probe => probe.BodyId, StringComparer.Ordinal)
            .ThenBy(probe => probe.RelatedBodyId, StringComparer.Ordinal)
            .ToArray();
    }

    private static BoundaryLayerCollar ApplyRelaxation(BoundaryLayerCollar collar, double relaxationFactor)
    {
        var appliedThickness = Math.Max(collar.FirstLayerHeight, collar.RequestedThickness * relaxationFactor);
        return new BoundaryLayerCollar(
            collar.BodyId,
            collar.InputOrder,
            collar.FirstLayerHeight,
            collar.GrowthFactor,
            collar.LayerCount,
            collar.RequestedThickness,
            appliedThickness,
            appliedThickness,
            relaxationFactor,
            relaxationFactor < 0.999999
                ? BoundaryLayerRelaxationMode.GapCompression
                : BoundaryLayerRelaxationMode.None,
            collar.SurfaceLoop,
            BuildEnvelope(collar.SurfaceLoop, appliedThickness));
    }

    private static IReadOnlyList<SectionPoint> BuildEnvelope(IReadOnlyList<SectionPoint> loop, double offsetDistance)
    {
        var path = new PathD(loop.Select(point => new PointD(point.X, point.Y)));
        var inflatedPaths = Clipper.InflatePaths(
            [path],
            offsetDistance,
            JoinType.Round,
            EndType.Polygon);
        var outerLoop = inflatedPaths
            .OrderByDescending(candidate => Math.Abs(Clipper.Area(candidate)))
            .FirstOrDefault();

        if (outerLoop is null || outerLoop.Count < 3)
        {
            throw new InvalidOperationException("Failed to generate a valid boundary-layer envelope.");
        }

        return outerLoop
            .Select(point => new SectionPoint(point.x, point.y))
            .ToArray();
    }

    private static Polygon CreatePolygon(BoundaryLayerCollar collar)
    {
        var coordinates = collar.SurfaceLoop
            .Select(point => new Coordinate(point.X, point.Y))
            .ToList();
        coordinates.Add(new Coordinate(collar.SurfaceLoop[0].X, collar.SurfaceLoop[0].Y));
        return GeometryFactory.CreatePolygon(coordinates.ToArray());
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

    private static double ComputeTotalThickness(double firstLayerHeight, double growthFactor, int layerCount)
    {
        if (layerCount == 1)
        {
            return firstLayerHeight;
        }

        return firstLayerHeight * ((Math.Pow(growthFactor, layerCount) - 1.0) / (growthFactor - 1.0));
    }
}
