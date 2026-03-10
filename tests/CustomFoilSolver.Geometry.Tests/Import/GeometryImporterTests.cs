using System.Text.Json;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Selig;

namespace CustomFoilSolver.Geometry.Tests.Import;

public sealed class GeometryImporterTests
{
    [Fact]
    public void Import_accepts_noisy_single_element_and_scales_to_physical_chord()
    {
        var importer = new GeometryImporter(new SeligParser());
        var rawText = File.ReadAllText(Path.Combine(FixtureRoot(), "Geometry", "Valid", "naca0012-comments.dat"));
        var request = new GeometryImportRequest(
            2.0,
            [new GeometryElementInput("main", rawText, "naca0012-comments.dat")],
            sectionName: "NACA0012");

        var result = importer.Import(request);

        Assert.True(result.Accepted);
        Assert.NotNull(result.Geometry);
        Assert.NotNull(result.ReferenceMetadata);
        Assert.Equal(2.0, result.ReferenceMetadata!.ReferenceChord, 6);
        Assert.Equal(2.0, result.ReferenceMetadata.ReferenceArea, 6);
        Assert.Equal("Default", result.Geometry!.Frame.FrameId);
        Assert.Single(result.Geometry.Elements);
        Assert.Equal("main", result.Geometry.Elements[0].ElementId);
        Assert.Equal("naca0012-comments.dat", result.Geometry.Elements[0].SourceName);
        Assert.Equal(2.0, result.Geometry.Elements[0].CanonicalLoop[0].X, 6);
        Assert.Equal(0.0, result.Geometry.Elements[0].CanonicalLoop[2].X, 6);
        Assert.Contains(result.Diagnostics.Events, evt => evt.Code == "GEOM_NORMALIZE_DUPLICATE_TRAILING_EDGE");
        Assert.Empty(result.Diagnostics.Errors);
    }

    [Fact]
    public void Import_preserves_declared_element_ids_order_and_section_positions()
    {
        var importer = new GeometryImporter(new SeligParser());
        var fixture = LoadFixture();
        var request = new GeometryImportRequest(
            fixture.PhysicalReferenceChord,
            fixture.Elements.Select(element => new GeometryElementInput(element.ElementId, element.RawText, element.SourceName)).ToArray(),
            sectionName: fixture.SectionName);

        var result = importer.Import(request);

        Assert.True(result.Accepted);
        Assert.NotNull(result.Geometry);
        Assert.Collection(
            result.Geometry!.Elements,
            element =>
            {
                Assert.Equal("main", element.ElementId);
                Assert.Equal(0, element.InputOrder);
                Assert.Equal("Main element", element.SourceName);
                Assert.Equal(0.0, element.CanonicalLoop[2].X, 6);
            },
            element =>
            {
                Assert.Equal("flap", element.ElementId);
                Assert.Equal(1, element.InputOrder);
                Assert.Equal("Flap element", element.SourceName);
                Assert.True(element.CanonicalLoop[0].X > 2.5);
            });
        Assert.Equal(2.5, result.ReferenceMetadata!.ReferenceChord, 6);
        Assert.Empty(result.Diagnostics.Errors);
    }

    private static string FixtureRoot()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Fixtures"));
    }

    private static MultiElementFixture LoadFixture()
    {
        var path = Path.Combine(FixtureRoot(), "Geometry", "Valid", "two-element-section.json");
        return JsonSerializer.Deserialize<MultiElementFixture>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        }) ?? throw new InvalidOperationException("Failed to load multi-element fixture.");
    }

    private sealed record MultiElementFixture(string SectionName, double PhysicalReferenceChord, FixtureElement[] Elements);

    private sealed record FixtureElement(string ElementId, string SourceName, string RawText);
}
