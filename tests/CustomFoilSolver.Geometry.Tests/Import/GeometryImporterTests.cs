using System.Text.Json;
using CustomFoilSolver.Geometry.Diagnostics;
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
                Assert.Equal(2.083333, element.CanonicalLoop[0].X, 6);
            },
            element =>
            {
                Assert.Equal("flap", element.ElementId);
                Assert.Equal(1, element.InputOrder);
                Assert.Equal("Flap element", element.SourceName);
                Assert.Equal(1.666667, element.CanonicalLoop[2].X, 6);
                Assert.Equal(2.5, element.CanonicalLoop[0].X, 6);
            });
        Assert.Equal(2.5, result.ReferenceMetadata!.ReferenceChord, 6);
        Assert.Empty(result.Diagnostics.Errors);
    }

    [Fact]
    public void Import_rejects_multi_element_section_without_positive_section_chord()
    {
        var importer = new GeometryImporter(new SeligParser());
        var request = new GeometryImportRequest(
            1.0,
            [
                new GeometryElementInput("main", "Main\n0.0 0.0\n0.0 0.5\n0.0 1.0"),
                new GeometryElementInput("flap", "Flap\n0.0 1.5\n0.0 2.0\n0.0 2.5"),
            ],
            sectionName: "degenerate");

        var result = importer.Import(request);

        Assert.False(result.Accepted);
        Assert.Null(result.Geometry);
        Assert.Null(result.ReferenceMetadata);
        var error = Assert.Single(result.Diagnostics.Errors);
        Assert.Equal(GeometryDiagnosticCodes.ReferenceChordMissing, error.Code);
    }

    [Fact]
    public void Import_rejects_self_intersecting_fixture_with_stable_topology_code()
    {
        var importer = new GeometryImporter(new SeligParser());
        var rawText = File.ReadAllText(Path.Combine(FixtureRoot(), "Geometry", "Invalid", "bow-tie.dat"));
        var request = new GeometryImportRequest(
            1.0,
            [new GeometryElementInput("main", rawText, "bow-tie.dat")],
            sectionName: "bow-tie");

        var result = importer.Import(request);

        Assert.False(result.Accepted);
        Assert.Null(result.Geometry);
        Assert.Null(result.ReferenceMetadata);
        var error = Assert.Single(result.Diagnostics.Errors);
        Assert.Equal(GeometryDiagnosticCodes.TopologySelfIntersection, error.Code);
        Assert.Equal("main", error.ElementId);
    }

    [Fact]
    public void Import_rejects_overlapping_elements_and_preserves_declared_ids()
    {
        var importer = new GeometryImporter(new SeligParser());
        var fixture = LoadFixture("overlap-two-element.json");
        var request = CreateRequest(fixture);

        var result = importer.Import(request);

        Assert.False(result.Accepted);
        var error = Assert.Single(result.Diagnostics.Errors);
        Assert.Equal(GeometryDiagnosticCodes.MultiElementOverlap, error.Code);
        Assert.Equal("main", error.ElementId);
        Assert.Equal("flap", error.RelatedElementId);
    }

    [Fact]
    public void Import_rejects_gap_below_tolerance_and_reports_measured_thresholds()
    {
        var importer = new GeometryImporter(new SeligParser());
        var fixture = LoadFixture("gap-below-tolerance.json");
        var request = CreateRequest(fixture);

        var result = importer.Import(request);

        Assert.False(result.Accepted);
        var error = Assert.Single(result.Diagnostics.Errors);
        Assert.Equal(GeometryDiagnosticCodes.MultiGapBelowTolerance, error.Code);
        Assert.Equal("main", error.ElementId);
        Assert.Equal("flap", error.RelatedElementId);
        Assert.NotNull(error.MeasuredValue);
        Assert.NotNull(error.Tolerance);
        Assert.Equal(5.0e-5, error.MeasuredValue!.Value, 10);
        Assert.Equal(1.0e-4, error.Tolerance!.Value, 10);
    }

    private static string FixtureRoot()
    {
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Fixtures"));
    }

    private static GeometryImportRequest CreateRequest(MultiElementFixture fixture)
    {
        return new GeometryImportRequest(
            fixture.PhysicalReferenceChord,
            fixture.Elements.Select(element => new GeometryElementInput(element.ElementId, element.RawText, element.SourceName)).ToArray(),
            sectionName: fixture.SectionName);
    }

    private static MultiElementFixture LoadFixture(string fileName = "two-element-section.json")
    {
        var category = fileName == "two-element-section.json" ? "Valid" : "Invalid";
        var path = Path.Combine(FixtureRoot(), "Geometry", category, fileName);
        return JsonSerializer.Deserialize<MultiElementFixture>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        }) ?? throw new InvalidOperationException("Failed to load multi-element fixture.");
    }

    private sealed record MultiElementFixture(string SectionName, double PhysicalReferenceChord, FixtureElement[] Elements);

    private sealed record FixtureElement(string ElementId, string SourceName, string RawText);
}
