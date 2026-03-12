using CustomFoilSolver.Benchmarks;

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
            Assert.False(string.IsNullOrWhiteSpace(level.Documentation));
        });

        Assert.Equal(["coarse", "medium", "fine", "extra-fine"], study.Levels.Select(level => level.LevelId).ToArray());
        Assert.True(study.Levels[0].RefinementRank < study.Levels[1].RefinementRank);
        Assert.True(study.Levels[1].RefinementRank < study.Levels[2].RefinementRank);
        Assert.True(study.Levels[2].RefinementRank < study.Levels[3].RefinementRank);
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
}
