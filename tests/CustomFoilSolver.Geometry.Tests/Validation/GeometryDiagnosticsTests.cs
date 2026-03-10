using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Validation;

namespace CustomFoilSolver.Geometry.Tests.Validation;

public sealed class GeometryDiagnosticsTests
{
    [Fact]
    public void GeometryDiagnostics_can_report_normalization_events_without_errors()
    {
        var normalizationEvent = new GeometryDiagnostic(
            GeometryDiagnosticCodes.NormalizeDuplicatePoint,
            GeometryDiagnosticSeverity.Info,
            "Removed a duplicate point.",
            "main",
            sourceName: "naca0012.dat",
            sourceLine: 12,
            sourcePointIndex: 11,
            measuredValue: 1.0e-7,
            tolerance: 5.0e-7);

        var diagnostics = GeometryDiagnostics.Create([normalizationEvent], []);

        Assert.False(diagnostics.HasErrors);
        Assert.True(diagnostics.HasEvents);
        Assert.Single(diagnostics.Events);
        Assert.Empty(diagnostics.Errors);
        Assert.Equal("main", diagnostics.Events[0].ElementId);
        Assert.Equal("naca0012.dat", diagnostics.Events[0].SourceName);
    }

    [Fact]
    public void GeometryDiagnosticCodes_expose_stable_family_prefixes()
    {
        Assert.StartsWith("GEOM_PARSE_", GeometryDiagnosticCodes.ParseInvalidCoordinate);
        Assert.StartsWith("GEOM_NORMALIZE_", GeometryDiagnosticCodes.NormalizeDuplicatePoint);
        Assert.StartsWith("GEOM_TOPOLOGY_", GeometryDiagnosticCodes.TopologySelfIntersection);
        Assert.StartsWith("GEOM_REFERENCE_", GeometryDiagnosticCodes.ReferenceAxisAmbiguous);
        Assert.StartsWith("GEOM_MULTI_", GeometryDiagnosticCodes.MultiGapBelowTolerance);
    }

    [Fact]
    public void GeometryDiagnostic_requires_code_message_and_known_severity()
    {
        Assert.Throws<ArgumentException>(() => new GeometryDiagnostic("", GeometryDiagnosticSeverity.Error, "message"));
        Assert.Throws<ArgumentException>(() => new GeometryDiagnostic("GEOM_PARSE_INVALID_COORDINATE", GeometryDiagnosticSeverity.Error, ""));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeometryDiagnostic("GEOM_PARSE_INVALID_COORDINATE", (GeometryDiagnosticSeverity)999, "message"));
    }

    [Fact]
    public void GeometryDiagnostic_captures_measured_values_tolerances_and_related_elements()
    {
        var diagnostic = new GeometryDiagnostic(
            GeometryDiagnosticCodes.MultiGapBelowTolerance,
            GeometryDiagnosticSeverity.Error,
            "Gap is below tolerance.",
            "flap",
            relatedElementId: "main",
            sourceName: "highlift.dat",
            sourceLine: 28,
            sourcePointIndex: 4,
            measuredValue: 2.1e-6,
            tolerance: 1.0e-5);

        Assert.Equal("flap", diagnostic.ElementId);
        Assert.Equal("main", diagnostic.RelatedElementId);
        Assert.Equal("highlift.dat", diagnostic.SourceName);
        Assert.Equal(28, diagnostic.SourceLine);
        Assert.Equal(4, diagnostic.SourcePointIndex);
        Assert.Equal(2.1e-6, diagnostic.MeasuredValue);
        Assert.Equal(1.0e-5, diagnostic.Tolerance);
    }

    [Fact]
    public void GeometryValidationOptions_uses_mixed_absolute_and_relative_tolerances()
    {
        var options = GeometryValidationOptions.Default;

        Assert.Equal(1.0e-6, options.AbsoluteToleranceFloor);
        Assert.Equal(1.0e-5, options.RelativeToleranceScale);
        Assert.Equal(1.0e-4, options.GapAmbiguityScale);
        Assert.Equal(GeometryDiagnosticCodes.MultiGapBelowTolerance, options.GapAmbiguityDiagnosticCode);
    }

    [Theory]
    [InlineData(0.5, 6.0e-6)]
    [InlineData(2.0, 2.0e-5)]
    public void GeometryValidationOptions_scales_cleanup_tolerance_with_section_chord(double referenceChord, double expectedTolerance)
    {
        var options = GeometryValidationOptions.Default;

        var tolerance = options.GetDuplicatePointTolerance(referenceChord);

        Assert.Equal(expectedTolerance, tolerance, 12);
    }

    [Theory]
    [InlineData(0.5, 5.0e-5)]
    [InlineData(2.0, 2.0e-4)]
    public void GeometryValidationOptions_scales_gap_ambiguity_threshold_with_section_chord(double referenceChord, double expectedTolerance)
    {
        var options = GeometryValidationOptions.Default;

        var tolerance = options.GetGapAmbiguityTolerance(referenceChord);

        Assert.Equal(expectedTolerance, tolerance, 12);
    }

    [Fact]
    public void GeometryValidationOptions_requires_positive_threshold_inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeometryValidationOptions(0.0, 1.0e-5, 1.0e-4));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeometryValidationOptions(1.0e-6, 0.0, 1.0e-4));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeometryValidationOptions(1.0e-6, 1.0e-5, 0.0));
    }
}
