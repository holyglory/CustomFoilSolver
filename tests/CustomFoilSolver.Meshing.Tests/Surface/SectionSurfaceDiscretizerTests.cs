using System.Text.Json;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Surface;
using NetTopologySuite.Geometries;
using NetTopologySuite.Operation.Valid;

namespace CustomFoilSolver.Meshing.Tests.Surface;

public sealed class SectionSurfaceDiscretizerTests
{
    [Fact]
    public void Discretize_preserves_identity_scale_and_feature_context_for_single_body()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var discretizer = new SectionSurfaceDiscretizer();

        var result = discretizer.Discretize(geometry, MeshGenerationPreset.SolverDefault);

        var chain = Assert.Single(result.Chains);
        Assert.Equal("main", chain.BodyId);
        Assert.Equal(0, chain.InputOrder);
        Assert.Equal(geometry.ReferenceMetadata!.ReferenceChord, chain.ReferenceChord, 6);
        Assert.Equal(0.0, chain.LeadingEdge.X, 6);
        Assert.Equal(2.0, chain.TrailingEdgeMidpoint.X, 6);
        Assert.Equal(SectionSurfaceTraversalRole.TrailingEdgeUpper, chain.Segments[0].StartRole);
        Assert.Contains(chain.Segments, segment => segment.EndRole == SectionSurfaceTraversalRole.LeadingEdge);
        Assert.Equal(chain.Segments.Sum(segment => segment.Length), chain.Perimeter, 9);
    }

    [Fact]
    public void Discretize_produces_repeatable_surface_signatures_for_multi_element_geometry()
    {
        var geometry = ImportAcceptedCase("synthetic-two-element");
        var discretizer = new SectionSurfaceDiscretizer();

        var first = discretizer.Discretize(geometry, MeshGenerationPreset.HighLiftGapAware);
        var second = discretizer.Discretize(geometry, MeshGenerationPreset.HighLiftGapAware);

        Assert.Equal(first.DeterministicSignature, second.DeterministicSignature);
        Assert.Collection(
            first.Chains,
            main =>
            {
                Assert.Equal("main", main.BodyId);
                Assert.Equal(0, main.InputOrder);
                Assert.Equal(1.25, main.ReferenceChord, 6);
            },
            flap =>
            {
                Assert.Equal("flap", flap.BodyId);
                Assert.Equal(1, flap.InputOrder);
                Assert.Equal(0.5, flap.ReferenceChord, 6);
            });
        Assert.Equal(
            first.Chains.Select(chain => chain.DeterministicSignature),
            second.Chains.Select(chain => chain.DeterministicSignature));
    }

    [Fact]
    public void Discretize_resamples_dense_airfoil_loops_into_a_meshing_friendly_surface_chain()
    {
        var geometry = ImportAcceptedCase("uiuc-clarky");
        var discretizer = new SectionSurfaceDiscretizer();

        var result = discretizer.Discretize(geometry, MeshGenerationPreset.SolverDefault);

        var chain = Assert.Single(result.Chains);
        Assert.True(chain.Loop.Count > 150);
        Assert.Equal(chain.Loop.Count, chain.Segments.Count);
        Assert.Equal(0.0, chain.LeadingEdge.X, 6);
        Assert.Equal(1.0, chain.TrailingEdgeMidpoint.X, 6);
        Assert.Equal(chain.Segments.Sum(segment => segment.Length), chain.Perimeter, 9);
    }

    [Fact]
    public void Discretize_keeps_uiuc_s1210_surface_loop_topologically_valid()
    {
        var geometry = ImportAcceptedCase("uiuc-s1210");
        var discretizer = new SectionSurfaceDiscretizer();

        var result = discretizer.Discretize(geometry, MeshGenerationPreset.SolverDefault);

        var chain = Assert.Single(result.Chains);
        var polygon = new GeometryFactory().CreatePolygon(
            chain.Loop
                .Select(point => new Coordinate(point.X, point.Y))
                .Append(new Coordinate(chain.Loop[0].X, chain.Loop[0].Y))
                .ToArray());

        Assert.Null(new IsValidOp(polygon).ValidationError);
        Assert.True(chain.Loop.Count > 41);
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
