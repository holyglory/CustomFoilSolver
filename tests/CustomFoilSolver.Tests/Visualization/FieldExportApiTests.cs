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

public sealed class FieldExportApiTests
{
    [Fact]
    public async Task ExportSingleCaseAsync_writes_vtk_and_csv_without_changing_the_standard_single_run_contract()
    {
        var solver = new CustomFoilSolverFacade();
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.FieldExportApiTests", Guid.NewGuid().ToString("N"));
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
            outputRoot: outputRoot);

        var exportResult = await solver.ExportSingleCaseAsync(request);
        var completed = Assert.IsType<FieldExportResult.Completed>(exportResult);

        Assert.True(File.Exists(completed.Artifacts.VtkPath));
        Assert.True(File.Exists(completed.Artifacts.CellCsvPath));
        Assert.True(File.Exists(completed.Artifacts.SurfaceCsvPath));
        Assert.Equal(SolveTerminalStatus.Converged, completed.AdvancedDetail.Status);
        Assert.NotNull(completed.Outputs);

        var standardResult = await solver.RunSingleAsync(new SingleCaseSolveRequest(
            request.Geometry,
            request.MeshPreset,
            request.MeshOverrides,
            request.MeshOperatingPointHint,
            request.Medium,
            request.Freestream,
            request.ModelKind,
            request.Initialization,
            request.SolverOptions));
        var standardCompleted = Assert.IsType<SingleCaseSolveResult.Completed>(standardResult);
        Assert.Equal(SolveTerminalStatus.Converged, standardCompleted.Status);
        Assert.NotNull(standardCompleted.Outputs);
        Assert.NotNull(standardCompleted.AdvancedDetail);
    }

    [Fact]
    public async Task ExportSingleCaseAsync_returns_geometry_rejected_branch_for_invalid_geometry()
    {
        var solver = new CustomFoilSolverFacade();
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.FieldExportApiTests", Guid.NewGuid().ToString("N"));
        var request = CreateBaselineRequest(LoadGeometryFixture(Path.Combine("Geometry", "Invalid", "bow-tie.dat")), null, outputRoot);

        var result = await solver.ExportSingleCaseAsync(request);

        var rejected = Assert.IsType<FieldExportResult.GeometryRejected>(result);
        Assert.False(rejected.Geometry.Accepted);
        Assert.Contains(
            rejected.Geometry.Diagnostics.Errors,
            diagnostic => diagnostic.Code == GeometryDiagnosticCodes.TopologySelfIntersection);
    }

    [Fact]
    public async Task ExportSingleCaseAsync_returns_not_converged_branch_for_non_converged_solves()
    {
        var solver = new CustomFoilSolverFacade();
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.FieldExportApiTests", Guid.NewGuid().ToString("N"));
        var request = CreateBaselineRequest(
            LoadGeometryFixture(Path.Combine("Geometry", "Corpus", "uiuc-clarky.dat")),
            solverOptions: new TurbulentFlowSolverOptions(IterationCount: 1, WarmStartIterations: 1),
            outputRoot);

        var result = await solver.ExportSingleCaseAsync(request);

        var notConverged = Assert.IsType<FieldExportResult.NotConverged>(result);
        Assert.Equal(SolveTerminalStatus.IterationLimitReached, notConverged.Status);
        Assert.Equal(notConverged.Status, notConverged.AdvancedDetail.Status);
    }

    [Fact]
    public void FieldExport_api_surface_accepts_progress_and_cancellation()
    {
        var method = typeof(ICustomFoilSolver).GetMethod(nameof(ICustomFoilSolver.ExportSingleCaseAsync));

        Assert.NotNull(method);
        Assert.Equal(typeof(IProgress<SolverProgress>), method!.GetParameters()[1].ParameterType);
        Assert.Equal(typeof(CancellationToken), method.GetParameters()[2].ParameterType);
    }

    private static SingleCaseFieldExportRequest CreateBaselineRequest(
        string rawGeometry,
        TurbulentFlowSolverOptions? solverOptions,
        string outputRoot)
    {
        return new SingleCaseFieldExportRequest(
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
            solverOptions ?? new TurbulentFlowSolverOptions(IterationCount: 1, WarmStartIterations: 1),
            outputRoot,
            ExportId: "fixture");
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
