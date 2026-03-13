using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Solvers;
using System.Reflection;

namespace CustomFoilSolver.Tests;

public sealed class BenchmarkConvergenceCatalogTests
{
    [Fact]
    public void Catalog_builds_strict_four_level_convergence_study_for_single_element_case()
    {
        var catalog = new BenchmarkCatalog();

        var study = catalog.GetConvergenceStudy("naca0012-tmr-wt");
        var benchmarkCase = catalog.GetCase("naca0012-tmr-wt");

        Assert.Equal("naca0012-tmr-wt", study.CaseId);
        Assert.Same(benchmarkCase, study.BenchmarkCase);
        Assert.Equal(4, study.Levels.Count);
        Assert.Equal(benchmarkCase.AnglesOfAttackDegrees, study.AnglesOfAttackDegrees);
        Assert.All(study.Levels, level =>
        {
            Assert.Equal(study.FamilyFingerprint, level.FamilyFingerprint);
            Assert.Equal(benchmarkCase.MeshPreset, level.MeshPreset);
            Assert.NotNull(level.MeshOverrides);
            Assert.NotNull(level.MeshOperatingPointHint);
            Assert.Equal(benchmarkCase.CandidateTuning.MeshOperatingPointHint!.ReferenceReynoldsNumber, level.MeshOperatingPointHint!.ReferenceReynoldsNumber, 3);
            Assert.Equal(benchmarkCase.CandidateTuning.Solver.WarmStartIterations, level.SolverTuning.WarmStartIterations);
            Assert.Equal(benchmarkCase.CandidateTuning.Solver.TerminationCriteria!.MinimumIterationsBeforeStall, level.SolverTuning.TerminationCriteria!.MinimumIterationsBeforeStall);
            Assert.False(string.IsNullOrWhiteSpace(level.Documentation));
        });

        Assert.Equal(["coarse", "medium", "fine", "extra-fine"], study.Levels.Select(level => level.LevelId).ToArray());
        Assert.True(study.Levels[0].RefinementRank < study.Levels[1].RefinementRank);
        Assert.True(study.Levels[1].RefinementRank < study.Levels[2].RefinementRank);
        Assert.True(study.Levels[2].RefinementRank < study.Levels[3].RefinementRank);
        Assert.Equal(260, study.Levels[1].MeshOverrides!.TargetSurfacePointsPerBody);
        Assert.True(study.Levels[0].MeshOverrides!.TargetSurfacePointsPerBody < study.Levels[3].MeshOverrides!.TargetSurfacePointsPerBody);
    }

    [Fact]
    public void Catalog_builds_same_family_shape_for_multi_element_case()
    {
        var catalog = new BenchmarkCatalog();

        var study = catalog.GetConvergenceStudy("high-lift-public");

        Assert.Equal("high-lift-public", study.CaseId);
        Assert.Equal(4, study.Levels.Count);
        Assert.Equal(study.BenchmarkCase.AnglesOfAttackDegrees, study.AnglesOfAttackDegrees);
        Assert.All(study.Levels, level => Assert.Equal(study.FamilyFingerprint, level.FamilyFingerprint));
        Assert.Equal(
            study.Levels.Select(level => level.MeshOverrides!.FarfieldRadiusInReferenceChords).Distinct().Count(),
            study.Levels.Count);
    }

    [Fact]
    public void Candidate_tuning_changes_case_and_family_fingerprints()
    {
        var createCaseFingerprint = typeof(BenchmarkCatalog).GetMethod(
            "CreateCaseFingerprint",
            BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Expected benchmark case fingerprint helper.");
        var createFamilyFingerprint = typeof(BenchmarkCatalog).GetMethod(
            "CreateFamilyFingerprint",
            BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Expected benchmark family fingerprint helper.");

        var baseline = CreateSyntheticCase(BenchmarkCandidateTuning.Default);
        var tuned = CreateSyntheticCase(new BenchmarkCandidateTuning(
            new MeshGenerationOverrides(TargetSurfacePointsPerBody: 320, WakeLengthInReferenceChords: 18.0),
            new MeshOperatingPointHint(6_000_000.0, 1.0, "Synthetic tuning"),
            new BenchmarkSolverTuning(
                RelaxationFactor: 0.3,
                WarmStartIterations: 4,
                new TurbulentTerminationCriteria(MinimumIterationsBeforeConvergence: 3, MinimumIterationsBeforeStall: 12)),
            "Synthetic candidate tuning."));

        var baselineCaseFingerprint = (string)createCaseFingerprint.Invoke(null, [baseline])!;
        var tunedCaseFingerprint = (string)createCaseFingerprint.Invoke(null, [tuned])!;
        var baselineFamilyFingerprint = (string)createFamilyFingerprint.Invoke(null, [baseline])!;
        var tunedFamilyFingerprint = (string)createFamilyFingerprint.Invoke(null, [tuned])!;

        Assert.NotEqual(baselineCaseFingerprint, tunedCaseFingerprint);
        Assert.NotEqual(baselineFamilyFingerprint, tunedFamilyFingerprint);
    }

    private static BenchmarkCaseDefinition CreateSyntheticCase(BenchmarkCandidateTuning candidateTuning)
    {
        return new BenchmarkCaseDefinition(
            "synthetic-convergence-case",
            "Synthetic Convergence Case",
            "synthetic-near-duplicate-single",
            MeshGenerationPreset.ValidationFarfield,
            WorkingMediumPreset.Air,
            TurbulenceModelKind.StandardKOmega,
            "synthetic-reference.json",
            new BenchmarkSource(
                BenchmarkSourceKind.WindTunnel,
                "synthetic-source",
                "Synthetic source",
                "https://example.invalid/synthetic-source",
                "Synthetic source notes."),
            new BenchmarkConditionMapping(
                PublishedMachNumber: 0.15,
                PublishedReynoldsNumber: 6_000_000.0,
                RuntimeReferenceChordMeters: 1.0,
                SpeedPolicy: BenchmarkSpeedPolicy.MatchMach,
                ExplicitSpeedMetersPerSecond: null,
                MeshPresetRationale: "Synthetic preset rationale.",
                Notes: "Synthetic conditions."),
            [0.0, 4.0],
            IterationCap: 12,
            candidateTuning,
            new BenchmarkGatePolicy(
                BenchmarkGateMode.ReportOnly,
                BenchmarkGateReasonCode.AwaitingSolverFidelity,
                "Synthetic report-only gate."),
            new BenchmarkMetricTolerances(0.1, 0.01, 0.01, 0.1));
    }
}
