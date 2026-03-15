using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;

namespace CustomFoilSolver.Tests.Visualization;

public sealed class MeshVisualizationContractTests
{
    [Fact]
    public void MeshVisualizationRequestOptions_defaults_to_review_friendly_svg_settings()
    {
        var options = new MeshVisualizationRequestOptions();

        Assert.Equal(1400, options.Width);
        Assert.Equal(900, options.Height);
        Assert.True(options.ShowCellFill);
        Assert.True(options.ShowFaceWireframe);
        Assert.True(options.ShowBoundaryLabels);
        Assert.True(options.ShowQualityOverlay);
    }

    [Fact]
    public void SingleCaseMeshVisualizationRequest_wraps_geometry_and_output_root()
    {
        var request = new SingleCaseMeshVisualizationRequest(
            new GeometryImportRequest(
                physicalReferenceChord: 1.0,
                elements:
                [
                    new GeometryElementInput("main", "Clark Y\n1.0 0.0\n0.5 0.1\n0.0 0.0\n0.5 -0.1\n1.0 0.0", "fixture.dat")
                ],
                sectionName: "Fixture"),
            MeshGenerationPreset.SolverDefault,
            MeshOverrides: null,
            MeshOperatingPointHint: null,
            new MeshVisualizationRequestOptions(Width: 900, Height: 640),
            OutputRoot: "D:\\mesh-review-output",
            ArtifactId: "fixture-mesh");

        Assert.Equal(MeshGenerationPreset.SolverDefault, request.MeshPreset);
        Assert.Equal(900, request.Visualization.Width);
        Assert.Equal(640, request.Visualization.Height);
        Assert.Equal("D:\\mesh-review-output", request.OutputRoot);
        Assert.Equal("fixture-mesh", request.ArtifactId);
    }
}
