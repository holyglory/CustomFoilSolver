using System.Text.Json;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Results;

public sealed class SingleRunResultTests
{
    public static IEnumerable<object[]> ManifestCases()
    {
        return LoadManifest().Cases.Select(@case => new object[] { @case });
    }

    [Theory]
    [MemberData(nameof(ManifestCases))]
    public void RunSingle_returns_the_shared_phase4_result_surface(SingleRunOutputCase entry)
    {
        var simulationCase = NumericsTestCaseFactory.CreateFlowManifestCase(entry.FlowCase, out var topology);
        var request = TurbulentRunRequest.Create(
            simulationCase,
            Enum.Parse<TurbulenceModelKind>(entry.ModelKind));
        var solver = new TurbulentFlowSolver();

        var result = solver.RunSingle(
            request,
            topology,
            new TurbulentFlowSolverOptions(IterationCount: entry.Iterations));

        Assert.Equal(Enum.Parse<TurbulenceModelKind>(entry.ModelKind), result.ModelKind);
        Assert.Equal(entry.Expected.ModelId, result.ModelId);
        Assert.Equal(entry.Expected.WarningCodes, result.Warnings.Select(warning => warning.Code).ToArray());
        Assert.Equal(entry.Expected.ReferenceArea, result.ReferenceArea, 9);
        Assert.InRange(result.Lift, entry.Expected.Lift - entry.Expected.ForceTolerance, entry.Expected.Lift + entry.Expected.ForceTolerance);
        Assert.InRange(result.Drag, entry.Expected.Drag - entry.Expected.ForceTolerance, entry.Expected.Drag + entry.Expected.ForceTolerance);
        Assert.InRange(result.Cx, entry.Expected.Cx - entry.Expected.CoefficientTolerance, entry.Expected.Cx + entry.Expected.CoefficientTolerance);
        Assert.InRange(result.Cy, entry.Expected.Cy - entry.Expected.CoefficientTolerance, entry.Expected.Cy + entry.Expected.CoefficientTolerance);
        Assert.Equal(entry.Expected.CpBodyIds, result.CpByBody.Select(series => series.BodyId).ToArray());
        Assert.Equal(entry.Expected.CpSampleCounts, result.CpByBody.Select(series => series.Samples.Count).ToArray());
        Assert.Equal(entry.Expected.CpBodyIds.Length > 0, result.CpByBody.Count > 0);
    }

    [Fact]
    public void RunSingle_preserves_body_order_and_repeatable_cp_series_for_warning_bearing_multi_element_cases()
    {
        var simulationCase = NumericsTestCaseFactory.CreateFlowManifestCase("warning-baseline-multi", out var topology);
        var request = TurbulentRunRequest.Create(simulationCase, TurbulenceModelKind.SstKOmega);
        var solver = new TurbulentFlowSolver();

        var first = solver.RunSingle(request, topology, new TurbulentFlowSolverOptions(IterationCount: 4));
        var second = solver.RunSingle(request, topology, new TurbulentFlowSolverOptions(IterationCount: 4));

        Assert.Equal(["main", "flap"], first.CpByBody.Select(series => series.BodyId).ToArray());
        Assert.NotEmpty(first.Warnings);
        Assert.Equal(first.CpByBody.Count, second.CpByBody.Count);

        for (var bodyIndex = 0; bodyIndex < first.CpByBody.Count; bodyIndex++)
        {
            var firstSeries = first.CpByBody[bodyIndex];
            var secondSeries = second.CpByBody[bodyIndex];
            Assert.Equal(firstSeries.BodyId, secondSeries.BodyId);
            Assert.Equal(firstSeries.Samples.Count, secondSeries.Samples.Count);

            for (var sampleIndex = 0; sampleIndex < firstSeries.Samples.Count; sampleIndex++)
            {
                Assert.Equal(firstSeries.Samples[sampleIndex].X, secondSeries.Samples[sampleIndex].X, 12);
                Assert.Equal(firstSeries.Samples[sampleIndex].Y, secondSeries.Samples[sampleIndex].Y, 12);
                Assert.Equal(firstSeries.Samples[sampleIndex].Cp, secondSeries.Samples[sampleIndex].Cp, 12);
            }
        }
    }

    private static SingleRunOutputManifest LoadManifest()
    {
        return JsonSerializer.Deserialize<SingleRunOutputManifest>(
            File.ReadAllText(Path.Combine(FixtureRoot(), "single-run-output-manifest.json")),
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
            }) ?? throw new InvalidOperationException("Failed to load single-run output manifest.");
    }

    private static string FixtureRoot()
    {
        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "Fixtures",
            "Results"));
    }

    public sealed record SingleRunOutputManifest(SingleRunOutputCase[] Cases);

    public sealed record SingleRunOutputCase(
        string Name,
        string FlowCase,
        string ModelKind,
        int Iterations,
        SingleRunOutputExpectation Expected);

    public sealed record SingleRunOutputExpectation(
        string ModelId,
        string[] WarningCodes,
        double Lift,
        double Drag,
        double Cx,
        double Cy,
        double ReferenceArea,
        double ForceTolerance,
        double CoefficientTolerance,
        string[] CpBodyIds,
        int[] CpSampleCounts);
}
