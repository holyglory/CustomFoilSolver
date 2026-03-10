using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Geometry.Reference;
using CustomFoilSolver.Geometry.Sections;
using System.Text.Json;

namespace CustomFoilSolver.Geometry.Tests.Reference;

public sealed class ReferenceGeometryTests
{
    [Fact]
    public void Build_uses_requested_chord_and_unit_span_for_single_element_reference_geometry()
    {
        var factory = new ReferenceGeometryFactory();
        var elements = new[]
        {
            CreateElement(
                "main",
                0,
                [
                    new SectionPoint(4.0, 0.0),
                    new SectionPoint(2.0, 0.3),
                    new SectionPoint(0.0, 0.0),
                    new SectionPoint(2.0, -0.3),
                ]),
        };

        var metadata = factory.Build(physicalReferenceChord: 3.2, elements);

        Assert.Equal(3.2, metadata.ReferenceChord, 6);
        Assert.Equal(3.2, metadata.ReferenceArea, 6);
        Assert.Equal(1.0, metadata.UnitSpan, 6);
        Assert.Equal("ExplicitPhysicalChord", metadata.ChordSource);
        Assert.Equal("ReferenceChordTimesUnitSpan", metadata.AreaConvention);
        Assert.Equal("CanonicalFreestreamPositiveX", metadata.AxisConvention);
    }

    [Fact]
    public void Build_keeps_section_level_requested_chord_for_multi_element_sections()
    {
        var factory = new ReferenceGeometryFactory();
        var elements = new[]
        {
            CreateElement(
                "main",
                0,
                [
                    new SectionPoint(0.0, 0.0),
                    new SectionPoint(0.8, 0.1),
                    new SectionPoint(1.0, 0.0),
                    new SectionPoint(0.8, -0.1),
                ]),
            CreateElement(
                "flap",
                1,
                [
                    new SectionPoint(1.4, -0.15),
                    new SectionPoint(1.7, -0.05),
                    new SectionPoint(1.95, -0.15),
                    new SectionPoint(1.7, -0.22),
                ]),
        };

        var metadata = factory.Build(physicalReferenceChord: 2.5, elements);

        Assert.Equal(2.5, metadata.ReferenceChord, 6);
        Assert.Equal(2.5, metadata.ReferenceArea, 6);
        Assert.Equal("ExplicitSectionReferenceChord", metadata.ChordSource);
        Assert.Equal("CanonicalFreestreamPositiveX", metadata.AxisConvention);
    }

    [Fact]
    public void Import_attaches_reference_metadata_without_recomputing_multi_element_envelope()
    {
        var importer = new GeometryImporter(new SeligParser());
        var fixture = LoadFixture();
        var request = new GeometryImportRequest(
            fixture.PhysicalReferenceChord,
            fixture.Elements
                .Select(element => new GeometryElementInput(element.ElementId, element.RawText, element.SourceName))
                .ToArray(),
            sectionName: fixture.SectionName);

        var result = importer.Import(request);

        Assert.True(result.Accepted);
        Assert.NotNull(result.Geometry);
        Assert.Equal(2.5, result.ReferenceMetadata!.ReferenceChord, 6);
        Assert.Equal(2.5, result.ReferenceMetadata.ReferenceArea, 6);
        Assert.Equal("ExplicitSectionReferenceChord", result.ReferenceMetadata.ChordSource);
        Assert.Equal("CanonicalFreestreamPositiveX", result.ReferenceMetadata.AxisConvention);
        Assert.Equal(2.5, result.Geometry!.Elements[1].CanonicalLoop.Max(point => point.X), 6);
        Assert.Equal(1.25, result.Geometry.Elements[0].CanonicalLoop.Max(point => point.X), 6);
        Assert.Equal(0.5, result.Geometry.Elements[1].CanonicalLoop.Max(point => point.X) - result.Geometry.Elements[1].CanonicalLoop.Min(point => point.X), 6);
        Assert.Equal(result.ReferenceMetadata, result.Geometry!.ReferenceMetadata);
    }

    private static SectionElement CreateElement(string elementId, int inputOrder, IReadOnlyList<SectionPoint> loop)
    {
        return new SectionElement(elementId, inputOrder, elementId, loop, null);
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
