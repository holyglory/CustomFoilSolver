using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Cases.Contracts;

namespace CustomFoilSolver.Tests;

public sealed class BenchmarkCatalogTests
{
    [Fact]
    public void LoadCases_returns_shipped_benchmark_cases_with_explicit_gate_policy_and_conditions()
    {
        var catalog = new BenchmarkCatalog();

        var cases = catalog.LoadCases();

        Assert.True(cases.Count >= 2);

        var singleElementCase = Assert.Single(cases, candidate => candidate.CaseId == "naca0012-tmr-wt");
        Assert.Equal(BenchmarkGateMode.ReportOnly, singleElementCase.GateMode);
        Assert.Equal(BenchmarkGateReasonCode.PublicReferenceDrift, singleElementCase.GatePolicy.ReasonCode);
        Assert.Contains("drift", singleElementCase.GatePolicy.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(BenchmarkSourceKind.WindTunnel, singleElementCase.ReferenceSource.Kind);
        Assert.Equal(0.15, singleElementCase.ConditionMapping.PublishedMachNumber, 12);
        Assert.Equal(6_000_000.0, singleElementCase.ConditionMapping.PublishedReynoldsNumber, 3);
        Assert.Equal(2.0, singleElementCase.ConditionMapping.RuntimeReferenceChordMeters, 12);
        Assert.Equal([0.04, 4.06, 8.09], singleElementCase.AnglesOfAttackDegrees.ToArray());

        var multiElementCase = Assert.Single(cases, candidate => candidate.CaseId == "high-lift-public");
        Assert.Equal(BenchmarkGateMode.ReportOnly, multiElementCase.GateMode);
        Assert.Equal(BenchmarkGateReasonCode.PublicReferenceDrift, multiElementCase.GatePolicy.ReasonCode);
        Assert.Equal(WorkingMediumPreset.Air, multiElementCase.MediumPreset);
        Assert.Equal([8.0, 12.0, 16.0], multiElementCase.AnglesOfAttackDegrees.ToArray());
    }

    [Fact]
    public void LoadPromotionTargets_returns_the_current_selected_single_and_multi_element_pair()
    {
        var catalog = new BenchmarkCatalog();

        var targets = catalog.LoadPromotionTargets();

        Assert.Equal(2, targets.Count);
        Assert.Contains(targets, target => target.Role == BenchmarkPromotionRole.SingleElement && target.SelectedCaseId == "naca0012-tmr-wt");
        Assert.Contains(targets, target => target.Role == BenchmarkPromotionRole.MultiElement && target.SelectedCaseId == "high-lift-public");
    }

    [Fact]
    public void LoadReferenceData_preserves_point_level_source_reference_and_gate_alignment()
    {
        var catalog = new BenchmarkCatalog();
        var benchmarkCase = catalog.GetCase("naca0012-tmr-wt");

        var referenceData = catalog.LoadReferenceData(benchmarkCase);

        Assert.Equal(benchmarkCase.CaseId, referenceData.CaseId);
        Assert.Equal(benchmarkCase.ReferenceSource.Kind, referenceData.SelectedSourceKind);
        Assert.Equal(benchmarkCase.GateMode, referenceData.GateMode);
        Assert.Equal(3, referenceData.Points.Count);
        Assert.All(referenceData.Points, point =>
        {
            Assert.False(string.IsNullOrWhiteSpace(point.SourceReference.SourceId));
            Assert.False(string.IsNullOrWhiteSpace(point.SourceReference.ExtractedFrom));
            Assert.False(string.IsNullOrWhiteSpace(point.SourceReference.ExtractionMethod));
        });
    }

    [Fact]
    public void CreateSingleCaseRequest_builds_normal_host_request_from_embedded_benchmark_and_geometry_fixtures()
    {
        var catalog = new BenchmarkCatalog();

        var singleElementCase = catalog.GetCase("naca0012-tmr-wt");
        var singleRequest = catalog.CreateSingleCaseRequest(singleElementCase, 4.06);
        var singleConditions = singleElementCase.ConditionMapping.Resolve(singleRequest.Medium);

        Assert.Equal(singleElementCase.ConditionMapping.RuntimeReferenceChordMeters, singleRequest.Geometry.PhysicalReferenceChord, 12);
        Assert.Single(singleRequest.Geometry.Elements);
        Assert.Equal(WorkingMediumPreset.Air, singleRequest.Medium.Preset);
        Assert.Equal(singleConditions.SpeedMetersPerSecond, singleRequest.Freestream.SpeedMetersPerSecond, 12);
        Assert.Equal(4.06, singleRequest.Freestream.AngleOfAttackDegrees, 12);
        Assert.Equal(singleElementCase.ModelKind, singleRequest.ModelKind);
        Assert.Equal(singleElementCase.IterationCap, singleRequest.SolverOptions!.IterationCount);

        var multiElementCase = catalog.GetCase("high-lift-public");
        var multiRequest = catalog.CreateSingleCaseRequest(multiElementCase, 12.0);

        Assert.Equal(3, multiRequest.Geometry.Elements.Count);
        Assert.Equal("NASA TMR 2DMEA", multiRequest.Geometry.SectionName);
        Assert.Equal(multiElementCase.ConditionMapping.RuntimeReferenceChordMeters, multiRequest.Geometry.PhysicalReferenceChord, 12);
    }

    [Fact]
    public void Promotion_eligibility_keeps_current_public_reference_cases_report_only_until_ready_evidence_exists()
    {
        var catalog = new BenchmarkCatalog();

        var singleEligibility = catalog.GetPromotionEligibility("naca0012-tmr-wt");
        var multiEligibility = catalog.GetPromotionEligibility("high-lift-public");

        Assert.True(singleEligibility.ConfigurationAccepted);
        Assert.False(singleEligibility.BlockingEligible);
        Assert.Equal(BenchmarkPromotionEligibilityStatus.ReportOnly, singleEligibility.Status);
        Assert.NotNull(singleEligibility.Evidence);
        Assert.Equal(BenchmarkConvergenceVerdict.Inconclusive, singleEligibility.Evidence!.Verdict);

        Assert.True(multiEligibility.ConfigurationAccepted);
        Assert.False(multiEligibility.BlockingEligible);
        Assert.Equal(BenchmarkPromotionEligibilityStatus.ReportOnly, multiEligibility.Status);
        Assert.NotNull(multiEligibility.Evidence);
        Assert.Equal(BenchmarkConvergenceVerdict.Inconclusive, multiEligibility.Evidence!.Verdict);
    }
}
