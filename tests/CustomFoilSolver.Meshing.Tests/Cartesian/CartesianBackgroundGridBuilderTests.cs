using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Cartesian;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Meshing.Refinement;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Tests.Cartesian;

public sealed class CartesianBackgroundGridBuilderTests
{
    [Fact]
    public void Build_generates_uniform_square_base_cells_and_keeps_grid_lines_clear_of_surface_extrema()
    {
        var geometry = ImportAcceptedCase("naca0012");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault);
        var sizing = MeshSizingField.Compose(surfaces, MeshGenerationPreset.SolverDefault, new MeshGenerationOverrides(
            GlobalTargetCellSizeInReferenceChords: 0.16,
            UpstreamFarfieldExtentInReferenceChords: 2.0,
            DownstreamFarfieldExtentInReferenceChords: 4.5,
            LateralFarfieldExtentInReferenceChords: 2.5));
        var wakePlan = new WakeStripPlanner().Plan(surfaces, sizing);
        var domain = new FarfieldDomainBuilder().Build(surfaces, sizing, wakePlan);
        var grid = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);

        var xCoordinates = grid.Cells
            .SelectMany(cell =>
            {
                var bounds = grid.ResolveBounds(cell);
                return new[] { bounds.MinX, bounds.MaxX };
            })
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
        var yCoordinates = grid.Cells
            .SelectMany(cell =>
            {
                var bounds = grid.ResolveBounds(cell);
                return new[] { bounds.MinY, bounds.MaxY };
            })
            .Distinct()
            .OrderBy(value => value)
            .ToArray();

        var protectedXs = surfaces.Chains
            .SelectMany(chain => new[]
            {
                chain.Loop.Min(point => point.X),
                chain.Loop.Max(point => point.X),
                chain.LeadingEdge.X,
                chain.TrailingEdgeMidpoint.X,
            })
            .Distinct()
            .ToArray();
        var protectedYs = surfaces.Chains
            .SelectMany(chain => new[]
            {
                chain.Loop.Min(point => point.Y),
                chain.Loop.Max(point => point.Y),
            })
            .Distinct()
            .ToArray();

        var interiorXs = xCoordinates
            .Where(value => value > domain.MinX + 1.0e-9 && value < domain.MaxX - 1.0e-9)
            .ToArray();
        var interiorYs = yCoordinates
            .Where(value => value > domain.MinY + 1.0e-9 && value < domain.MaxY - 1.0e-9)
            .ToArray();

        foreach (var protectedX in protectedXs)
        {
            Assert.DoesNotContain(interiorXs, coordinate => Math.Abs(coordinate - protectedX) <= 1.0e-6);
        }

        foreach (var protectedY in protectedYs)
        {
            Assert.DoesNotContain(interiorYs, coordinate => Math.Abs(coordinate - protectedY) <= 1.0e-6);
        }

        Assert.All(grid.Cells, cell =>
        {
            var bounds = grid.ResolveBounds(cell);
            Assert.Equal(grid.CellSize, bounds.MaxX - bounds.MinX, 9);
            Assert.Equal(grid.CellSize, bounds.MaxY - bounds.MinY, 9);
            Assert.NotNull(cell.SquareAddress);
        });

        var dense = grid.DenseStorage;
        Assert.Equal(grid.Cells.Count, dense.Count);
        Assert.Equal(grid.Domain.MinX, dense.OriginX, 12);
        Assert.Equal(grid.Domain.MinY, dense.OriginY, 12);
        Assert.Equal(grid.CellSize, dense.RootCellSize, 12);
        Assert.All(dense.Levels, level => Assert.Equal(0, level));
    }

    private static SectionGeometry ImportAcceptedCase(string caseId)
    {
        var parser = new SeligParser();
        var importer = new GeometryImporter(parser);
        var fixturePath = Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "CustomFoilSolver.Geometry.Tests",
            "Fixtures",
            "Geometry",
            "Corpus",
            $"{caseId}.dat");
        var geometryText = File.ReadAllText(Path.GetFullPath(fixturePath));
        var result = importer.Import(new GeometryImportRequest(
            physicalReferenceChord: 1.0,
            elements: [new GeometryElementInput("main", geometryText, $"{caseId}.dat")],
            sectionName: caseId));
        return result.Geometry ?? throw new InvalidOperationException($"Failed to import geometry fixture '{caseId}'.");
    }
}
