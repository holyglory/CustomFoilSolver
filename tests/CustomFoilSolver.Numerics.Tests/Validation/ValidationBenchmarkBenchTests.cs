using System.Text.Json;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Validation;

public sealed class ValidationBenchmarkBenchTests
{
    [Fact]
    public void Benchmark_manifest_declares_explicit_mapping_and_source_pedigree_for_single_and_multi_element_cases()
    {
        var manifest = ValidationBenchmarkHarness.LoadManifest();

        Assert.True(manifest.Cases.Count >= 2, "Expected at least one single-element and one multi-element benchmark case.");

        foreach (var benchmarkCase in manifest.Cases)
        {
            Assert.False(string.IsNullOrWhiteSpace(benchmarkCase.CaseId));
            Assert.False(string.IsNullOrWhiteSpace(benchmarkCase.GeometryCase));
            Assert.False(string.IsNullOrWhiteSpace(benchmarkCase.ReferenceDataPath));
            Assert.False(string.IsNullOrWhiteSpace(benchmarkCase.ReferenceSource.SourceId));
            Assert.True(benchmarkCase.ConditionMapping.PublishedMachNumber > 0.0);
            Assert.True(benchmarkCase.ConditionMapping.PublishedReynoldsNumber > 0.0);
            Assert.True(benchmarkCase.ConditionMapping.RuntimeReferenceChordMeters > 0.0);
            Assert.NotEmpty(benchmarkCase.AnglesOfAttackDegrees);
        }
    }

    [Fact]
    public void Benchmark_harness_reuses_runtime_outcomes_with_explicit_condition_mapping()
    {
        var manifest = ValidationBenchmarkHarness.LoadManifest();
        var harness = new ValidationBenchmarkHarness();
        var singleElementCase = Assert.Single(manifest.Cases, candidate => candidate.CaseId == "naca0012-tmr-wt");
        var result = harness.RunCase(singleElementCase);

        Assert.Equal(singleElementCase.CaseId, result.BenchmarkCase.CaseId);
        Assert.Equal(singleElementCase.ReferenceSource.Kind, result.ReferenceData.SelectedSourceKind);
        Assert.Equal(singleElementCase.AnglesOfAttackDegrees.Count, result.Points.Count);
        Assert.All(result.Points, point =>
        {
            Assert.Equal(singleElementCase.ConditionMapping.RuntimeReferenceChordMeters, point.Conditions.ReferenceChordMeters, 12);
            Assert.NotNull(point.Outcome.Provenance);
            Assert.NotEmpty(point.Outcome.Evidence.ResidualHistory);
        });
    }

    [Fact]
    public void Benchmark_docs_and_harness_files_are_checked_in()
    {
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "docs", "validation-benchmark-conventions.md")));
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "tests", "CustomFoilSolver.Numerics.Tests", "TestSupport", "ValidationBenchmarkHarness.cs")));
    }

    private static string RepoRoot()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    }
}
