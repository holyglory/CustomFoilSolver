using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Tests.Visualization;

public sealed class SingleCaseVisualizationApiTests
{
    [Fact]
    public async Task RunSingleVisualizationAsync_writes_visualization_bundle_without_changing_standard_single_run_contract()
    {
        var solver = new CustomFoilSolverFacade();
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.SingleCaseVisualizationApiTests", Guid.NewGuid().ToString("N"));
        var request = CreateBaselineRequest(
            LoadGeometryFixture(Path.Combine("Geometry", "Corpus", "uiuc-clarky.dat")),
            solverOptions: new TurbulentFlowSolverOptions(
                IterationCount: 1,
                WarmStartIterations: 1,
                TerminationCriteria: new TurbulentTerminationCriteria(
                    MinimumIterationsBeforeConvergence: 1,
                    MinimumIterationsBeforeStall: 1,
                    ResidualWindow: 1,
                    ForceWindow: 1,
                    ConvergedResidualRatioThreshold: 2.0,
                    StallResidualRatioThreshold: 10.0,
                    DivergedResidualRatioThreshold: 100.0,
                    ConvergedForceDeltaThreshold: 1.0)),
            outputRoot: outputRoot,
            visualization: new VisualizationRequestOptions(
                VisualizationQualityPreset.Preview,
                ColumnCountOverride: 64,
                RowCountOverride: 48));

        var result = await solver.RunSingleVisualizationAsync(request);
        var completed = Assert.IsType<SingleCaseVisualizationResult.Completed>(result);

        Assert.True(File.Exists(completed.Artifacts.JsonSummaryPath));
        Assert.True(File.Exists(completed.Artifacts.MarkdownReportPath));
        Assert.True(File.Exists(completed.Artifacts.GridCsvPath));
        Assert.True(File.Exists(completed.Artifacts.SurfaceCsvPath));
        Assert.True(File.Exists(completed.Artifacts.PressureContourPath));
        Assert.True(File.Exists(completed.Artifacts.PressureContourPngPath));
        Assert.True(File.Exists(completed.Artifacts.SpeedContourPath));
        Assert.True(File.Exists(completed.Artifacts.SpeedContourPngPath));
        Assert.True(File.Exists(completed.Artifacts.TurbulenceIntensityContourPath));
        Assert.True(File.Exists(completed.Artifacts.TurbulenceIntensityContourPngPath));
        Assert.True(File.Exists(completed.Artifacts.CpPlotPath));
        Assert.True(File.Exists(completed.Artifacts.WallShearPlotPath));
        Assert.NotNull(completed.Artifacts.Review);
        Assert.True(completed.Artifacts.Review.Passed);
        Assert.True(completed.Artifacts.Review.BodyVisibilityPassed);
        Assert.True(completed.Artifacts.Review.NearBodyCoveragePassed);
        Assert.Equal(64, completed.Quality.ColumnCount);
        Assert.Equal(48, completed.Quality.RowCount);
        Assert.Equal(64, completed.Visualization.Grid.ColumnCount);
        Assert.Equal(48, completed.Visualization.Grid.RowCount);
        Assert.NotNull(completed.Outputs);
        Assert.Equal(SolveTerminalStatus.Converged, completed.AdvancedDetail.Status);
        Assert.Contains("not yet a final contour-grade", completed.Quality.ArtifactHonestyNote, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"review\":", File.ReadAllText(completed.Artifacts.JsonSummaryPath), StringComparison.OrdinalIgnoreCase);

        var standardResult = await solver.RunSingleAsync(request.Solve);
        var standardCompleted = Assert.IsType<SingleCaseSolveResult.Completed>(standardResult);
        Assert.Equal(SolveTerminalStatus.Converged, standardCompleted.Status);
        Assert.NotNull(standardCompleted.Outputs);
        Assert.NotNull(standardCompleted.AdvancedDetail);
    }

    [Fact]
    public async Task RunSingleVisualizationAsync_returns_geometry_rejected_branch_for_invalid_geometry()
    {
        var solver = new CustomFoilSolverFacade();
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.SingleCaseVisualizationApiTests", Guid.NewGuid().ToString("N"));
        var request = CreateBaselineRequest(LoadGeometryFixture(Path.Combine("Geometry", "Invalid", "bow-tie.dat")), null, outputRoot);

        var result = await solver.RunSingleVisualizationAsync(request);

        var rejected = Assert.IsType<SingleCaseVisualizationResult.GeometryRejected>(result);
        Assert.False(rejected.Geometry.Accepted);
        Assert.Contains(
            rejected.Geometry.Diagnostics.Errors,
            diagnostic => diagnostic.Code == GeometryDiagnosticCodes.TopologySelfIntersection);
    }

    [Fact]
    public async Task RunSingleVisualizationAsync_returns_not_converged_branch_for_non_converged_solves()
    {
        var solver = new CustomFoilSolverFacade();
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.SingleCaseVisualizationApiTests", Guid.NewGuid().ToString("N"));
        var request = CreateBaselineRequest(
            LoadGeometryFixture(Path.Combine("Geometry", "Corpus", "uiuc-clarky.dat")),
            solverOptions: new TurbulentFlowSolverOptions(IterationCount: 1, WarmStartIterations: 1),
            outputRoot);

        var result = await solver.RunSingleVisualizationAsync(request);

        var notConverged = Assert.IsType<SingleCaseVisualizationResult.NotConverged>(result);
        Assert.Equal(SolveTerminalStatus.IterationLimitReached, notConverged.Status);
        Assert.Equal(VisualizationQualityPreset.Review, notConverged.Quality.Preset);
        Assert.Equal(notConverged.Status, notConverged.AdvancedDetail.Status);
    }

    [Fact]
    public void SingleCaseVisualization_api_surface_accepts_progress_and_cancellation()
    {
        var method = typeof(ICustomFoilSolver).GetMethod(nameof(ICustomFoilSolver.RunSingleVisualizationAsync));

        Assert.NotNull(method);
        Assert.Equal(typeof(IProgress<SolverProgress>), method!.GetParameters()[1].ParameterType);
        Assert.Equal(typeof(CancellationToken), method.GetParameters()[2].ParameterType);
        Assert.Equal(typeof(Task<SingleCaseVisualizationResult>), method.ReturnType);
    }

    private static SingleCaseVisualizationRequest CreateBaselineRequest(
        string rawGeometry,
        TurbulentFlowSolverOptions? solverOptions,
        string outputRoot,
        VisualizationRequestOptions? visualization = null)
    {
        var solve = new SingleCaseSolveRequest(
            new GeometryImportRequest(
                physicalReferenceChord: 1.0,
                elements:
                [
                    new GeometryElementInput("main", rawGeometry, "fixture.dat")
                ],
                sectionName: "Fixture"),
            MeshGenerationPreset.SolverDefault,
            MeshOverrides: null,
            MeshOperatingPointHint: null,
            WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air),
            new FreestreamDefinition(32.0, 4.0),
            TurbulenceModelKind.StandardKOmega,
            Initialization: null,
            solverOptions ?? new TurbulentFlowSolverOptions(IterationCount: 1, WarmStartIterations: 1));

        return new SingleCaseVisualizationRequest(
            solve,
            visualization ?? new VisualizationRequestOptions(),
            outputRoot,
            ArtifactId: "fixture");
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
