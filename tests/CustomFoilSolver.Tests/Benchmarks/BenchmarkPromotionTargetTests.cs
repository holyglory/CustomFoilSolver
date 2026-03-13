using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Meshing.Contracts;

namespace CustomFoilSolver.Tests;

public sealed class BenchmarkPromotionTargetTests
{
    [Fact]
    public void Catalog_loads_one_selected_single_element_and_one_selected_multi_element_target()
    {
        var catalog = new BenchmarkCatalog();

        var targets = catalog.LoadPromotionTargets();

        Assert.Equal(2, targets.Count);

        var single = Assert.Single(targets, candidate => candidate.Role == BenchmarkPromotionRole.SingleElement);
        Assert.Equal("naca0012-tmr-wt", single.DefaultCaseId);
        Assert.Equal(single.DefaultCaseId, single.SelectedCaseId);
        Assert.Null(single.Replacement);

        var multi = Assert.Single(targets, candidate => candidate.Role == BenchmarkPromotionRole.MultiElement);
        Assert.Equal("high-lift-public", multi.DefaultCaseId);
        Assert.Equal(multi.DefaultCaseId, multi.SelectedCaseId);
        Assert.Null(multi.Replacement);
    }

    [Fact]
    public void Promotion_target_rejects_selected_case_that_changes_role_class()
    {
        var target = new BenchmarkPromotionTarget(
            BenchmarkPromotionRole.SingleElement,
            "default-single",
            "selected-multi",
            "Replacement rationale.",
            new BenchmarkPromotionReplacement(
                "default-single",
                "Replacement rationale.",
                "Replacement notes."));

        var exception = Assert.Throws<InvalidOperationException>(() => target.ValidateSelection(
            CreateCase("default-single", BenchmarkSourceKind.WindTunnel),
            BenchmarkPromotionRole.SingleElement,
            CreateCase("selected-multi", BenchmarkSourceKind.WindTunnel),
            BenchmarkPromotionRole.MultiElement));

        Assert.Contains("does not match the declared role", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Promotion_target_rejects_non_public_replacement_case()
    {
        var target = new BenchmarkPromotionTarget(
            BenchmarkPromotionRole.SingleElement,
            "default-single",
            "selected-single",
            "Replacement rationale.",
            new BenchmarkPromotionReplacement(
                "default-single",
                "Replacement rationale.",
                "Replacement notes."));

        var exception = Assert.Throws<InvalidOperationException>(() => target.ValidateSelection(
            CreateCase("default-single", BenchmarkSourceKind.WindTunnel),
            BenchmarkPromotionRole.SingleElement,
            CreateCase("selected-single", BenchmarkSourceKind.XFoil),
            BenchmarkPromotionRole.SingleElement));

        Assert.Contains("wind-tunnel pedigree", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static BenchmarkCaseDefinition CreateCase(string caseId, BenchmarkSourceKind sourceKind)
    {
        return new BenchmarkCaseDefinition(
            caseId,
            "Synthetic target case",
            "synthetic-near-duplicate-single",
            MeshGenerationPreset.ValidationFarfield,
            WorkingMediumPreset.Air,
            TurbulenceModelKind.StandardKOmega,
            "synthetic-reference.json",
            new BenchmarkSource(
                sourceKind,
                $"{caseId}-source",
                "Synthetic source",
                "https://example.invalid/source",
                "Synthetic source notes."),
            new BenchmarkConditionMapping(
                PublishedMachNumber: 0.15,
                PublishedReynoldsNumber: 6_000_000.0,
                RuntimeReferenceChordMeters: 1.0,
                SpeedPolicy: BenchmarkSpeedPolicy.MatchMach,
                ExplicitSpeedMetersPerSecond: null,
                MeshPresetRationale: "Synthetic preset rationale.",
                Notes: "Synthetic conditions."),
            [0.0],
            IterationCap: 12,
            BenchmarkCandidateTuning.Default,
            new BenchmarkGatePolicy(
                BenchmarkGateMode.ReportOnly,
                BenchmarkGateReasonCode.AwaitingSolverFidelity,
                "Synthetic report-only gate."),
            new BenchmarkMetricTolerances(0.1, 0.01, 0.01, 0.1));
    }
}
