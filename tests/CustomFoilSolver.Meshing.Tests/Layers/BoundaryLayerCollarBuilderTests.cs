using System.Text.Json;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Layers;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Tests.Layers;

public sealed class BoundaryLayerCollarBuilderTests
{
    [Fact]
    public void Build_assigns_wall_layer_collars_to_every_body()
    {
        var geometry = ImportAcceptedCase("synthetic-two-element");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.HighLiftGapAware);
        var builder = new BoundaryLayerCollarBuilder();

        var result = builder.Build(surfaces, MeshGenerationPreset.HighLiftGapAware);

        Assert.Collection(
            result.Collars,
            main =>
            {
                Assert.Equal("main", main.BodyId);
                Assert.Equal(0, main.InputOrder);
                Assert.True(main.LayerCount > 0);
                Assert.True(main.TotalThickness > main.FirstLayerHeight);
            },
            flap =>
            {
                Assert.Equal("flap", flap.BodyId);
                Assert.Equal(1, flap.InputOrder);
                Assert.True(flap.LayerCount > 0);
                Assert.True(flap.TotalThickness > flap.FirstLayerHeight);
            });
    }

    [Fact]
    public void Build_measures_narrow_gaps_with_stable_values_and_preserves_relaxation_inputs()
    {
        var geometry = ImportAcceptedCase("synthetic-two-element");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.HighLiftGapAware);
        var builder = new BoundaryLayerCollarBuilder();
        var overrides = new MeshGenerationOverrides(
            FirstLayerHeight: 0.05,
            LayerGrowthFactor: 1.35,
            WallLayerCount: 6);

        var first = builder.Build(surfaces, MeshGenerationPreset.HighLiftGapAware, overrides);
        var second = builder.Build(surfaces, MeshGenerationPreset.HighLiftGapAware, overrides);

        var probe = Assert.Single(first.GapProbes);
        Assert.Equal("main", probe.BodyId);
        Assert.Equal("flap", probe.RelatedBodyId);
        Assert.True(probe.MinimumClearance > 0.0);
        Assert.True(probe.RequestedCombinedThickness > 0.0);
        Assert.True(probe.RelaxationFactor > 0.0);
        Assert.Equal(first.GapProbes, second.GapProbes);
        Assert.Contains(first.Collars, collar => collar.RelaxationMode == BoundaryLayerRelaxationMode.GapCompression);
    }

    private static SectionGeometry ImportAcceptedCase(string caseName)
    {
        var entry = LoadManifest().Cases.Single(candidate => candidate.Name == caseName);
        var importer = new GeometryImporter(new SeligParser());
        var request = entry.Kind switch
        {
            "single-dat" => new GeometryImportRequest(
                entry.PhysicalReferenceChord,
                [new GeometryElementInput(entry.SingleElementId ?? "main", ReadFixture(entry.Path), entry.SingleElementSourceName)],
                sectionName: entry.SectionName),
            "section-json" => CreateMultiElementRequest(entry),
            _ => throw new InvalidOperationException($"Unsupported fixture kind '{entry.Kind}'."),
        };

        var result = importer.Import(request);
        Assert.True(result.Accepted);
        return result.Geometry!;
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
        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "CustomFoilSolver.Geometry.Tests",
            "Fixtures"));
    }

    private sealed record RegressionManifest(RegressionCase[] Cases);

    private sealed record RegressionCase(
        string Name,
        string Kind,
        string Path,
        string SectionName,
        double PhysicalReferenceChord,
        string? SingleElementId,
        string? SingleElementSourceName);

    private sealed record MultiElementFixture(string SectionName, double PhysicalReferenceChord, FixtureElement[] Elements);

    private sealed record FixtureElement(string ElementId, string SourceName, string RawText);
}
