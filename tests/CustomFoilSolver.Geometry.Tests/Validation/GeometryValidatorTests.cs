using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Validation;

namespace CustomFoilSolver.Geometry.Tests.Validation;

public sealed class GeometryValidatorTests
{
    [Fact]
    public void Validate_rejects_self_intersecting_element_without_changing_element_identity()
    {
        var validator = CreateValidator();
        var geometry = CreateSectionGeometry([
            new SectionElement(
                "main",
                0,
                "bow-tie",
                [
                    new SectionPoint(0.0, 0.0),
                    new SectionPoint(1.0, 1.0),
                    new SectionPoint(0.0, 1.0),
                    new SectionPoint(1.0, 0.0),
                ],
                null),
        ]);

        var diagnostics = validator.Validate(geometry);

        var error = Assert.Single(diagnostics.Errors);
        Assert.Equal(GeometryDiagnosticCodes.TopologySelfIntersection, error.Code);
        Assert.Equal("main", error.ElementId);
        Assert.False(diagnostics.HasEvents);
    }

    [Fact]
    public void Validate_rejects_overlapping_elements_and_preserves_declared_order()
    {
        var validator = CreateValidator();
        var geometry = CreateSectionGeometry([
            CreateRectangle("main", 0, 0.0, 0.0, 1.0, 0.2),
            CreateRectangle("flap", 1, 0.8, 0.05, 0.7, 0.2),
        ]);

        var diagnostics = validator.Validate(geometry);

        var error = Assert.Single(diagnostics.Errors);
        Assert.Equal(GeometryDiagnosticCodes.MultiElementOverlap, error.Code);
        Assert.Equal("main", error.ElementId);
        Assert.Equal("flap", error.RelatedElementId);
    }

    [Fact]
    public void Validate_rejects_contained_elements_as_unsafe_multi_body_topology()
    {
        var validator = CreateValidator();
        var geometry = CreateSectionGeometry([
            CreateRectangle("main", 0, 0.0, 0.0, 2.0, 1.0),
            CreateRectangle("flap", 1, 0.5, 0.25, 0.3, 0.2),
        ]);

        var diagnostics = validator.Validate(geometry);

        var error = Assert.Single(diagnostics.Errors);
        Assert.Equal(GeometryDiagnosticCodes.MultiElementContained, error.Code);
        Assert.Equal("main", error.ElementId);
        Assert.Equal("flap", error.RelatedElementId);
    }

    [Fact]
    public void Validate_rejects_gap_below_tolerance_and_reports_measured_value()
    {
        var options = new GeometryValidationOptions(1.0e-6, 1.0e-5, 5.0e-2);
        var validator = new GeometryValidator(new SectionTopologyAnalyzer(options), options);
        var geometry = CreateSectionGeometry([
            CreateRectangle("main", 0, 0.0, 0.0, 1.0, 0.2),
            CreateRectangle("flap", 1, 1.03, 0.0, 0.2, 0.2),
        ], referenceChord: 1.0);

        var diagnostics = validator.Validate(geometry);

        var error = Assert.Single(diagnostics.Errors);
        Assert.Equal(GeometryDiagnosticCodes.MultiGapBelowTolerance, error.Code);
        Assert.Equal("main", error.ElementId);
        Assert.Equal("flap", error.RelatedElementId);
        Assert.NotNull(error.MeasuredValue);
        Assert.NotNull(error.Tolerance);
        Assert.True(error.MeasuredValue < error.Tolerance);
    }

    private static GeometryValidator CreateValidator()
    {
        var options = GeometryValidationOptions.Default;
        return new GeometryValidator(new SectionTopologyAnalyzer(options), options);
    }

    private static SectionGeometry CreateSectionGeometry(IReadOnlyList<SectionElement> elements, double referenceChord = 1.0)
    {
        return new SectionGeometry(
            "Test section",
            new CanonicalSectionFrame("Default", "Test frame"),
            elements,
            new GeometryReferenceMetadata(
                referenceChord,
                referenceChord,
                1.0,
                "ExplicitPhysicalChord",
                "ReferenceChordTimesUnitSpan",
                "CanonicalFreestreamPositiveX"),
            GeometryDiagnostics.Empty);
    }

    private static SectionElement CreateRectangle(string elementId, int inputOrder, double minX, double minY, double width, double height)
    {
        return new SectionElement(
            elementId,
            inputOrder,
            elementId,
            [
                new SectionPoint(minX, minY),
                new SectionPoint(minX + width, minY),
                new SectionPoint(minX + width, minY + height),
                new SectionPoint(minX, minY + height),
            ],
            null);
    }
}
