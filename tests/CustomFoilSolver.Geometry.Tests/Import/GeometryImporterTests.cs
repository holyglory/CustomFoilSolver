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
    public void Import_removes_near_duplicate_consecutive_points_using_duplicate_tolerance()
    {
        var importer = new GeometryImporter(new SeligParser());
        var request = new GeometryImportRequest(
            2.0,
            [
                new GeometryElementInput(
                    "main",
                    "Near duplicate\n1.000000 0.000000\n0.500000 0.052000\n0.500001 0.052000\n0.000000 0.000000\n0.500000 -0.052000\n1.000000 0.000000",
                    "near-duplicate.dat"),
            ],
            sectionName: "Near duplicate");

        var result = importer.Import(request);

        Assert.True(result.Accepted);
        Assert.NotNull(result.Geometry);
        var geometry = result.Geometry!;
        Assert.Equal(5, geometry.Elements[0].CanonicalLoop.Count);

        var duplicateEvent = Assert.Single(result.Diagnostics.Events, evt => evt.Code == GeometryDiagnosticCodes.NormalizeDuplicatePoint);
        Assert.Equal("main", duplicateEvent.ElementId);
        Assert.Equal("near-duplicate.dat", duplicateEvent.SourceName);
        Assert.Equal(4, duplicateEvent.SourceLine);
        Assert.Equal(2, duplicateEvent.SourcePointIndex);
        Assert.NotNull(duplicateEvent.MeasuredValue);
        Assert.NotNull(duplicateEvent.Tolerance);
        Assert.InRange(duplicateEvent.MeasuredValue!.Value, 0.0, 2.0e-5);
        Assert.Equal(2.0e-5, duplicateEvent.Tolerance!.Value, 12);
    }

    [Fact]
    public void Import_removes_near_duplicate_trailing_edge_points_before_validation()
    {
        var importer = new GeometryImporter(new SeligParser());
        var request = new GeometryImportRequest(
            2.0,
            [
                new GeometryElementInput(
                    "main",
                    "Near duplicate trailing edge\n1.000000 0.000000\n0.500000 0.052000\n0.000000 0.000000\n0.500000 -0.052000\n1.000000 0.000000\n1.000001 0.000000",
                    "near-duplicate-trailing-edge.dat"),
            ],
            sectionName: "Near duplicate trailing edge");

        var result = importer.Import(request);

        Assert.True(result.Accepted);
        Assert.NotNull(result.Geometry);
        Assert.Equal(5, result.Geometry!.Elements[0].CanonicalLoop.Count);

        var trailingEdgeEvent = Assert.Single(result.Diagnostics.Events, evt => evt.Code == GeometryDiagnosticCodes.NormalizeDuplicateTrailingEdge);
        Assert.Equal("main", trailingEdgeEvent.ElementId);
        Assert.Equal("near-duplicate-trailing-edge.dat", trailingEdgeEvent.SourceName);
        Assert.Equal(7, trailingEdgeEvent.SourceLine);
        Assert.Equal(5, trailingEdgeEvent.SourcePointIndex);
        Assert.NotNull(trailingEdgeEvent.MeasuredValue);
        Assert.NotNull(trailingEdgeEvent.Tolerance);
        Assert.InRange(trailingEdgeEvent.MeasuredValue!.Value, 0.0, 2.0e-5);
        Assert.Equal(2.0e-5, trailingEdgeEvent.Tolerance!.Value, 12);
    }

    [Fact]
    public void Import_preserves_declared_element_ids_order_and_section_positions()
    {
        var importer = new GeometryImporter(new SeligParser());
        var request = new GeometryImportRequest(
            2.5,
            [
                new GeometryElementInput(
                    "main",
                    "Main element\n1.000000 0.000000\n0.500000 0.080000\n0.000000 0.000000\n0.500000 -0.050000\n1.000000 0.000000",
                    "Main element"),
                new GeometryElementInput(
                    "flap",
                    "Flap element\n2.000000 -0.020000\n1.800000 0.030000\n1.600000 0.010000\n1.800000 -0.050000\n2.000000 -0.020000",
                    "Flap element"),
            ],
            sectionName: "Two Element Demo");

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
                Assert.Equal(1.25, element.CanonicalLoop[0].X, 6);
            },
            element =>
            {
                Assert.Equal("flap", element.ElementId);
                Assert.Equal(1, element.InputOrder);
                Assert.Equal("Flap element", element.SourceName);
                Assert.Equal(2.0, element.CanonicalLoop[2].X, 6);
                Assert.Equal(2.5, element.CanonicalLoop[0].X, 6);
            });
        Assert.Equal(2.5, result.ReferenceMetadata!.ReferenceChord, 6);
        Assert.Empty(result.Diagnostics.Errors);
    }

    [Fact]
    public void Import_accepts_single_element_fixture_with_mixed_tolerance_cleanup()
    {
        var importer = new GeometryImporter(new SeligParser());
        var rawText = File.ReadAllText(Path.Combine(FixtureRoot(), "Geometry", "Valid", "naca0012-near-duplicate.dat"));
        var request = new GeometryImportRequest(
            2.0,
            [new GeometryElementInput("main", rawText, "naca0012-near-duplicate.dat")],
            sectionName: "NACA0012 near duplicate");

        var result = importer.Import(request);

        Assert.True(result.Accepted);
        Assert.NotNull(result.Geometry);
        Assert.Equal(
            [GeometryDiagnosticCodes.NormalizeDuplicatePoint, GeometryDiagnosticCodes.NormalizeDuplicateTrailingEdge],
            result.Diagnostics.Events.Select(evt => evt.Code).OrderBy(code => code));
        Assert.Equal(5, result.Geometry!.Elements[0].CanonicalLoop.Count);
        Assert.Equal(2.0, result.Geometry.Elements[0].CanonicalLoop.Max(point => point.X), 6);
        Assert.Equal(0.0, result.Geometry.Elements[0].CanonicalLoop.Min(point => point.X), 6);
    }

    [Fact]
    public void Import_accepts_multi_element_fixture_with_duplicate_cleanup_before_validation()
    {
        var importer = new GeometryImporter(new SeligParser());
        var fixture = LoadFixture("two-element-duplicate-point.json");
        var request = CreateRequest(fixture);

        var result = importer.Import(request);

        Assert.True(result.Accepted);
        Assert.NotNull(result.Geometry);
        Assert.Equal(
            [GeometryDiagnosticCodes.NormalizeDuplicatePoint, GeometryDiagnosticCodes.NormalizeDuplicateTrailingEdge],
            result.Diagnostics.Events.Select(evt => evt.Code).OrderBy(code => code));
        Assert.Collection(
            result.Geometry!.Elements,
            element => Assert.Equal(5, element.CanonicalLoop.Count),
            element => Assert.Equal(5, element.CanonicalLoop.Count));
        Assert.Equal(2.5, result.Geometry.Elements[1].CanonicalLoop.Max(point => point.X), 6);
        Assert.Equal(2.0, result.Geometry.Elements[1].CanonicalLoop.Min(point => point.X), 6);
    }

    [Fact]
    public void Import_accepts_uiuc_sd8000_fixture_with_near_closing_trailing_edge()
    {
        var importer = new GeometryImporter(new SeligParser());
        var rawText = File.ReadAllText(Path.Combine(FixtureRoot(), "Geometry", "Corpus", "uiuc-validation", "sd8000.dat"));
        var request = new GeometryImportRequest(
            1.0,
            [new GeometryElementInput("main", rawText, "sd8000.dat")],
            sectionName: "SD8000");

        var result = importer.Import(request);

        Assert.True(result.Accepted, FormatDiagnostics(result));
        Assert.NotNull(result.Geometry);

        var trailingEdgeEvent = Assert.Single(
            result.Diagnostics.Events,
            evt => evt.Code == GeometryDiagnosticCodes.NormalizeDuplicateTrailingEdge);
        Assert.Equal("main", trailingEdgeEvent.ElementId);
        Assert.Equal("sd8000.dat", trailingEdgeEvent.SourceName);
        Assert.NotNull(trailingEdgeEvent.MeasuredValue);
        Assert.NotNull(trailingEdgeEvent.Tolerance);
        Assert.Equal(1.0e-5, trailingEdgeEvent.MeasuredValue!.Value, 12);
        Assert.Equal(1.0e-5, trailingEdgeEvent.Tolerance!.Value, 12);
        Assert.Equal(1.0, result.Geometry!.Elements[0].CanonicalLoop[0].X, 6);
        Assert.Equal(0.0, result.Geometry.Elements[0].CanonicalLoop[0].Y, 6);
        Assert.Equal(result.Geometry.Elements[0].CanonicalLoop[0], result.Geometry.Elements[0].CanonicalLoop[^1]);
        Assert.Equal(61, result.Geometry.Elements[0].CanonicalLoop.Count);
    }

    [Fact]
    public void Import_accepts_real_naca0012_fixture_for_benchmark_use()
    {
        var importer = new GeometryImporter(new SeligParser());
        var rawText = File.ReadAllText(Path.Combine(FixtureRoot(), "Geometry", "Corpus", "naca0012.dat"));
        var request = new GeometryImportRequest(
            2.0,
            [new GeometryElementInput("main", rawText, "naca0012.dat")],
            sectionName: "NACA0012");

        var result = importer.Import(request);

        Assert.True(result.Accepted, FormatDiagnostics(result));
        Assert.NotNull(result.Geometry);
        Assert.NotNull(result.ReferenceMetadata);
        Assert.Equal(2.0, result.ReferenceMetadata!.ReferenceChord, 12);
        Assert.Equal(2.0, result.ReferenceMetadata.ReferenceArea, 12);
        Assert.Equal(81, result.Geometry!.Elements[0].CanonicalLoop.Count);
        Assert.Equal(2.0, result.Geometry.Elements[0].CanonicalLoop.Max(point => point.X), 12);
        Assert.Equal(0.0, result.Geometry.Elements[0].CanonicalLoop.Min(point => point.X), 12);
        Assert.InRange(result.Geometry.Elements[0].CanonicalLoop.Max(point => point.Y), 0.10, 0.13);
        Assert.InRange(result.Geometry.Elements[0].CanonicalLoop.Min(point => point.Y), -0.13, -0.10);
        Assert.Empty(result.Diagnostics.Errors);
    }

    [Fact]
    public void SectionCanonicalizer_rejects_section_without_positive_chord()
    {
        var canonicalizer = new SectionCanonicalizer();
        var request = new GeometryImportRequest(
            1.0,
            [new GeometryElementInput("main", "placeholder", "placeholder")],
            sectionName: "degenerate");

        var result = canonicalizer.Canonicalize(
            request,
            [
                new SectionCanonicalizerElement(
                    "main",
                    0,
                    "Main",
                    [
                        new SeligSourcePoint(0.0, 0.0, 1, 0),
                        new SeligSourcePoint(0.0, 0.5, 2, 1),
                        new SeligSourcePoint(0.0, 1.0, 3, 2),
                        new SeligSourcePoint(0.0, 1.5, 4, 3),
                    ]),
                new SectionCanonicalizerElement(
                    "flap",
                    1,
                    "Flap",
                    [
                        new SeligSourcePoint(0.0, 2.0, 1, 0),
                        new SeligSourcePoint(0.0, 2.5, 2, 1),
                        new SeligSourcePoint(0.0, 3.0, 3, 2),
                        new SeligSourcePoint(0.0, 3.5, 4, 3),
                    ]),
            ]);

        Assert.False(result.Succeeded);
        Assert.Null(result.Elements);
        Assert.NotNull(result.Error);
        var error = result.Error!;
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
        Assert.InRange(error.MeasuredValue!.Value, 4.9e-5, 5.1e-5);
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
        var category = fileName is "two-element-section.json" or "two-element-duplicate-point.json"
            ? "Valid"
            : "Invalid";
        var path = Path.Combine(FixtureRoot(), "Geometry", category, fileName);
        return JsonSerializer.Deserialize<MultiElementFixture>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        }) ?? throw new InvalidOperationException("Failed to load multi-element fixture.");
    }

    private sealed record MultiElementFixture(string SectionName, double PhysicalReferenceChord, FixtureElement[] Elements);

    private sealed record FixtureElement(string ElementId, string SourceName, string RawText);

    private static string FormatDiagnostics(GeometryImportResult result)
    {
        var events = string.Join(", ", result.Diagnostics.Events.Select(evt => $"{evt.Code}:{evt.Message}"));
        var errors = string.Join(", ", result.Diagnostics.Errors.Select(error => $"{error.Code}:{error.Message}"));
        return $"Events=[{events}] Errors=[{errors}]";
    }
}
