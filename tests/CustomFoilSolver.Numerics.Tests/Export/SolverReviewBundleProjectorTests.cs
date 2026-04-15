using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Cartesian;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;
using CustomFoilSolver.Numerics.Export;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Export;

public sealed class SolverReviewBundleProjectorTests
{
    [Fact]
    public void Project_includes_mesh_faces_scalar_fields_and_histories_needed_by_the_review_ui()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out var topology);
        var request = TurbulentRunRequest.Create(simulationCase, TurbulenceModelKind.StandardKOmega);
        var solver = new TurbulentFlowSolver();
        var solveState = solver.Run(request, topology, new TurbulentFlowSolverOptions(IterationCount: 2));
        var outputs = solver.CreateSingleRunResult(solveState);
        var reference = new SolverReviewReferencePoint(
            simulationCase.Freestream.AngleOfAttackDegrees,
            ExpectedRuntimeStatus: "Converged",
            Lift: 1.0,
            Drag: 0.1,
            Cx: 0.01,
            Cy: 0.10,
            Notes: "Synthetic test anchor.");

        var bundle = new SolverReviewBundleProjector().Project(
            solveState,
            outputs,
            referencePoint: reference,
            caseId: "minimal-wall",
            displayName: "Minimal Wall");

        Assert.Equal("minimal-wall", bundle.Metadata.CaseId);
        Assert.Equal("Minimal Wall", bundle.Metadata.DisplayName);
        Assert.Equal(topology.CellCount, bundle.Metadata.CellCount);
        Assert.Equal(topology.FaceCount, bundle.Metadata.FaceCount);
        Assert.Equal(topology.BoundaryZoneCount, bundle.Metadata.BoundaryZoneCount);
        Assert.Equal(topology.CellCount, bundle.Cells.Count);
        Assert.Equal(topology.FaceCount, bundle.Faces.Count);
        Assert.Equal(solveState.IterationHistory.Count, bundle.ResidualHistory.Count);
        Assert.Equal(solveState.ForceHistory.Count, bundle.ForceHistory.Count);
        Assert.NotNull(bundle.ReferencePoint);
        Assert.Equal(reference.ExpectedRuntimeStatus, bundle.ReferencePoint!.ExpectedRuntimeStatus);
        Assert.True(bundle.RunSummary.ReferenceArea > 0.0);
        Assert.True(double.IsFinite(bundle.Bounds.MinX));
        Assert.True(double.IsFinite(bundle.Bounds.MaxX));
        Assert.True(bundle.Bounds.MaxX >= bundle.Bounds.MinX);
        Assert.True(double.IsFinite(bundle.Bounds.MinY));
        Assert.True(double.IsFinite(bundle.Bounds.MaxY));
        Assert.True(bundle.Bounds.MaxY >= bundle.Bounds.MinY);

        var scalarFieldsById = bundle.ScalarFields.ToDictionary(field => field.Id, StringComparer.Ordinal);
        Assert.Contains("pressure", scalarFieldsById.Keys);
        Assert.Contains("pressure-gradient-magnitude", scalarFieldsById.Keys);
        Assert.Contains("speed-gradient-magnitude", scalarFieldsById.Keys);
        Assert.Contains("eddy-viscosity", scalarFieldsById.Keys);
        Assert.Contains("cell-aspect-ratio", scalarFieldsById.Keys);
        Assert.Contains("minimum-corner-angle-degrees", scalarFieldsById.Keys);
        Assert.Contains("vorticity-z", scalarFieldsById.Keys);

        foreach (var scalarField in bundle.ScalarFields)
        {
            Assert.Equal(topology.CellCount, scalarField.Values.Count);
            Assert.True(double.IsFinite(scalarField.Minimum));
            Assert.True(double.IsFinite(scalarField.Maximum));
            Assert.True(scalarField.Maximum >= scalarField.Minimum);
        }

        Assert.All(bundle.Faces, face =>
        {
            Assert.True(double.IsFinite(face.StartX));
            Assert.True(double.IsFinite(face.StartY));
            Assert.True(double.IsFinite(face.EndX));
            Assert.True(double.IsFinite(face.EndY));
        });
    }

    [Fact]
    public void ProjectMeshPreview_keeps_all_non_interior_square_leaf_cells_and_clips_body_crossing_geometry()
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
                    new MeshDistanceRefinementBand(0.4, 4),
                    new MeshDistanceRefinementBand(1.2, 3),
                ],
                WakeSpreadAngleDegrees: 5.0,
                WakeAngleOfAttackMinimumDegrees: 4.06,
                WakeAngleOfAttackMaximumDegrees: 4.06));
        var domain = new FarfieldDomainBuilder().Build(surfaces, sizing);
        var backgroundGrid = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);
        var refinedGrid = new AdaptiveCartesianGridRefiner().Refine(backgroundGrid, surfaces, sizing, angleOfAttackDegrees: 4.06);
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

        var bundle = new SolverReviewBundleProjector().ProjectMeshPreview(
            previewMesh,
            surfaces,
            4.06,
            "naca0012-preview",
            "NACA 0012 Preview",
            refinedGrid);

        Assert.Equal("mesh-preview-square-v2", bundle.Metadata.ModelId);
        Assert.Equal(refinedGrid.Cells.Count, previewMesh.Cells.Count);
        Assert.Equal(refinedGrid.Cells.Count, bundle.Cells.Count);
        Assert.Contains(bundle.ScalarFields, field => field.Id == "refinement-level");
        var squareBoundsByCellId = refinedGrid.Cells.ToDictionary(cell => cell.Id, cell => refinedGrid.ResolveBounds(cell));
        var cellTypeField = bundle.ScalarFields.Single(field => field.Id == "cell-type");
        var cutCells = bundle.Cells
            .Where(cell => Math.Abs(cellTypeField.Values[cell.CellIndex] - 1.0) <= 1.0e-9)
            .ToArray();
        Assert.NotEmpty(cutCells);
        Assert.Contains(cutCells, cell =>
        {
            var squareBounds = squareBoundsByCellId[cell.OriginalCellId];
            var squareArea = (squareBounds.MaxX - squareBounds.MinX) * (squareBounds.MaxY - squareBounds.MinY);
            return cell.Area < squareArea - 1.0e-9;
        });
        Assert.Contains(cutCells, cell =>
        {
            var squareBounds = squareBoundsByCellId[cell.OriginalCellId];
            return cell.Vertices.Any(vertex => !IsSquareCorner(vertex, squareBounds));
        });

        Assert.Contains(cutCells, cell => cell.Vertices.Count >= 5);
    }

    private static bool IsSquareCorner(FieldExportPoint vertex, CartesianCellBounds bounds)
    {
        var corners = new[]
        {
            (X: bounds.MinX, Y: bounds.MinY),
            (X: bounds.MaxX, Y: bounds.MinY),
            (X: bounds.MaxX, Y: bounds.MaxY),
            (X: bounds.MinX, Y: bounds.MaxY),
        };

        return corners.Any(corner =>
            Math.Abs(vertex.X - corner.X) <= 1.0e-9
            && Math.Abs(vertex.Y - corner.Y) <= 1.0e-9);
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
}
