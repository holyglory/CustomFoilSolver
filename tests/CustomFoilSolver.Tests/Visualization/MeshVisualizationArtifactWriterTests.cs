using CustomFoilSolver.Contracts;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Visualization;

namespace CustomFoilSolver.Tests.Visualization;

public sealed class MeshVisualizationArtifactWriterTests
{
    [Fact]
    public void MeshVisualizationArtifactWriter_writes_svg_review_bundle_and_summary()
    {
        var writer = new MeshVisualizationArtifactWriter();
        var mesh = CreateMesh();
        var result = new MeshGenerationResult(
            Accepted: true,
            Mesh: mesh,
            Recipe: mesh.Recipe,
            Diagnostics: MeshGenerationDiagnostics.Empty);
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.MeshVisualizationArtifactWriterTests", Guid.NewGuid().ToString("N"));

        var bundle = writer.Write(
            mesh,
            result,
            new MeshVisualizationRequestOptions(Width: 1100, Height: 760),
            outputRoot,
            "mesh-review-fixture");

        Assert.True(File.Exists(bundle.Artifacts.JsonSummaryPath));
        Assert.True(File.Exists(bundle.Artifacts.MarkdownReportPath));
        Assert.True(File.Exists(bundle.Artifacts.FullDomainSvgPath));
        Assert.True(File.Exists(bundle.Artifacts.NearBodySvgPath));
        Assert.True(File.Exists(bundle.Artifacts.BoundaryLayerSvgPath));
        Assert.True(File.Exists(bundle.Artifacts.WakeGapSvgPath));
        Assert.True(File.Exists(bundle.Artifacts.QualityOverlaySvgPath));

        var json = File.ReadAllText(bundle.Artifacts.JsonSummaryPath);
        var markdown = File.ReadAllText(bundle.Artifacts.MarkdownReportPath);
        var fullDomain = File.ReadAllText(bundle.Artifacts.FullDomainSvgPath);
        var quality = File.ReadAllText(bundle.Artifacts.QualityOverlaySvgPath);

        Assert.Contains("\"accepted\": true", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"cellCount\": 2", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"cutCellCount\": 0", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"nearBodyCutCellFraction\": 0", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Mesh Review", markdown, StringComparison.Ordinal);
        Assert.Contains("Near-Body Cut-Cell Fraction", markdown, StringComparison.Ordinal);
        Assert.Contains("mesh-quality-overlay", markdown, StringComparison.Ordinal);
        Assert.Contains("<svg", fullDomain, StringComparison.Ordinal);
        Assert.Contains("Full Domain", fullDomain, StringComparison.Ordinal);
        Assert.Contains("<polygon", fullDomain, StringComparison.Ordinal);
        Assert.Contains("Quality Overlay", quality, StringComparison.Ordinal);
        Assert.Equal(2, bundle.Summary.CellCount);
        Assert.Equal(7, bundle.Summary.FaceCount);
        Assert.Equal(1, bundle.Summary.BodyCount);
    }

    private static SolverMesh CreateMesh()
    {
        var recipe = new MeshRecipeMetadata(
            MeshGenerationPreset.SolverDefault,
            new MeshWallSpacingAssumption(
                AssumptionId: "mesh-review-test",
                ReferenceReynoldsNumber: 1_000_000.0,
                TargetWallYPlus: 0.8,
                FirstLayerHeight: 2.5e-5,
                Notes: "Synthetic review mesh"),
            ReferenceChord: 1.0,
            WarningsIssued: false,
            OverrideSummary: "Preset only",
            Refinement: new MeshRefinementRecipe(
                [
                    new MeshWakeRecipeEntry(
                        BodyId: "main",
                        InputOrder: 0,
                        OriginX: 1.0,
                        OriginY: 0.0,
                        Length: 1.25,
                        HalfWidth: 0.25,
                        StreamwiseCellSize: 0.05,
                        CrossStreamCellSize: 0.05)
                ],
                [],
                "synthetic-wake"),
            ReferenceConventions: new MeshReferenceConventions(
                ReferenceArea: 1.0,
                UnitSpan: 1.0,
                ChordSource: "ExplicitPhysicalChord",
                AreaConvention: "ReferenceChordTimesUnitSpan",
                AxisConvention: "FreestreamAxes"));

        return new SolverMesh(
            Cells:
            [
                new SolverCell(0, [0, 1, 2, 3], SolverCellType.BoundaryLayer),
                new SolverCell(1, [2, 4, 5, 6], SolverCellType.Fluid),
            ],
            Faces:
            [
                new SolverFace(0, new SolverPoint(0.0, 0.0), new SolverPoint(1.0, 0.0), 0, null, "wall-main"),
                new SolverFace(1, new SolverPoint(1.0, 0.0), new SolverPoint(1.0, 0.20), 0, null, "farfield-right-lower"),
                new SolverFace(2, new SolverPoint(1.0, 0.20), new SolverPoint(0.0, 0.20), 0, 1),
                new SolverFace(3, new SolverPoint(0.0, 0.20), new SolverPoint(0.0, 0.0), 0, null, "farfield-left-lower"),
                new SolverFace(4, new SolverPoint(1.0, 0.20), new SolverPoint(1.0, 1.0), 1, null, "farfield-right-upper"),
                new SolverFace(5, new SolverPoint(1.0, 1.0), new SolverPoint(0.0, 1.0), 1, null, "farfield-top"),
                new SolverFace(6, new SolverPoint(0.0, 1.0), new SolverPoint(0.0, 0.20), 1, null, "farfield-left-upper"),
            ],
            Boundaries:
            [
                new SolverBoundarySegment("wall-main", SolverBoundaryType.Wall, "main", [0]),
                new SolverBoundarySegment("farfield-right-lower", SolverBoundaryType.Farfield, null, [1]),
                new SolverBoundarySegment("farfield-left-lower", SolverBoundaryType.Farfield, null, [3]),
                new SolverBoundarySegment("farfield-right-upper", SolverBoundaryType.Farfield, null, [4]),
                new SolverBoundarySegment("farfield-top", SolverBoundaryType.Farfield, null, [5]),
                new SolverBoundarySegment("farfield-left-upper", SolverBoundaryType.Farfield, null, [6]),
            ],
            BodyIdentities: [new SolverBodyIdentity("main", "Main element", 0)],
            Recipe: recipe);
    }
}
