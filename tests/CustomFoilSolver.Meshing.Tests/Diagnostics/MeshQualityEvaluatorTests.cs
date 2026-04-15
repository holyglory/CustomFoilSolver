using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Diagnostics;
using CustomFoilSolver.Meshing.Domain;
using Xunit;

namespace CustomFoilSolver.Meshing.Tests.Diagnostics;

public sealed class MeshQualityEvaluatorTests
{
    [Fact]
    public void Evaluate_reports_rollup_metrics_for_solver_ready_meshes()
    {
        var evaluator = new MeshQualityEvaluator();
        var mesh = CreateTwoCellMesh();

        var report = evaluator.Evaluate(mesh, mesh.Recipe, MeshGenerationDiagnostics.Empty);

        Assert.True(report.Accepted);
        Assert.Equal(2, report.CellCount);
        Assert.True(report.MinimumSignedCellArea > 0.0);
        Assert.True(report.MaximumAspectRatio >= 1.0);
        Assert.True(report.MinimumCornerAngleDegrees > 0.0);
        Assert.True(report.MinimumFaceOrthogonality > 0.0);
        Assert.True(report.WakeCellCount > 0);
        Assert.Equal(0, report.CompressedLayerCount);
        Assert.True(report.AverageBodyTouchingCellArea > 0.0);
        Assert.True(report.AverageBodyCrossingLength > 0.0);
        Assert.True(report.BodyTouchingCellAreaStandardDeviation >= 0.0);
        Assert.True(report.BodyCrossingLengthStandardDeviation >= 0.0);
        Assert.True(report.SharpCornerCellCount >= 0);
        Assert.True(report.VeryHighAspectRatioCellCount >= 0);
        Assert.Contains(report.Diagnostics.Events, diagnostic => diagnostic.Code == MeshDiagnosticCodes.MetricMinimumSignedCellArea);
        Assert.Contains(report.Diagnostics.Events, diagnostic => diagnostic.Code == MeshDiagnosticCodes.MetricWakeCoverage);
        Assert.Contains(report.Diagnostics.Events, diagnostic => diagnostic.Code == MeshDiagnosticCodes.MetricAverageBodyTouchingCellArea);
        Assert.Contains(report.Diagnostics.Events, diagnostic => diagnostic.Code == MeshDiagnosticCodes.MetricAverageBodyCrossingLength);
        Assert.Contains(report.Diagnostics.Events, diagnostic => diagnostic.Code == MeshDiagnosticCodes.MetricSharpCornerCellCount);
        Assert.Contains(report.Diagnostics.Events, diagnostic => diagnostic.Code == MeshDiagnosticCodes.MetricVeryHighAspectRatioCellCount);
        Assert.DoesNotContain(report.Diagnostics.Errors, diagnostic => diagnostic.Code == MeshDiagnosticCodes.InvalidCellArea);
    }

    [Fact]
    public void Evaluate_rejects_mesh_with_degenerate_cells()
    {
        var evaluator = new MeshQualityEvaluator();
        var mesh = CreateDegenerateMesh();

        var report = evaluator.Evaluate(mesh, mesh.Recipe, MeshGenerationDiagnostics.Empty);

        Assert.False(report.Accepted);
        Assert.Contains(report.Diagnostics.Errors, diagnostic => diagnostic.Code == MeshDiagnosticCodes.InvalidCellArea);
    }

    [Fact]
    public void Evaluate_preserves_warning_only_layer_compression_evidence()
    {
        var evaluator = new MeshQualityEvaluator();
        var mesh = CreateTwoCellMesh();
        var preflightDiagnostics = new MeshGenerationDiagnostics(
            Events:
            [
                new MeshDiagnostic(
                    MeshDiagnosticCodes.GapLayerRelaxed,
                    MeshDiagnosticSeverity.Warning,
                    "Relaxed local layer targets.",
                    ElementId: "main",
                    RelatedElementId: "flap",
                    MeasuredValue: 0.002,
                    Threshold: 0.004)
            ],
            Errors: []);

        var report = evaluator.Evaluate(mesh, mesh.Recipe, preflightDiagnostics);

        Assert.True(report.Accepted);
        Assert.Equal(1, report.CompressedLayerCount);
        Assert.Equal(1, report.NarrowGapPairCount);
        Assert.Contains(report.Diagnostics.Events, diagnostic => diagnostic.Code == MeshDiagnosticCodes.GapLayerRelaxed);
        Assert.Contains(report.Diagnostics.Events, diagnostic =>
            diagnostic.Code == MeshDiagnosticCodes.MetricNarrowGapPairs
            && diagnostic.MeasuredValue == 1.0
            && diagnostic.Threshold == 0.0);
        Assert.Contains(report.Diagnostics.Events, diagnostic =>
            diagnostic.Code == MeshDiagnosticCodes.LayerCompressionWarning
            && diagnostic.ElementId == "main"
            && diagnostic.RelatedElementId == "flap"
            && diagnostic.MeasuredValue == 0.002
            && diagnostic.Threshold == 0.004);
        Assert.DoesNotContain(report.Diagnostics.Errors, diagnostic => diagnostic.Code == MeshDiagnosticCodes.GapLayerRelaxed);
    }

    [Fact]
    public void Evaluate_counts_wake_cells_when_region_overlaps_cell_bounds_only()
    {
        var evaluator = new MeshQualityEvaluator();
        var mesh = CreateWakeOverlapMesh();

        var report = evaluator.Evaluate(mesh, mesh.Recipe, MeshGenerationDiagnostics.Empty);

        Assert.True(report.Accepted);
        Assert.Equal(1, report.WakeCellCount);
        Assert.DoesNotContain(report.Diagnostics.Events, diagnostic => diagnostic.Code == MeshDiagnosticCodes.WakeCoverageWarning);
    }

    [Fact]
    public void Evaluate_measures_thin_boundary_layer_quad_from_face_order_without_false_corner_rejection()
    {
        var evaluator = new MeshQualityEvaluator();
        var mesh = CreateThinBoundaryLayerMesh();

        var report = evaluator.Evaluate(mesh, mesh.Recipe, MeshGenerationDiagnostics.Empty);

        Assert.True(report.Accepted);
        Assert.True(report.MinimumCornerAngleDegrees > 80.0);
        Assert.True(report.MaximumAspectRatio > 100.0);
        Assert.DoesNotContain(report.Diagnostics.Errors, diagnostic => diagnostic.Code == MeshDiagnosticCodes.CornerAngleRejected);
    }

    private static SolverMesh CreateTwoCellMesh()
    {
        var recipe = new MeshRecipeMetadata(
            MeshGenerationPreset.SolverDefault,
            new MeshWallSpacingAssumption("wall-default", 1_000_000.0, 1.0, 0.001, "Conservative"),
            1.0,
            WarningsIssued: false,
            OverrideSummary: "Preset only",
            new MeshRefinementRecipe(
                WakeRegions:
                [
                    new MeshWakeRecipeEntry("main", 0, 0.9, 0.0, 0.5, 0.2, 0.1, 0.1)
                ],
                GapRegions: [],
                DeterministicSignature: "WAKE"),
            new MeshReferenceConventions(1.0, 1.0, "ExplicitPhysicalChord", "ReferenceChordTimesUnitSpan", "CanonicalFreestreamPositiveX"));

        return new SolverMesh(
            Cells:
            [
                new SolverCell(0, [0, 1, 2, 3], SolverCellType.Fluid),
                new SolverCell(1, [1, 4, 5, 6], SolverCellType.Fluid),
            ],
            Faces:
            [
                new SolverFace(0, new SolverPoint(0.0, 0.0), new SolverPoint(1.0, 0.0), 0, null, "wall-main"),
                new SolverFace(1, new SolverPoint(1.0, 0.0), new SolverPoint(1.0, 1.0), 0, 1),
                new SolverFace(2, new SolverPoint(1.0, 1.0), new SolverPoint(0.0, 1.0), 0, null, "farfield-top"),
                new SolverFace(3, new SolverPoint(0.0, 1.0), new SolverPoint(0.0, 0.0), 0, null, "farfield-left"),
                new SolverFace(4, new SolverPoint(2.0, 0.0), new SolverPoint(2.0, 1.0), 1, null, "wake-main"),
                new SolverFace(5, new SolverPoint(2.0, 1.0), new SolverPoint(1.0, 1.0), 1, null, "farfield-top-2"),
                new SolverFace(6, new SolverPoint(1.0, 0.0), new SolverPoint(2.0, 0.0), 1, null, "farfield-bottom"),
            ],
            Boundaries:
            [
                new SolverBoundarySegment("wall-main", SolverBoundaryType.Wall, "main", [0]),
                new SolverBoundarySegment("wake-main", SolverBoundaryType.Wake, "main", [4]),
                new SolverBoundarySegment("farfield-top", SolverBoundaryType.Farfield, null, [2]),
                new SolverBoundarySegment("farfield-left", SolverBoundaryType.Farfield, null, [3]),
                new SolverBoundarySegment("farfield-top-2", SolverBoundaryType.Farfield, null, [5]),
                new SolverBoundarySegment("farfield-bottom", SolverBoundaryType.Farfield, null, [6]),
            ],
            BodyIdentities:
            [
                new SolverBodyIdentity("main", "Main", 0)
            ],
            Recipe: recipe);
    }

    private static SolverMesh CreateDegenerateMesh()
    {
        var recipe = MeshRecipeMetadata.ForAcceptedMesh(
            MeshGenerationPreset.SolverDefault,
            new MeshWallSpacingAssumption("wall-default", 1_000_000.0, 1.0, 0.001, "Conservative"),
            1.0,
            warningsIssued: false,
            overrideSummary: "Preset only",
            referenceConventions: new MeshReferenceConventions(
                1.0,
                1.0,
                "ExplicitPhysicalChord",
                "ReferenceChordTimesUnitSpan",
                "CanonicalFreestreamPositiveX"));

        return new SolverMesh(
            Cells:
            [
                new SolverCell(0, [0, 1, 2], SolverCellType.CutCell),
            ],
            Faces:
            [
                new SolverFace(0, new SolverPoint(0.0, 0.0), new SolverPoint(1.0, 0.0), 0, null, "wall-main"),
                new SolverFace(1, new SolverPoint(1.0, 0.0), new SolverPoint(2.0, 0.0), 0, null, "farfield-right"),
                new SolverFace(2, new SolverPoint(2.0, 0.0), new SolverPoint(0.0, 0.0), 0, null, "farfield-left"),
            ],
            Boundaries:
            [
                new SolverBoundarySegment("wall-main", SolverBoundaryType.Wall, "main", [0]),
                new SolverBoundarySegment("farfield-right", SolverBoundaryType.Farfield, null, [1]),
                new SolverBoundarySegment("farfield-left", SolverBoundaryType.Farfield, null, [2]),
            ],
            BodyIdentities:
            [
                new SolverBodyIdentity("main", "Main", 0)
            ],
            Recipe: recipe);
    }

    private static SolverMesh CreateWakeOverlapMesh()
    {
        var recipe = new MeshRecipeMetadata(
            MeshGenerationPreset.SolverDefault,
            new MeshWallSpacingAssumption("wall-default", 1_000_000.0, 1.0, 0.001, "Conservative"),
            1.0,
            WarningsIssued: false,
            OverrideSummary: "Preset only",
            new MeshRefinementRecipe(
                WakeRegions:
                [
                    new MeshWakeRecipeEntry("main", 0, 0.95, 0.25, 0.10, 0.10, 0.05, 0.05)
                ],
                GapRegions: [],
                DeterministicSignature: "WAKE-OVERLAP"),
            new MeshReferenceConventions(1.0, 1.0, "ExplicitPhysicalChord", "ReferenceChordTimesUnitSpan", "CanonicalFreestreamPositiveX"));

        return new SolverMesh(
            Cells:
            [
                new SolverCell(0, [0, 1, 2, 3], SolverCellType.Fluid),
            ],
            Faces:
            [
                new SolverFace(0, new SolverPoint(0.0, 0.0), new SolverPoint(2.0, 0.0), 0, null, "farfield-bottom"),
                new SolverFace(1, new SolverPoint(2.0, 0.0), new SolverPoint(2.0, 0.5), 0, null, "wake-main"),
                new SolverFace(2, new SolverPoint(2.0, 0.5), new SolverPoint(0.0, 0.5), 0, null, "farfield-top"),
                new SolverFace(3, new SolverPoint(0.0, 0.5), new SolverPoint(0.0, 0.0), 0, null, "farfield-left"),
            ],
            Boundaries:
            [
                new SolverBoundarySegment("wake-main", SolverBoundaryType.Wake, "main", [1]),
                new SolverBoundarySegment("farfield-bottom", SolverBoundaryType.Farfield, null, [0]),
                new SolverBoundarySegment("farfield-top", SolverBoundaryType.Farfield, null, [2]),
                new SolverBoundarySegment("farfield-left", SolverBoundaryType.Farfield, null, [3]),
            ],
            BodyIdentities:
            [
                new SolverBodyIdentity("main", "Main", 0)
            ],
            Recipe: recipe);
    }

    private static SolverMesh CreateThinBoundaryLayerMesh()
    {
        var recipe = MeshRecipeMetadata.ForAcceptedMesh(
            MeshGenerationPreset.SolverDefault,
            new MeshWallSpacingAssumption("wall-default", 200_000.0, 1.0, 0.00002, "Wall-resolved"),
            1.0,
            warningsIssued: false,
            overrideSummary: "Preset only",
            referenceConventions: new MeshReferenceConventions(
                1.0,
                1.0,
                "ExplicitPhysicalChord",
                "ReferenceChordTimesUnitSpan",
                "CanonicalFreestreamPositiveX"));

        return new SolverMesh(
            Cells:
            [
                new SolverCell(0, [0, 1, 2, 3], SolverCellType.BoundaryLayer),
            ],
            Faces:
            [
                new SolverFace(0, new SolverPoint(0.0, 0.0), new SolverPoint(0.025, 0.0), 0, null, "wall-main"),
                new SolverFace(1, new SolverPoint(0.025, 0.0), new SolverPoint(0.025, 0.00002), 0, null),
                new SolverFace(2, new SolverPoint(0.025, 0.00002), new SolverPoint(0.0, 0.00002), 0, null),
                new SolverFace(3, new SolverPoint(0.0, 0.00002), new SolverPoint(0.0, 0.0), 0, null),
            ],
            Boundaries:
            [
                new SolverBoundarySegment("wall-main", SolverBoundaryType.Wall, "main", [0]),
            ],
            BodyIdentities:
            [
                new SolverBodyIdentity("main", "Main", 0)
            ],
            Recipe: recipe);
    }
}
