using System.Text.Json;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Geometry.Sections;

namespace CustomFoilSolver.Geometry.Tests.Reference;

public sealed class GeometryRegressionTests
{
    public static IEnumerable<object[]> AcceptedCases()
    {
        return LoadManifest().Cases
            .Where(entry => entry.Expected.Accepted)
            .Select(entry => new object[] { entry });
    }

    public static IEnumerable<object[]> RejectedCases()
    {
        return LoadManifest().Cases
            .Where(entry => !entry.Expected.Accepted)
            .Select(entry => new object[] { entry });
    }

    [Theory]
    [MemberData(nameof(AcceptedCases))]
    public void GeometryRegression_accepts_manifest_cases_with_stable_semantics(RegressionCase entry)
    {
        var result = Import(entry);

        Assert.True(result.Accepted);
        Assert.NotNull(result.Geometry);
        Assert.NotNull(result.ReferenceMetadata);
        Assert.Equal(entry.Expected.ReferenceChord, result.ReferenceMetadata!.ReferenceChord, 6);
        Assert.Equal(entry.Expected.ReferenceArea, result.ReferenceMetadata.ReferenceArea, 6);
        Assert.Equal(entry.Expected.ChordSource, result.ReferenceMetadata.ChordSource);
        Assert.Equal("CanonicalFreestreamPositiveX", result.ReferenceMetadata.AxisConvention);
        Assert.Equal(entry.Expected.NormalizationEventCodes ?? [], result.Diagnostics.Events.Select(evt => evt.Code).OrderBy(code => code));
        Assert.Equal(entry.Expected.NormalizationEventElementIds ?? [], result.Diagnostics.Events.Select(evt => evt.ElementId).OrderBy(id => id));

        var actualIds = result.Geometry!.Elements.Select(element => element.ElementId).ToArray();
        Assert.Equal(entry.Expected.ElementIds ?? [], actualIds);

        foreach (var expectedFeature in entry.Expected.Features ?? [])
        {
            var element = result.Geometry.Elements.Single(candidate => candidate.ElementId == expectedFeature.ElementId);
            var features = GeometryFeatures.FromLoop(element.CanonicalLoop);
            AssertPoint(features.LeadingEdge, expectedFeature.LeadingEdge);
            AssertPoint(features.TrailingEdgeMidpoint, expectedFeature.TrailingEdgeMidpoint);
            Assert.Equal(expectedFeature.Span, features.Span, 6);
        }
    }

    [Theory]
    [MemberData(nameof(RejectedCases))]
    public void GeometryRegression_rejects_manifest_cases_with_stable_diagnostics(RegressionCase entry)
    {
        var result = Import(entry);

        Assert.False(result.Accepted);
        Assert.Null(result.Geometry);
        Assert.Null(result.ReferenceMetadata);
        Assert.Equal(entry.Expected.DiagnosticCodes ?? [], result.Diagnostics.Errors.Select(error => error.Code).OrderBy(code => code));
    }

    private static GeometryImportResult Import(RegressionCase entry)
    {
        var importer = new GeometryImporter(new SeligParser());
        var request = entry.Kind switch
        {
            "single-dat" => new GeometryImportRequest(
                entry.PhysicalReferenceChord,
                [new GeometryElementInput(entry.SingleElementId ?? "main", ReadFixture(entry.Path), entry.SingleElementSourceName)],
                sectionName: entry.SectionName),
            "section-json" => CreateMultiElementRequest(entry),
            _ => throw new InvalidOperationException($"Unsupported regression fixture kind '{entry.Kind}'."),
        };

        return importer.Import(request);
    }

    private static GeometryImportRequest CreateMultiElementRequest(RegressionCase entry)
    {
        var fixture = JsonSerializer.Deserialize<MultiElementFixture>(ReadFixture(entry.Path), JsonOptions())
            ?? throw new InvalidOperationException($"Failed to deserialize regression fixture '{entry.Path}'.");

        return new GeometryImportRequest(
            fixture.PhysicalReferenceChord,
            fixture.Elements.Select(element => new GeometryElementInput(element.ElementId, element.RawText, element.SourceName)).ToArray(),
            sectionName: fixture.SectionName);
    }

    private static RegressionManifest LoadManifest()
    {
        return JsonSerializer.Deserialize<RegressionManifest>(
            ReadFixture(Path.Combine("Geometry", "fixture-manifest.json")),
            JsonOptions()) ?? throw new InvalidOperationException("Failed to load geometry regression manifest.");
    }

    private static JsonSerializerOptions JsonOptions()
    {
        return new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        };
    }

    private static string ReadFixture(string relativePath)
    {
        return File.ReadAllText(Path.Combine(FixtureRoot(), relativePath));
    }

    private static string FixtureRoot()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Fixtures"));
    }

    private static void AssertPoint(SectionPoint actual, RegressionPoint expected)
    {
        Assert.Equal(expected.X, actual.X, 6);
        Assert.Equal(expected.Y, actual.Y, 6);
    }

    private sealed record RegressionManifest(RegressionCase[] Cases);

    public sealed record RegressionCase(
        string Name,
        string Kind,
        string Path,
        string SectionName,
        double PhysicalReferenceChord,
        string? SingleElementId,
        string? SingleElementSourceName,
        RegressionExpectation Expected);

    public sealed record RegressionExpectation(
        bool Accepted,
        string[]? ElementIds,
        string[]? DiagnosticCodes,
        string[]? NormalizationEventCodes,
        string[]? NormalizationEventElementIds,
        double ReferenceChord,
        double ReferenceArea,
        string ChordSource,
        RegressionFeature[]? Features);

    public sealed record RegressionFeature(string ElementId, RegressionPoint LeadingEdge, RegressionPoint TrailingEdgeMidpoint, double Span);

    public sealed record RegressionPoint(double X, double Y);

    private sealed record MultiElementFixture(string SectionName, double PhysicalReferenceChord, FixtureElement[] Elements);

    private sealed record FixtureElement(string ElementId, string SourceName, string RawText);

    private sealed record GeometryFeatures(SectionPoint LeadingEdge, SectionPoint TrailingEdgeMidpoint, double Span)
    {
        public static GeometryFeatures FromLoop(IReadOnlyList<SectionPoint> loop)
        {
            var leadingEdge = loop.MinBy(point => point.X);
            var maxX = loop.Max(point => point.X);
            var trailingPoints = loop
                .Where(point => Math.Abs(point.X - maxX) <= 1.0e-9)
                .ToArray();

            return new GeometryFeatures(
                leadingEdge,
                new SectionPoint(
                    maxX,
                    trailingPoints.Average(point => point.Y)),
                maxX - leadingEdge.X);
        }
    }
}
