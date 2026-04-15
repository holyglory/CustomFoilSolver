using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Meshing.Contracts;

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
        Assert.Equal(BenchmarkGateReasonCode.AwaitingSolverFidelity, singleElementCase.GatePolicy.ReasonCode);
        Assert.Contains("report-only", singleElementCase.GatePolicy.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(BenchmarkSourceKind.WindTunnel, singleElementCase.ReferenceSource.Kind);
        Assert.Equal(0.15, singleElementCase.ConditionMapping.PublishedMachNumber, 12);
        Assert.Equal(6_000_000.0, singleElementCase.ConditionMapping.PublishedReynoldsNumber, 3);
        Assert.Equal(2.0, singleElementCase.ConditionMapping.RuntimeReferenceChordMeters, 12);
        Assert.Equal([0.04, 4.06, 8.09], singleElementCase.AnglesOfAttackDegrees.ToArray());
        Assert.Equal(260, singleElementCase.CandidateTuning.MeshOverrides!.TargetSurfacePointsPerBody);
        Assert.Equal(MeshTopologyKind.CartesianCutCell, singleElementCase.CandidateTuning.MeshOverrides.TopologyKind);
        Assert.Equal(18.0, singleElementCase.CandidateTuning.MeshOverrides.WakeLengthInReferenceChords!.Value, 12);
        Assert.Equal(24.0, singleElementCase.CandidateTuning.MeshOverrides.FarfieldRadiusInReferenceChords!.Value, 12);
        Assert.Equal(6_000_000.0, singleElementCase.CandidateTuning.MeshOperatingPointHint!.ReferenceReynoldsNumber, 3);
        Assert.Equal(1.0, singleElementCase.CandidateTuning.MeshOperatingPointHint.TargetWallYPlus, 12);
        Assert.Equal(4, singleElementCase.CandidateTuning.Solver.WarmStartIterations);
        Assert.Equal(12, singleElementCase.CandidateTuning.Solver.TerminationCriteria!.MinimumIterationsBeforeStall);
        Assert.NotNull(singleElementCase.CandidateTuning.Solver.TerminationCriteria.ConvergedL2MassResidualThreshold);
        Assert.Equal(0.03, singleElementCase.CandidateTuning.Solver.TerminationCriteria.ConvergedL2MassResidualThreshold!.Value, 12);

        var multiElementCase = Assert.Single(cases, candidate => candidate.CaseId == "high-lift-public");
        Assert.Equal(BenchmarkGateMode.Blocking, multiElementCase.GateMode);
        Assert.Equal(BenchmarkGateReasonCode.BlockingCriteriaSatisfied, multiElementCase.GatePolicy.ReasonCode);
        Assert.Contains("blocking", multiElementCase.GatePolicy.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(WorkingMediumPreset.Air, multiElementCase.MediumPreset);
        Assert.Equal([8.0, 12.0, 16.0], multiElementCase.AnglesOfAttackDegrees.ToArray());
        Assert.Equal(300, multiElementCase.CandidateTuning.MeshOverrides!.TargetSurfacePointsPerBody);
        Assert.Equal(9_000_000.0, multiElementCase.CandidateTuning.MeshOperatingPointHint!.ReferenceReynoldsNumber, 3);
        Assert.Equal(12, multiElementCase.CandidateTuning.Solver.TerminationCriteria!.MinimumIterationsBeforeStall);
        Assert.NotNull(multiElementCase.CandidateTuning.Solver.TerminationCriteria.ConvergedL2MassResidualThreshold);
        Assert.Equal(0.06, multiElementCase.CandidateTuning.Solver.TerminationCriteria.ConvergedL2MassResidualThreshold!.Value, 12);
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
        Assert.NotNull(singleRequest.Medium.ThermodynamicState);
        Assert.False(string.IsNullOrWhiteSpace(singleRequest.Medium.PropertyProvenance));
        Assert.Equal(singleConditions.SpeedMetersPerSecond, singleRequest.Freestream.SpeedMetersPerSecond, 12);
        Assert.Equal(4.06, singleRequest.Freestream.AngleOfAttackDegrees, 12);
        Assert.Equal(singleElementCase.ModelKind, singleRequest.ModelKind);
        Assert.Equal(singleElementCase.IterationCap, singleRequest.SolverOptions!.IterationCount);
        Assert.Equal(260, singleRequest.MeshOverrides!.TargetSurfacePointsPerBody);
        Assert.Equal(MeshTopologyKind.CartesianCutCell, singleRequest.MeshOverrides.TopologyKind);
        Assert.Equal(18.0, singleRequest.MeshOverrides.WakeLengthInReferenceChords!.Value, 12);
        Assert.Equal(24.0, singleRequest.MeshOverrides.FarfieldRadiusInReferenceChords!.Value, 12);
        Assert.Equal(6_000_000.0, singleRequest.MeshOperatingPointHint!.ReferenceReynoldsNumber, 3);
        Assert.Equal(0.3, singleRequest.SolverOptions.RelaxationFactor!.Value, 12);
        Assert.Equal(4, singleRequest.SolverOptions.WarmStartIterations);
        Assert.Equal(12, singleRequest.SolverOptions.TerminationCriteria.MinimumIterationsBeforeStall);

        var mergedRequest = catalog.CreateSingleCaseRequest(
            singleElementCase,
            4.06,
            meshPreset: MeshGenerationPreset.ValidationFarfield,
            meshOverrides: new MeshGenerationOverrides(FarfieldRadiusInReferenceChords: 31.0),
            meshOperatingPointHint: null);

        Assert.Equal(MeshGenerationPreset.ValidationFarfield, mergedRequest.MeshPreset);
        Assert.Equal(260, mergedRequest.MeshOverrides!.TargetSurfacePointsPerBody);
        Assert.Equal(MeshTopologyKind.CartesianCutCell, mergedRequest.MeshOverrides.TopologyKind);
        Assert.Equal(18.0, mergedRequest.MeshOverrides.WakeLengthInReferenceChords!.Value, 12);
        Assert.Equal(31.0, mergedRequest.MeshOverrides.FarfieldRadiusInReferenceChords!.Value, 12);
        Assert.Equal(6_000_000.0, mergedRequest.MeshOperatingPointHint!.ReferenceReynoldsNumber, 3);

        var multiElementCase = catalog.GetCase("high-lift-public");
        var multiRequest = catalog.CreateSingleCaseRequest(multiElementCase, 12.0);

        Assert.Equal(3, multiRequest.Geometry.Elements.Count);
        Assert.Equal("NASA TMR 2DMEA", multiRequest.Geometry.SectionName);
        Assert.Equal(multiElementCase.ConditionMapping.RuntimeReferenceChordMeters, multiRequest.Geometry.PhysicalReferenceChord, 12);
        Assert.Equal(300, multiRequest.MeshOverrides!.TargetSurfacePointsPerBody);
        Assert.Equal(0.28, multiRequest.SolverOptions!.RelaxationFactor!.Value, 12);
    }

    [Fact]
    public void CreateSingleCaseRequest_builds_uiuc_validation_case_from_embedded_geometry_fixture()
    {
        var catalog = new BenchmarkCatalog();

        var benchmarkCase = catalog.GetCase("uiuc-clarkyb-re200k");
        var request = catalog.CreateSingleCaseRequest(benchmarkCase, -1.57);

        Assert.NotNull(benchmarkCase.CandidateTuning.MeshOverrides);
        Assert.Equal(260, benchmarkCase.CandidateTuning.MeshOverrides!.TargetSurfacePointsPerBody);
        Assert.Equal(MeshTopologyKind.CartesianCutCell, benchmarkCase.CandidateTuning.MeshOverrides.TopologyKind);
        Assert.Single(request.Geometry.Elements);
        Assert.Equal("Clark Y", request.Geometry.SectionName);
        Assert.Equal("main", request.Geometry.Elements[0].ElementId);
        Assert.Equal("clarky.dat", request.Geometry.Elements[0].SourceName);
        Assert.NotNull(request.MeshOverrides);
        Assert.Equal(260, request.MeshOverrides!.TargetSurfacePointsPerBody);
        Assert.Equal(MeshTopologyKind.CartesianCutCell, request.MeshOverrides.TopologyKind);
        Assert.NotNull(request.MeshOperatingPointHint);
        Assert.Contains("Clark Y", benchmarkCase.DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public void LoadCases_declares_explicit_cut_cell_topology_for_single_element_validation_cases()
    {
        var catalog = new BenchmarkCatalog();

        var singleElementCases = catalog.LoadCases()
            .Where(candidate => candidate.GeometryCase != "nasa-tmr-three-element")
            .ToArray();

        Assert.NotEmpty(singleElementCases);
        Assert.All(
            singleElementCases,
            benchmarkCase => Assert.Equal(
                MeshTopologyKind.CartesianCutCell,
                benchmarkCase.CandidateTuning.MeshOverrides?.TopologyKind));
    }

    [Fact]
    public void Promotion_eligibility_marks_the_selected_blocking_pair_eligible_with_current_ready_evidence()
    {
        var catalog = new BenchmarkCatalog();

        var singleEligibility = catalog.GetPromotionEligibility("naca0012-tmr-wt");
        var multiEligibility = catalog.GetPromotionEligibility("high-lift-public");

        Assert.True(singleEligibility.ConfigurationAccepted);
        Assert.False(singleEligibility.BlockingEligible);
        Assert.Equal(BenchmarkPromotionEligibilityStatus.ReportOnly, singleEligibility.Status);

        Assert.True(multiEligibility.ConfigurationAccepted);
        Assert.True(multiEligibility.BlockingEligible);
        Assert.Equal(BenchmarkPromotionEligibilityStatus.Eligible, multiEligibility.Status);
        Assert.NotNull(multiEligibility.Evidence);
        Assert.Equal(BenchmarkConvergenceVerdict.Ready, multiEligibility.Evidence!.Verdict);
    }
}
