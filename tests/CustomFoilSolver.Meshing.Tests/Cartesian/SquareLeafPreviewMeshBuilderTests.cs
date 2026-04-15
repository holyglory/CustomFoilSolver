using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Cartesian;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Surface;
using CustomFoilSolver.Meshing.Sizing;

namespace CustomFoilSolver.Meshing.Tests.Cartesian;

public sealed class SquareLeafPreviewMeshBuilderTests
{
    [Fact]
    public void Build_keeps_body_crossing_cells_even_when_their_square_center_lies_inside_the_body()
    {
        var geometry = ImportAcceptedCase("naca0012");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault);
        var sizing = MeshSizingField.Compose(
            surfaces,
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(
                GlobalTargetCellSizeInReferenceChords: 0.50,
                MaximumLocalRefinementDepth: 0,
                UpstreamFarfieldExtentInReferenceChords: 1.5,
                DownstreamFarfieldExtentInReferenceChords: 2.0,
                LateralFarfieldExtentInReferenceChords: 1.5,
                BoundaryLayerRefinementBands:
                [
                    new MeshDistanceRefinementBand(0.03, 0),
                ],
                WakeRefinementBands:
                [
                    new MeshDistanceRefinementBand(0.5, 0),
                ]));
        var domain = new FarfieldDomainBuilder().Build(surfaces, sizing);
        var backgroundGrid = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);
        var refinedGrid = new AdaptiveCartesianGridRefiner().Refine(backgroundGrid, surfaces, sizing, angleOfAttackDegrees: 0.0);
        var loop = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .First()
            .Loop;
        var centerInsideCrossingCellIds = refinedGrid.Cells
            .Where(cell =>
            {
                var bounds = refinedGrid.ResolveBounds(cell);
                var centerX = 0.5 * (bounds.MinX + bounds.MaxX);
                var centerY = 0.5 * (bounds.MinY + bounds.MaxY);
                return ClassifyCell(bounds.MinX, bounds.MaxX, bounds.MinY, bounds.MaxY, loop) == TestCellRelation.Crossing
                    && IsPointInsideLoop(centerX, centerY, loop);
            })
            .Select(cell => cell.Id)
            .ToArray();

        Assert.NotEmpty(centerInsideCrossingCellIds);

        var previewMesh = new SquareLeafPreviewMeshBuilder().Build(
            refinedGrid,
            surfaces,
            MeshRecipeMetadata.ForAcceptedMesh(
                MeshGenerationPreset.SolverDefault,
                sizing.WallSpacing,
                sizing.SectionReferenceChord,
                warningsIssued: false,
                overrideSummary: sizing.Recipe.OverrideSummary,
                referenceConventions: sizing.Recipe.ReferenceConventions));

        Assert.Equal(refinedGrid.Cells.Count, previewMesh.Cells.Count);
        Assert.All(centerInsideCrossingCellIds, cellId => Assert.Contains(previewMesh.Cells, cell => cell.Id == cellId));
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

    private static TestCellRelation ClassifyCell(
        double minX,
        double maxX,
        double minY,
        double maxY,
        IReadOnlyList<SectionPoint> loop)
    {
        if (ComputeCrossingLength(minX, maxX, minY, maxY, loop) > 1.0e-9)
        {
            return TestCellRelation.Crossing;
        }

        var corners = new[]
        {
            (X: minX, Y: minY),
            (X: maxX, Y: minY),
            (X: maxX, Y: maxY),
            (X: minX, Y: maxY),
        };
        var insideCornerCount = corners.Count(corner => IsPointInsideLoop(corner.X, corner.Y, loop));
        if (insideCornerCount == corners.Length)
        {
            return TestCellRelation.Inside;
        }

        if (insideCornerCount > 0)
        {
            return TestCellRelation.Crossing;
        }

        var centerX = 0.5 * (minX + maxX);
        var centerY = 0.5 * (minY + maxY);
        return IsPointInsideLoop(centerX, centerY, loop)
            ? TestCellRelation.Inside
            : TestCellRelation.Outside;
    }

    private static double ComputeCrossingLength(
        double minX,
        double maxX,
        double minY,
        double maxY,
        IReadOnlyList<SectionPoint> loop)
    {
        var totalLength = 0.0;
        for (var index = 0; index < loop.Count; index++)
        {
            var start = loop[index];
            var end = loop[(index + 1) % loop.Count];
            totalLength += ClipSegmentLengthToRectangle(start.X, start.Y, end.X, end.Y, minX, maxX, minY, maxY);
        }

        return totalLength;
    }

    private static double ClipSegmentLengthToRectangle(
        double startX,
        double startY,
        double endX,
        double endY,
        double minX,
        double maxX,
        double minY,
        double maxY)
    {
        var dx = endX - startX;
        var dy = endY - startY;
        var t0 = 0.0;
        var t1 = 1.0;

        if (!ClipTest(-dx, startX - minX, ref t0, ref t1)
            || !ClipTest(dx, maxX - startX, ref t0, ref t1)
            || !ClipTest(-dy, startY - minY, ref t0, ref t1)
            || !ClipTest(dy, maxY - startY, ref t0, ref t1)
            || t1 <= t0 + 1.0e-9)
        {
            return 0.0;
        }

        var clippedDx = dx * (t1 - t0);
        var clippedDy = dy * (t1 - t0);
        return Math.Sqrt((clippedDx * clippedDx) + (clippedDy * clippedDy));
    }

    private static bool ClipTest(double p, double q, ref double t0, ref double t1)
    {
        if (Math.Abs(p) <= 1.0e-9)
        {
            return q >= 0.0;
        }

        var ratio = q / p;
        if (p < 0.0)
        {
            if (ratio > t1)
            {
                return false;
            }

            if (ratio > t0)
            {
                t0 = ratio;
            }
        }
        else
        {
            if (ratio < t0)
            {
                return false;
            }

            if (ratio < t1)
            {
                t1 = ratio;
            }
        }

        return true;
    }

    private static bool IsPointInsideLoop(double x, double y, IReadOnlyList<SectionPoint> loop)
    {
        var inside = false;
        for (var index = 0; index < loop.Count; index++)
        {
            var start = loop[index];
            var end = loop[(index + 1) % loop.Count];
            var denominator = end.Y - start.Y;
            if (Math.Abs(denominator) <= 1.0e-9)
            {
                continue;
            }

            var intersects = ((start.Y > y) != (end.Y > y))
                && (x < (((end.X - start.X) * (y - start.Y)) / denominator) + start.X);
            if (intersects)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private enum TestCellRelation
    {
        Outside,
        Crossing,
        Inside,
    }
}
