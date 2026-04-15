using System.Text.Json;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Tests.Refinement;

public sealed class GapAndWakeRefinementTests
{
    [Fact]
    public void Generate_records_explicit_wake_recipe_entries_for_each_body_from_the_leading_edge()
    {
        var geometry = ImportAcceptedCase("synthetic-two-element");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault);
        var result = new SectionMesher().Generate(new MeshGenerationRequest(geometry, MeshGenerationPreset.SolverDefault));

        Assert.True(result.Accepted);
        Assert.Collection(
            result.Recipe.Refinement.WakeRegions.OrderBy(region => region.InputOrder),
            main =>
            {
                Assert.Equal("main", main.BodyId);
                var mainSurface = surfaces.Chains.Single(chain => chain.BodyId == "main");
                Assert.Equal(mainSurface.LeadingEdge.X, main.OriginX, 9);
                Assert.Equal(mainSurface.LeadingEdge.Y, main.OriginY, 9);
                Assert.True(main.Length > 0.0);
                Assert.True(main.HalfWidth > 0.0);
            },
            flap =>
            {
                Assert.Equal("flap", flap.BodyId);
                var flapSurface = surfaces.Chains.Single(chain => chain.BodyId == "flap");
                Assert.Equal(flapSurface.LeadingEdge.X, flap.OriginX, 9);
                Assert.Equal(flapSurface.LeadingEdge.Y, flap.OriginY, 9);
            });
    }

    [Fact]
    public void Generate_creates_dedicated_downstream_resolution_from_the_leading_edge()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var result = new SectionMesher().Generate(new MeshGenerationRequest(geometry, MeshGenerationPreset.SolverDefault));

        Assert.True(result.Accepted);
        Assert.NotNull(result.Mesh);

        var wake = Assert.Single(result.Recipe.Refinement.WakeRegions);
        var wakeFaceLengths = result.Mesh!.Faces
            .Where(face => IsInsideWake(face, wake))
            .Select(GetFaceLength)
            .Order()
            .ToArray();

        Assert.NotEmpty(wakeFaceLengths);
        Assert.True(wakeFaceLengths[0] <= wake.CrossStreamCellSize * 1.05);
        Assert.True(wakeFaceLengths[0] < result.Recipe.ReferenceChord / 20.0);
    }

    [Fact]
    public void Generate_preserves_gap_aware_refinement_regions_without_merging_body_boundaries()
    {
        var geometry = ImportAcceptedCase("synthetic-two-element");
        var result = new SectionMesher().Generate(new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.HighLiftGapAware));

        Assert.True(result.Accepted);
        Assert.NotNull(result.Mesh);
        Assert.Equal(2, result.Mesh!.Boundaries.Count(boundary => boundary.BoundaryType == Domain.SolverBoundaryType.Wall));

        var gap = result.Recipe.Refinement.GapRegions
            .OrderBy(rule => rule.RelaxationFactor)
            .First();
        Assert.True(gap.MinimumClearance > 0.0);
        Assert.True(gap.TargetCellSize > 0.0);
        Assert.True(gap.TargetCellSize < gap.TransitionCellSize);
    }

    private static bool IsInsideWake(Domain.SolverFace face, MeshWakeRecipeEntry wake)
    {
        var midpointX = 0.5 * (face.Start.X + face.End.X);
        var midpointY = 0.5 * (face.Start.Y + face.End.Y);

        return midpointX >= wake.OriginX
            && midpointX <= wake.OriginX + wake.Length
            && midpointY >= wake.OriginY - wake.HalfWidth
            && midpointY <= wake.OriginY + wake.HalfWidth;
    }

    private static double GetFaceLength(Domain.SolverFace face)
    {
        var dx = face.End.X - face.Start.X;
        var dy = face.End.Y - face.Start.Y;
        return Math.Sqrt((dx * dx) + (dy * dy));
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
