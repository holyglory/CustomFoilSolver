using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;

namespace CustomFoilSolver.Geometry.Tests;

public sealed class GeometryContractTests
{
    [Fact]
    public void GeometryImportRequest_requires_positive_reference_chord_and_declared_elements()
    {
        var element = new GeometryElementInput("main", "foil coordinates", "Main element");

        Assert.Throws<ArgumentOutOfRangeException>(() => new GeometryImportRequest(0.0, [element]));
        Assert.Throws<ArgumentException>(() => new GeometryImportRequest(1.25, []));

        var request = new GeometryImportRequest(
            1.25,
            [element],
            GeometryInputFormat.Selig,
            new GeometryFrameHint("BodyAxes", "Preserve caller body axes"),
            "Three-element section");

        Assert.Equal(1.25, request.PhysicalReferenceChord);
        Assert.Single(request.Elements);
        Assert.Equal("main", request.Elements[0].ElementId);
        Assert.Equal("BodyAxes", request.FrameHint?.FrameId);
    }

    [Fact]
    public void GeometryImportResult_reserves_geometry_reference_metadata_and_diagnostics()
    {
        var diagnostics = new GeometryDiagnostics(
            events: [new GeometryDiagnostic("GEOM_NORMALIZE_DUPLICATE_POINT", GeometryDiagnosticSeverity.Info, "Removed duplicate point.", "main")],
            errors: []);

        var referenceMetadata = new GeometryReferenceMetadata(
            1.25,
            1.25,
            1.0,
            "ExplicitPhysicalChord",
            "ReferenceChordTimesUnitSpan",
            "CanonicalFreestreamPositiveX");

        var geometry = new SectionGeometry(
            "Section A",
            new CanonicalSectionFrame("Default", "Leading edge at X=0, chord aligned to +X."),
            [new SectionElement("main", 0, "Main element", [], new GeometryFrameHint("BodyAxes", "Preserve caller body axes"))],
            referenceMetadata,
            diagnostics);

        var result = new GeometryImportResult(true, geometry, referenceMetadata, diagnostics);

        Assert.True(result.Accepted);
        Assert.Same(geometry, result.Geometry);
        Assert.Same(referenceMetadata, result.ReferenceMetadata);
        Assert.Same(diagnostics, result.Diagnostics);
    }

    [Fact]
    public void SectionGeometry_preserves_element_identity_input_order_and_frame_hints()
    {
        var first = new SectionElement("slat", 0, "Slat", [], new GeometryFrameHint("SlatFrame", "User supplied"));
        var second = new SectionElement("main", 1, "Main", [], null);

        var section = new SectionGeometry(
            "HighLift",
            new CanonicalSectionFrame("Default", "Leading edge at X=0, chord aligned to +X."),
            [first, second],
            new GeometryReferenceMetadata(1.0, 1.0, 1.0, "ExplicitPhysicalChord", "ReferenceChordTimesUnitSpan", "CanonicalFreestreamPositiveX"),
            GeometryDiagnostics.Empty);

        Assert.Collection(
            section.Elements,
            element =>
            {
                Assert.Equal("slat", element.ElementId);
                Assert.Equal(0, element.InputOrder);
                Assert.Equal("SlatFrame", element.CallerFrameHint?.FrameId);
            },
            element =>
            {
                Assert.Equal("main", element.ElementId);
                Assert.Equal(1, element.InputOrder);
                Assert.Null(element.CallerFrameHint);
            });
    }
}
