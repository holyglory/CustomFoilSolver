using System.Text.Json;
using CustomFoilSolver.Numerics.Results;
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
            Assert.NotNull(benchmarkCase.CandidateTuning.MeshOperatingPointHint);
            Assert.NotNull(benchmarkCase.CandidateTuning.Solver.TerminationCriteria);
        }
    }

    [Fact]
    public void Benchmark_manifest_declares_explicit_gate_mode_for_every_case()
    {
        using var manifestDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine(
            RepoRoot(),
            "tests",
            "CustomFoilSolver.Numerics.Tests",
            "Fixtures",
            "Validation",
            "benchmark-manifest.json")));

        var cases = manifestDocument.RootElement.GetProperty("cases").EnumerateArray().ToArray();
        Assert.NotEmpty(cases);
        Assert.Contains(
            cases,
            benchmarkCase => string.Equals(
                benchmarkCase.GetProperty("gateMode").GetString(),
                "Blocking",
                StringComparison.Ordinal));

        foreach (var benchmarkCase in cases)
        {
            Assert.False(benchmarkCase.TryGetProperty("gating", out _));

            var gateMode = benchmarkCase.GetProperty("gateMode").GetString();
            Assert.Contains(gateMode, new[] { "Blocking", "ReportOnly" });
            Assert.True(benchmarkCase.TryGetProperty("gateReasonCode", out _));
            Assert.False(string.IsNullOrWhiteSpace(benchmarkCase.GetProperty("gateReason").GetString()));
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
    public void Selected_multi_element_blocking_lane_passes_with_converged_status_and_grouped_body_outputs()
    {
        var manifest = ValidationBenchmarkHarness.LoadManifest();
        var harness = new ValidationBenchmarkHarness();
        var multiElementCase = Assert.Single(manifest.Cases, candidate => candidate.CaseId == "high-lift-public");

        var result = harness.RunCase(multiElementCase);

        Assert.True(result.Passed);
        Assert.Equal(ValidationBenchmarkGateMode.Blocking, result.BenchmarkCase.GateMode);
        Assert.Equal(ValidationBenchmarkGateReasonCode.BlockingCriteriaSatisfied, result.BenchmarkCase.GateReasonCode);
        Assert.All(result.Points, point =>
        {
            Assert.Equal(ValidationComparisonStatus.Passed, point.Status);
            Assert.Equal(SolveTerminalStatus.Converged, point.Outcome.Status);
            Assert.NotNull(point.ComparisonOutputs);
            Assert.Equal(3, point.ComparisonOutputs!.CpByBody.Count);
            Assert.True(point.ComparisonOutputs.Cy > 0.0);
            Assert.True(point.ComparisonOutputs.Cx >= 0.0);
        });
    }

    [Fact]
    public void Benchmark_reference_fixtures_record_traceable_public_source_pedigree()
    {
        foreach (var fixtureName in new[] { "naca0012-tmr-reference.json", "high-lift-reference.json" })
        {
            using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(
                RepoRoot(),
                "tests",
                "CustomFoilSolver.Numerics.Tests",
                "Fixtures",
                "Validation",
                fixtureName)));

            var points = fixture.RootElement.GetProperty("points").EnumerateArray().ToArray();
            Assert.NotEmpty(points);

            foreach (var point in points)
            {
                Assert.False(point.GetProperty("notes").GetString()!.Contains("representative", StringComparison.OrdinalIgnoreCase));

                var sourceReference = point.GetProperty("sourceReference");
                Assert.False(string.IsNullOrWhiteSpace(sourceReference.GetProperty("sourceId").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(sourceReference.GetProperty("citation").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(sourceReference.GetProperty("sourceUrl").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(sourceReference.GetProperty("extractedFrom").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(sourceReference.GetProperty("extractionMethod").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(sourceReference.GetProperty("notes").GetString()));
            }
        }
    }

    [Fact]
    public void Benchmark_docs_define_blocking_gate_and_report_only_semantics()
    {
        var docs = File.ReadAllText(Path.Combine(
            RepoRoot(),
            "docs",
            "validation-benchmark-conventions.md"));

        Assert.Contains("blocking gate", docs, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("report-only", docs, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("gate mode", docs, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("candidate tuning", docs, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("expected-versus-actual", docs, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("latest failure bundle", docs, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("convergence-family fingerprint", docs, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Benchmark_manifest_uses_realistic_metric_specific_tolerances()
    {
        using var manifestDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine(
            RepoRoot(),
            "tests",
            "CustomFoilSolver.Numerics.Tests",
            "Fixtures",
            "Validation",
            "benchmark-manifest.json")));

        foreach (var benchmarkCase in manifestDocument.RootElement.GetProperty("cases").EnumerateArray())
        {
            var tolerances = benchmarkCase.GetProperty("tolerances");
            var liftAbs = tolerances.GetProperty("liftAbs").GetDouble();
            var dragAbs = tolerances.GetProperty("dragAbs").GetDouble();
            var cxAbs = tolerances.GetProperty("cxAbs").GetDouble();
            var cyAbs = tolerances.GetProperty("cyAbs").GetDouble();

            Assert.InRange(liftAbs, 0.0, 0.35);
            Assert.InRange(dragAbs, 0.0, 0.03);
            Assert.InRange(cxAbs, 0.0, 0.08);
            Assert.InRange(cyAbs, 0.0, 0.35);
            Assert.True(liftAbs > dragAbs, "Lift tolerance should remain wider than drag tolerance for the same case.");
            Assert.True(cyAbs > cxAbs, "Cy tolerance should remain wider than Cx tolerance for the same case.");
        }
    }

    [Fact]
    public void Benchmark_docs_and_harness_files_are_checked_in()
    {
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "docs", "validation-benchmark-conventions.md")));
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "tests", "CustomFoilSolver.Numerics.Tests", "TestSupport", "ValidationBenchmarkHarness.cs")));
    }

    [Fact]
    public void Gating_cases_emit_machine_and_human_artifacts_from_the_same_comparison_data()
    {
        var manifest = ValidationBenchmarkHarness.LoadManifest();
        var harness = new ValidationBenchmarkHarness();
        var results = manifest.Cases
            .Select(harness.RunCase)
            .ToArray();
        var outputRoot = Path.Combine(
            Path.GetTempPath(),
            "CustomFoilSolver.ValidationBench",
            Guid.NewGuid().ToString("N"));
        var writer = new ValidationBenchmarkReportWriter(new ValidationBenchmarkPlotWriter());
        var artifacts = results
            .Select(result => writer.WriteCaseArtifacts(result, outputRoot))
            .ToArray();

        Assert.NotEmpty(artifacts);
        Assert.All(artifacts, artifact =>
        {
            var jsonRoot = JsonDocument.Parse(File.ReadAllText(artifact.JsonSummaryPath)).RootElement;
            var markdown = File.ReadAllText(artifact.MarkdownReportPath);
            var csv = File.ReadAllText(artifact.CsvPath);
            var svg = File.ReadAllText(artifact.PairedPolarPlotPath);

            Assert.True(File.Exists(artifact.JsonSummaryPath));
            Assert.True(File.Exists(artifact.MarkdownReportPath));
            Assert.True(File.Exists(artifact.CsvPath));
            Assert.True(File.Exists(artifact.PairedPolarPlotPath));
            Assert.Equal(
                artifact.PointCount,
                jsonRoot.GetProperty("points").GetArrayLength());
            Assert.True(jsonRoot.TryGetProperty("gateMode", out _));
            Assert.True(jsonRoot.TryGetProperty("gateReasonCode", out _));
            Assert.True(jsonRoot.TryGetProperty("gateReason", out _));
            Assert.False(string.IsNullOrWhiteSpace(jsonRoot.GetProperty("referenceSource").GetProperty("sourceId").GetString()));
            Assert.True(jsonRoot.GetProperty("points")[0].TryGetProperty("sourceReference", out _));
            Assert.True(jsonRoot.GetProperty("points")[0].TryGetProperty("metrics", out _));
            Assert.True(jsonRoot.GetProperty("points")[0].GetProperty("metrics").TryGetProperty("lift", out _));
            Assert.Contains("Gate Mode", markdown, StringComparison.Ordinal);
            Assert.Contains("Gate Reason", markdown, StringComparison.Ordinal);
            Assert.Contains("Remaining Margin", markdown, StringComparison.Ordinal);
            Assert.Contains("Expected Status", markdown, StringComparison.Ordinal);
            Assert.Contains(
                jsonRoot.GetProperty("gateMode").GetString()!.Equals("Blocking", StringComparison.Ordinal)
                    ? "blocking"
                    : "report-only",
                markdown,
                StringComparison.OrdinalIgnoreCase);
            Assert.Contains("gateMode", csv, StringComparison.Ordinal);
            Assert.Contains("gateReasonCode", csv, StringComparison.Ordinal);
            Assert.Contains("sourceId", csv, StringComparison.Ordinal);
            Assert.Contains("liftRemainingMargin", csv, StringComparison.Ordinal);
            Assert.Contains("Source:", svg, StringComparison.Ordinal);
            Assert.Contains("Expected -> Actual", svg, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Declared_blocking_cases_must_pass_and_any_remaining_report_only_cases_stay_explicitly_non_blocking()
    {
        var manifest = ValidationBenchmarkHarness.LoadManifest();
        var harness = new ValidationBenchmarkHarness();
        var blockingResults = manifest.Cases
            .Where(candidate => candidate.IsBlockingGate)
            .Select(harness.RunCase)
            .ToArray();
        var reportOnlyResults = manifest.Cases
            .Where(candidate => candidate.IsReportOnly)
            .Select(harness.RunCase)
            .ToArray();

        Assert.NotEmpty(blockingResults);
        Assert.All(blockingResults, result => Assert.True(result.Passed, $"Blocking benchmark case '{result.BenchmarkCase.CaseId}' must pass its declared gate."));
        Assert.All(reportOnlyResults, result => Assert.Equal(ValidationBenchmarkGateMode.ReportOnly, result.BenchmarkCase.GateMode));
    }

    private static string RepoRoot()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    }
}
