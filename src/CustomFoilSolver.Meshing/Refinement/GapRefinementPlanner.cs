using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Layers;
using CustomFoilSolver.Meshing.Sizing;

namespace CustomFoilSolver.Meshing.Refinement;

public sealed record GapRefinementRule(
    string BodyId,
    string RelatedBodyId,
    double MinimumClearance,
    double RequestedCombinedThickness,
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

    public double RequestedCombinedThickness { get; } = RequestedCombinedThickness > 0.0
        ? RequestedCombinedThickness
        : throw new ArgumentOutOfRangeException(nameof(RequestedCombinedThickness), "Requested combined thickness must be positive.");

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

public sealed record GapRefinementPlan(
    MeshGenerationPreset Preset,
    IReadOnlyList<GapRefinementRule> Rules,
    string DeterministicSignature)
{
    public MeshGenerationPreset Preset { get; } = Enum.IsDefined(Preset)
        ? Preset
        : throw new ArgumentOutOfRangeException(nameof(Preset), "Mesh preset must be known.");

    public IReadOnlyList<GapRefinementRule> Rules { get; } = Rules ?? throw new ArgumentNullException(nameof(Rules));

    public string DeterministicSignature { get; } = string.IsNullOrWhiteSpace(DeterministicSignature)
        ? throw new ArgumentException("Deterministic signature is required.", nameof(DeterministicSignature))
        : DeterministicSignature;
}

public sealed class GapRefinementPlanner
{
    public static MeshGapRecipeEntry ToRecipeEntry(GapRefinementRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return new MeshGapRecipeEntry(
            rule.BodyId,
            rule.RelatedBodyId,
            rule.MinimumClearance,
            rule.RelaxationFactor,
            rule.TargetCellSize,
            rule.TransitionCellSize);
    }

    public GapRefinementPlan Plan(BoundaryLayerCollarPlan collarPlan, MeshSizingField sizingField)
    {
        ArgumentNullException.ThrowIfNull(collarPlan);
        ArgumentNullException.ThrowIfNull(sizingField);

        var rules = collarPlan.GapProbes
            .OrderBy(probe => probe.BodyId, StringComparer.Ordinal)
            .ThenBy(probe => probe.RelatedBodyId, StringComparer.Ordinal)
            .Select(probe =>
            {
                var triggerRelaxation = probe.MinimumClearance < sizingField.Gap.RelaxationTriggerClearance
                    ? probe.MinimumClearance / sizingField.Gap.RelaxationTriggerClearance
                    : 1.0;
                var targetCellSize = Math.Min(
                    sizingField.Gap.TargetCellSize,
                    probe.MinimumClearance * GetClearanceFraction(sizingField.Preset));

                return new GapRefinementRule(
                    probe.BodyId,
                    probe.RelatedBodyId,
                    probe.MinimumClearance,
                    probe.RequestedCombinedThickness,
                    Math.Min(probe.RelaxationFactor, triggerRelaxation),
                    targetCellSize,
                    Math.Min(sizingField.BaseCellSize, targetCellSize * 1.75));
            })
            .ToArray();

        return new GapRefinementPlan(
            sizingField.Preset,
            rules,
            CreateSignature(rules.Select(Format)));
    }

    private static double GetClearanceFraction(MeshGenerationPreset preset)
    {
        return preset switch
        {
            MeshGenerationPreset.SolverDefault => 0.45,
            MeshGenerationPreset.HighLiftGapAware => 0.35,
            MeshGenerationPreset.ValidationFarfield => 0.40,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };
    }

    private static string Format(GapRefinementRule rule)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{rule.BodyId}:{rule.RelatedBodyId}:{rule.MinimumClearance:G17}:{rule.RequestedCombinedThickness:G17}:{rule.RelaxationFactor:G17}:{rule.TargetCellSize:G17}:{rule.TransitionCellSize:G17}");
    }

    private static string CreateSignature(IEnumerable<string> parts)
    {
        var payload = string.Join("||", parts);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes);
    }
}
