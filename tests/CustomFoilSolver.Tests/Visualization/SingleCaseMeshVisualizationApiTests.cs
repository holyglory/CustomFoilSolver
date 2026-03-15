using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Tests.Visualization;

public sealed class SingleCaseMeshVisualizationApiTests
{
    [Fact]
    public async Task ExportSingleMeshVisualizationAsync_writes_mesh_review_bundle_without_running_flow_solve()
    {
        var solver = new CustomFoilSolverFacade();
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.SingleCaseMeshVisualizationApiTests", Guid.NewGuid().ToString("N"));
        var request = new SingleCaseMeshVisualizationRequest(
            new GeometryImportRequest(
                physicalReferenceChord: 1.0,
                elements:
                [
                    new GeometryElementInput("main", LoadGeometryFixture(Path.Combine("Geometry", "Corpus", "uiuc-clarky.dat")), "fixture.dat")
                ],
                sectionName: "Fixture"),
            MeshGenerationPreset.SolverDefault,
            MeshOverrides: null,
            MeshOperatingPointHint: new MeshOperatingPointHint(ReferenceReynoldsNumber: 200_000.0, TargetWallYPlus: 0.8),
            new MeshVisualizationRequestOptions(Width: 1200, Height: 800),
            outputRoot,
            ArtifactId: "fixture");

        var result = await solver.ExportSingleMeshVisualizationAsync(request);
        var completed = Assert.IsType<SingleCaseMeshVisualizationResult.Completed>(result);

        Assert.True(File.Exists(completed.Artifacts.JsonSummaryPath));
        Assert.True(File.Exists(completed.Artifacts.MarkdownReportPath));
        Assert.True(File.Exists(completed.Artifacts.FullDomainSvgPath));
        Assert.True(File.Exists(completed.Artifacts.NearBodySvgPath));
        Assert.True(File.Exists(completed.Artifacts.BoundaryLayerSvgPath));
        Assert.True(File.Exists(completed.Artifacts.WakeGapSvgPath));
        Assert.True(File.Exists(completed.Artifacts.QualityOverlaySvgPath));
        Assert.True(completed.Summary.CellCount > 0);
        Assert.True(completed.Summary.FaceCount > 0);
        Assert.Contains("<svg", File.ReadAllText(completed.Artifacts.NearBodySvgPath), StringComparison.Ordinal);
        Assert.Contains("Near Body", File.ReadAllText(completed.Artifacts.NearBodySvgPath), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportSingleMeshVisualizationAsync_returns_geometry_rejected_branch_for_invalid_geometry()
    {
        var solver = new CustomFoilSolverFacade();
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.SingleCaseMeshVisualizationApiTests", Guid.NewGuid().ToString("N"));
        var request = new SingleCaseMeshVisualizationRequest(
            new GeometryImportRequest(
                physicalReferenceChord: 1.0,
                elements:
                [
                    new GeometryElementInput("main", LoadGeometryFixture(Path.Combine("Geometry", "Invalid", "bow-tie.dat")), "fixture.dat")
                ],
                sectionName: "Invalid fixture"),
            MeshGenerationPreset.SolverDefault,
            MeshOverrides: null,
            MeshOperatingPointHint: null,
            new MeshVisualizationRequestOptions(),
            outputRoot,
            ArtifactId: "invalid");

        var result = await solver.ExportSingleMeshVisualizationAsync(request);

        var rejected = Assert.IsType<SingleCaseMeshVisualizationResult.GeometryRejected>(result);
        Assert.False(rejected.Geometry.Accepted);
        Assert.Contains(
            rejected.Geometry.Diagnostics.Errors,
            diagnostic => diagnostic.Code == GeometryDiagnosticCodes.TopologySelfIntersection);
    }

    [Fact]
    public void SingleCaseMeshVisualization_api_surface_accepts_progress_and_cancellation()
    {
        var method = typeof(ICustomFoilSolver).GetMethod(nameof(ICustomFoilSolver.ExportSingleMeshVisualizationAsync));

        Assert.NotNull(method);
        Assert.Equal(typeof(IProgress<SolverProgress>), method!.GetParameters()[1].ParameterType);
        Assert.Equal(typeof(CancellationToken), method.GetParameters()[2].ParameterType);
        Assert.Equal(typeof(Task<SingleCaseMeshVisualizationResult>), method.ReturnType);
    }

    private static string LoadGeometryFixture(string relativePath)
    {
        return File.ReadAllText(Path.Combine(GeometryFixtureRoot(), relativePath));
    }

    private static string GeometryFixtureRoot()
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
}
