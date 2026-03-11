using System.Text.Json;

namespace CustomFoilSolver.Numerics.Tests.Validation;

public sealed class ValidationBenchmarkBenchTests
{
    [Fact]
    public void Benchmark_manifest_declares_explicit_mapping_and_source_pedigree_for_single_and_multi_element_cases()
    {
        var manifestPath = Path.Combine(FixtureRoot(), "benchmark-manifest.json");

        Assert.True(File.Exists(manifestPath), $"Expected benchmark manifest at '{manifestPath}'.");

        using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
        var cases = document.RootElement.GetProperty("cases");

        Assert.True(cases.GetArrayLength() >= 2, "Expected at least one single-element and one multi-element benchmark case.");

        foreach (var benchmarkCase in cases.EnumerateArray())
        {
            Assert.False(string.IsNullOrWhiteSpace(benchmarkCase.GetProperty("caseId").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(benchmarkCase.GetProperty("geometryCase").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(benchmarkCase.GetProperty("referenceDataPath").GetString()));

            var source = benchmarkCase.GetProperty("referenceSource");
            Assert.False(string.IsNullOrWhiteSpace(source.GetProperty("kind").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(source.GetProperty("sourceId").GetString()));

            var mapping = benchmarkCase.GetProperty("conditionMapping");
            Assert.True(mapping.GetProperty("publishedMachNumber").GetDouble() > 0.0);
            Assert.True(mapping.GetProperty("publishedReynoldsNumber").GetDouble() > 0.0);
            Assert.True(mapping.GetProperty("runtimeReferenceChordMeters").GetDouble() > 0.0);
            Assert.False(string.IsNullOrWhiteSpace(mapping.GetProperty("speedPolicy").GetString()));
        }
    }

    [Fact]
    public void Benchmark_docs_and_harness_files_are_checked_in()
    {
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "docs", "validation-benchmark-conventions.md")));
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "tests", "CustomFoilSolver.Numerics.Tests", "TestSupport", "ValidationBenchmarkHarness.cs")));
    }

    private static string FixtureRoot()
    {
        return Path.Combine(
            RepoRoot(),
            "tests",
            "CustomFoilSolver.Numerics.Tests",
            "Fixtures",
            "Validation");
    }

    private static string RepoRoot()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
    }
}
