using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Cartesian;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Diagnostics;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Tests.Cartesian;

public sealed class AdaptiveCartesianGridRefinerTests
{
    [Fact]
    public void Refine_preserves_square_leaf_cells_with_power_of_two_sizing_and_dense_level_storage()
    {
        var geometry = ImportAcceptedCase("naca0012");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault);
        var sizing = MeshSizingField.Compose(
            surfaces,
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(
                GlobalTargetCellSizeInReferenceChords: 0.20,
                MaximumLocalRefinementDepth: 4,
                UpstreamFarfieldExtentInReferenceChords: 2.0,
                DownstreamFarfieldExtentInReferenceChords: 4.0,
                LateralFarfieldExtentInReferenceChords: 2.5,
                BoundaryLayerRefinementBands:
                [
                    new MeshDistanceRefinementBand(0.03, 3),
                    new MeshDistanceRefinementBand(0.08, 2),
                ],
                WakeRefinementBands:
                [
                    new MeshDistanceRefinementBand(0.5, 4),
                    new MeshDistanceRefinementBand(1.5, 3),
                ]));
        var domain = new FarfieldDomainBuilder().Build(surfaces, sizing);
        var background = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);

        var refined = new AdaptiveCartesianGridRefiner().Refine(background, surfaces, sizing, angleOfAttackDegrees: 4.06);

        Assert.All(refined.Cells, cell =>
        {
            Assert.NotNull(cell.SquareAddress);
            var level = cell.SquareAddress!.Level;
            var expectedSize = refined.CellSize / Math.Pow(2.0, level);
            var bounds = refined.ResolveBounds(cell);
            Assert.Equal(expectedSize, bounds.MaxX - bounds.MinX, 9);
            Assert.Equal(expectedSize, bounds.MaxY - bounds.MinY, 9);
        });

        var dense = refined.DenseStorage;
        Assert.Equal(refined.Cells.Count, dense.Count);
        Assert.Equal(refined.Domain.MinX, dense.OriginX, 12);
        Assert.Equal(refined.Domain.MinY, dense.OriginY, 12);
        Assert.Equal(refined.CellSize, dense.RootCellSize, 12);
        Assert.Contains(dense.Levels, level => level > 0);
    }

    [Fact]
    public void Refine_covers_the_wake_start_from_the_leading_edge_and_keeps_body_crossing_stddev_below_average()
    {
        var geometry = ImportAcceptedCase("naca0012");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault);
        var sizing = MeshSizingField.Compose(
            surfaces,
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(
                GlobalTargetCellSizeInReferenceChords: 0.24,
                MaximumLocalRefinementDepth: 5,
                UpstreamFarfieldExtentInReferenceChords: 2.0,
                DownstreamFarfieldExtentInReferenceChords: 4.5,
                LateralFarfieldExtentInReferenceChords: 2.5,
                WakeHalfWidthInReferenceChords: 0.08,
                BoundaryLayerRefinementBands:
                [
                    new MeshDistanceRefinementBand(0.02, 4),
                    new MeshDistanceRefinementBand(0.05, 3),
                    new MeshDistanceRefinementBand(0.12, 2),
                ],
                WakeRefinementBands:
                [
                    new MeshDistanceRefinementBand(0.40, 5),
                    new MeshDistanceRefinementBand(1.20, 4),
                    new MeshDistanceRefinementBand(2.40, 3),
                ],
                WakeSpreadAngleDegrees: 5.0,
                WakeAngleOfAttackMinimumDegrees: 4.06,
                WakeAngleOfAttackMaximumDegrees: 4.06));
        var domain = new FarfieldDomainBuilder().Build(surfaces, sizing);
        var background = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);
        var refined = new AdaptiveCartesianGridRefiner().Refine(background, surfaces, sizing, angleOfAttackDegrees: 4.06);
        var previewMesh = new SquareLeafPreviewMeshBuilder().Build(
            refined,
            surfaces,
            MeshRecipeMetadata.ForAcceptedMesh(
                MeshGenerationPreset.SolverDefault,
                sizing.WallSpacing,
                sizing.SectionReferenceChord,
                warningsIssued: false,
                overrideSummary: sizing.Recipe.OverrideSummary,
                referenceConventions: sizing.Recipe.ReferenceConventions));
        var report = new MeshQualityEvaluator().Evaluate(previewMesh, previewMesh.Recipe, MeshGenerationDiagnostics.Empty);

        var leadingEdge = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .First()
            .LeadingEdge;
        var wakeStartCells = refined.Cells
            .Where(cell =>
            {
                var bounds = refined.ResolveBounds(cell);
                return bounds.MaxX >= leadingEdge.X
                    && bounds.MinX <= leadingEdge.X + 0.10
                    && bounds.MaxY >= leadingEdge.Y - 0.04
                    && bounds.MinY <= leadingEdge.Y + 0.04;
            })
            .ToArray();
        var firstBoundaryBand = sizing.Adaptive.BoundaryLayerBands
            .OrderBy(band => band.DistanceInReferenceChords)
            .First();
        var firstWakeBand = sizing.Adaptive.WakeBands
            .OrderBy(band => band.DistanceInReferenceChords)
            .First();
        var bandOneWakeDistance = Math.Max(
            refined.CellSize * 0.75,
            Math.Min(firstWakeBand.DistanceInReferenceChords * sizing.SectionReferenceChord, 0.08));
        var bandOneWakeHalfWidth = firstBoundaryBand.DistanceInReferenceChords * sizing.SectionReferenceChord;
        var immediateWakeCells = refined.Cells
            .Where(cell =>
            {
                var bounds = refined.ResolveBounds(cell);
                var centerX = 0.5 * (bounds.MinX + bounds.MaxX);
                var centerY = 0.5 * (bounds.MinY + bounds.MaxY);
                return centerX > leadingEdge.X
                    && centerX < leadingEdge.X + bandOneWakeDistance
                    && Math.Abs(centerY - leadingEdge.Y) <= bandOneWakeHalfWidth;
            })
            .ToArray();

        Assert.NotEmpty(wakeStartCells);
        Assert.NotEmpty(immediateWakeCells);
        Assert.DoesNotContain(wakeStartCells, cell => cell.SquareAddress is null || cell.SquareAddress.Level == 0);
        Assert.All(immediateWakeCells, cell =>
        {
            Assert.True(
                (cell.SquareAddress?.Level ?? -1) >= firstWakeBand.RefinementLevel,
                $"Expected immediate band-one wake cell {cell.Id} to refine to at least level {firstWakeBand.RefinementLevel}, but found level {cell.SquareAddress?.Level ?? -1}.");
        });
        Assert.True(report.AverageBodyCrossingLength > 0.0);
        Assert.True(
            report.BodyCrossingLengthStandardDeviation < report.AverageBodyCrossingLength,
            $"Expected body-crossing stddev ({report.BodyCrossingLengthStandardDeviation:G6}) to stay below the average ({report.AverageBodyCrossingLength:G6}).");
    }

    [Fact]
    public void Refine_excludes_fully_interior_cells_and_promotes_wall_crossing_cells_to_band_one()
    {
        var geometry = ImportAcceptedCase("naca0012");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault);
        var sizing = MeshSizingField.Compose(
            surfaces,
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(
                GlobalTargetCellSizeInReferenceChords: 0.20,
                MaximumLocalRefinementDepth: 4,
                UpstreamFarfieldExtentInReferenceChords: 2.0,
                DownstreamFarfieldExtentInReferenceChords: 4.0,
                LateralFarfieldExtentInReferenceChords: 2.5,
                BoundaryLayerRefinementBands:
                [
                    new MeshDistanceRefinementBand(0.02, 4),
                    new MeshDistanceRefinementBand(0.06, 3),
                    new MeshDistanceRefinementBand(0.14, 2),
                ],
                WakeRefinementBands:
                [
                    new MeshDistanceRefinementBand(0.4, 4),
                    new MeshDistanceRefinementBand(1.2, 3),
                ]));
        var domain = new FarfieldDomainBuilder().Build(surfaces, sizing);
        var background = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);

        var refined = new AdaptiveCartesianGridRefiner().Refine(background, surfaces, sizing, angleOfAttackDegrees: 0.0);
        var bandOneLevel = sizing.Adaptive.BoundaryLayerBands
            .OrderBy(band => band.DistanceInReferenceChords)
            .First()
            .RefinementLevel;
        var loop = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .First()
            .Loop;

        var interiorCells = refined.Cells
            .Where(cell =>
            {
                var bounds = refined.ResolveBounds(cell);
                return ClassifyCell(bounds.MinX, bounds.MaxX, bounds.MinY, bounds.MaxY, loop) == TestCellRelation.Inside;
            })
            .ToArray();
        var crossingCells = refined.Cells
            .Where(cell =>
            {
                var bounds = refined.ResolveBounds(cell);
                return ClassifyCell(bounds.MinX, bounds.MaxX, bounds.MinY, bounds.MaxY, loop) == TestCellRelation.Crossing;
            })
            .ToArray();

        Assert.NotEmpty(crossingCells);
        Assert.Empty(interiorCells);
        Assert.All(crossingCells, cell => Assert.True(
            (cell.SquareAddress?.Level ?? -1) >= bandOneLevel,
            $"Expected wall-crossing cell {cell.Id} to be refined to at least band-one level {bandOneLevel}, but found level {cell.SquareAddress?.Level ?? -1}."));
    }

    [Fact]
    public void Refine_aligns_positive_aoa_wake_corridor_with_negative_airfoil_frame_rotation()
    {
        var geometry = ImportAcceptedCase("naca0012");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault);
        var sizing = MeshSizingField.Compose(
            surfaces,
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(
                GlobalTargetCellSizeInReferenceChords: 0.22,
                MaximumLocalRefinementDepth: 5,
                UpstreamFarfieldExtentInReferenceChords: 2.0,
                DownstreamFarfieldExtentInReferenceChords: 4.5,
                LateralFarfieldExtentInReferenceChords: 2.5,
                WakeHalfWidthInReferenceChords: 0.08,
                BoundaryLayerRefinementBands:
                [
                    new MeshDistanceRefinementBand(0.02, 4),
                    new MeshDistanceRefinementBand(0.05, 3),
                    new MeshDistanceRefinementBand(0.12, 2),
                ],
                WakeRefinementBands:
                [
                    new MeshDistanceRefinementBand(0.40, 5),
                    new MeshDistanceRefinementBand(1.20, 4),
                    new MeshDistanceRefinementBand(2.40, 3),
                ],
                WakeSpreadAngleDegrees: 5.0,
                WakeAngleOfAttackMinimumDegrees: 6.0,
                WakeAngleOfAttackMaximumDegrees: 6.0));
        var domain = new FarfieldDomainBuilder().Build(surfaces, sizing);
        var background = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);
        var positiveWake = new AdaptiveCartesianGridRefiner().Refine(background, surfaces, sizing, angleOfAttackDegrees: 6.0);
        var negativeWake = new AdaptiveCartesianGridRefiner().Refine(background, surfaces, sizing, angleOfAttackDegrees: -6.0);
        var leadingEdge = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .First()
            .LeadingEdge;

        var positiveCentroidY = AverageWakeCentroidY(positiveWake, leadingEdge.X + 0.35, 0.95);
        var negativeCentroidY = AverageWakeCentroidY(negativeWake, leadingEdge.X + 0.35, 0.95);

        Assert.True(
            positiveCentroidY < leadingEdge.Y,
            $"Expected positive AoA wake to tilt below the chord line, but centroid y was {positiveCentroidY:G6} at leading-edge y {leadingEdge.Y:G6}.");
        Assert.True(
            negativeCentroidY > leadingEdge.Y,
            $"Expected negative AoA wake to tilt above the chord line, but centroid y was {negativeCentroidY:G6} at leading-edge y {leadingEdge.Y:G6}.");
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

    private static double AverageWakeCentroidY(CartesianBackgroundGrid grid, double minCenterX, double maxCenterX)
    {
        var wakeCells = grid.Cells
            .Where(cell => (cell.SquareAddress?.Level ?? 0) >= 4)
            .Select(cell => grid.ResolveBounds(cell))
            .Select(bounds => new
            {
                CenterX = 0.5 * (bounds.MinX + bounds.MaxX),
                CenterY = 0.5 * (bounds.MinY + bounds.MaxY),
            })
            .Where(cell => cell.CenterX >= minCenterX && cell.CenterX <= maxCenterX)
            .ToArray();

        Assert.NotEmpty(wakeCells);
        return wakeCells.Average(cell => cell.CenterY);
    }
}
