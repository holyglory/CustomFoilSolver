using System.Text.Json;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Cartesian;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Tests.Generation;

public sealed class CartesianBackgroundGridBuilderTests
{
    [Fact]
    public void Build_generates_deterministic_background_cells_with_farfield_labels()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault);
        var sizing = MeshSizingField.Compose(surfaces, MeshGenerationPreset.SolverDefault);
        var domain = new FarfieldDomainBuilder().Build(surfaces, sizing);

        var first = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);
        var second = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);

        Assert.Equal(first.DeterministicSignature, second.DeterministicSignature);
        Assert.Equal(first.Cells.Count, second.Cells.Count);
        Assert.Equal(
            first.Cells.Select(FormatCell),
            second.Cells.Select(FormatCell));
        Assert.True(first.Cells.Count > 0);
        Assert.Equal(first.Cells.Select(cell => cell.Id), first.Cells.Select(cell => cell.Id).Order());

        var firstCell = first.Cells[0];
        var firstBounds = first.ResolveBounds(firstCell);
        Assert.True(firstBounds.MinX < firstBounds.MaxX);
        Assert.True(firstBounds.MinY < firstBounds.MaxY);
        Assert.Equal(first.CellSize, firstBounds.MaxX - firstBounds.MinX, 9);
        Assert.Equal(first.CellSize, firstBounds.MaxY - firstBounds.MinY, 9);
        Assert.All(first.Cells, cell => Assert.NotNull(cell.SquareAddress));
        Assert.Equal(first.Cells.Count, first.DenseStorage.Count);

        Assert.Contains(first.BoundarySegments, segment => segment.Label == CartesianBoundaryLabel.LeftFarfield);
        Assert.Contains(first.BoundarySegments, segment => segment.Label == CartesianBoundaryLabel.RightFarfield);
        Assert.Contains(first.BoundarySegments, segment => segment.Label == CartesianBoundaryLabel.BottomFarfield);
        Assert.Contains(first.BoundarySegments, segment => segment.Label == CartesianBoundaryLabel.TopFarfield);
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
            "section-json" => throw new InvalidOperationException("Background-grid tests use only single-element fixtures."),
            _ => throw new InvalidOperationException($"Unsupported fixture kind '{entry.Kind}'."),
        };

        var result = importer.Import(request);
        Assert.True(result.Accepted);
        return result.Geometry!;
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

    private static string FormatCell(CartesianBackgroundCell cell)
    {
        return $"{cell.Id}:{cell.SquareAddress?.Level ?? -1}:{cell.SquareAddress?.XIndex ?? -1}:{cell.SquareAddress?.YIndex ?? -1}:{string.Join(',', cell.BoundaryLabels)}";
    }
}
