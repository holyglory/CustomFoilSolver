using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Diagnostics;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Tests;

public sealed class SingleCaseSolveAsyncTests
{
    [Fact]
    public async Task RunSingleAsync_returns_completed_branch_for_accepted_raw_selig_input()
    {
        var solver = new CustomFoilSolverFacade();
        var request = CreateBaselineRequest(
            LoadGeometryFixture(Path.Combine("Geometry", "Corpus", "uiuc-clarky.dat")),
            solverOptions: new TurbulentFlowSolverOptions(IterationCount: 1, WarmStartIterations: 1));

        var result = await solver.RunSingleAsync(request);

        var completed = Assert.IsType<SingleCaseSolveResult.Completed>(result);
        Assert.Equal(SolveTerminalStatus.IterationLimitReached, completed.Status);
        Assert.Null(completed.Outputs);
        Assert.NotNull(completed.AdvancedDetail);
        Assert.Equal(completed.Status, completed.AdvancedDetail!.Status);
        Assert.NotEmpty(completed.AdvancedDetail.Evidence.ResidualHistory);
    }

    [Fact]
    public async Task RunSingleAsync_returns_geometry_rejected_branch_for_invalid_geometry()
    {
        var solver = new CustomFoilSolverFacade();
        var request = CreateBaselineRequest(LoadGeometryFixture(Path.Combine("Geometry", "Invalid", "bow-tie.dat")));

        var result = await solver.RunSingleAsync(request);

        var rejected = Assert.IsType<SingleCaseSolveResult.GeometryRejected>(result);
        Assert.False(rejected.Geometry.Accepted);
        Assert.Contains(
            rejected.Geometry.Diagnostics.Errors,
            diagnostic => diagnostic.Code == GeometryDiagnosticCodes.TopologySelfIntersection);
    }

    [Fact]
    public async Task RunSingleAsync_returns_mesh_rejected_branch_for_unsafe_mesh_override()
    {
        var solver = new CustomFoilSolverFacade();
        var request = CreateBaselineRequest(
            LoadGeometryFixture(Path.Combine("Geometry", "Corpus", "uiuc-clarky.dat")),
            meshOverrides: new MeshGenerationOverrides(FarfieldRadiusInReferenceChords: 5.0));

        var result = await solver.RunSingleAsync(request);

        var rejected = Assert.IsType<SingleCaseSolveResult.MeshRejected>(result);
        Assert.False(rejected.Mesh.Accepted);
        Assert.Contains(
            rejected.Mesh.Diagnostics.Errors,
            diagnostic => diagnostic.Code == MeshDiagnosticCodes.UnsafeOverrideRejected);
    }

    [Fact]
    public async Task RunSingleAsync_returns_case_rejected_branch_for_invalid_medium_inputs()
    {
        var solver = new CustomFoilSolverFacade();
        var invalidMedium = WorkingMediumDefinition.Custom(
            "Broken medium",
            densityKilogramsPerCubicMeter: -1.0,
            dynamicViscosityPascalSeconds: 1.0e-5,
            referenceSpeedOfSoundMetersPerSecond: 340.0);
        var request = CreateBaselineRequest(
            LoadGeometryFixture(Path.Combine("Geometry", "Corpus", "uiuc-clarky.dat")),
            medium: invalidMedium);

        var result = await solver.RunSingleAsync(request);

        var rejected = Assert.IsType<SingleCaseSolveResult.CaseRejected>(result);
        Assert.False(rejected.Preflight.Accepted);
        Assert.Contains(
            rejected.Preflight.Diagnostics.Errors,
            diagnostic => diagnostic.Code == CaseDiagnosticCodes.MediumDensityInvalid);
    }

    [Fact]
    public async Task RunSingleAsync_throws_operation_canceled_exception_when_meshing_is_canceled()
    {
        var solver = new CustomFoilSolverFacade();
        using var cancellationSource = new CancellationTokenSource();
        var request = CreateBaselineRequest(
            LoadGeometryFixture(Path.Combine("Geometry", "Corpus", "uiuc-clarky.dat")));
        var progress = new CallbackProgress<SolverProgress>(update =>
        {
            if (update.Stage == SolverProgressStage.GeneratingMesh)
            {
                cancellationSource.Cancel();
            }
        });

        await Assert.ThrowsAsync<OperationCanceledException>(() => solver.RunSingleAsync(
            request,
            progress,
            cancellationSource.Token));
    }

    [Fact]
    public async Task RunSingleAsync_throws_operation_canceled_exception_when_solving_is_canceled()
    {
        var solver = new CustomFoilSolverFacade();
        using var cancellationSource = new CancellationTokenSource();
        var request = CreateBaselineRequest(
            LoadGeometryFixture(Path.Combine("Geometry", "Corpus", "uiuc-clarky.dat")),
            solverOptions: new TurbulentFlowSolverOptions(IterationCount: 8, WarmStartIterations: 4));
        var progress = new CallbackProgress<SolverProgress>(update =>
        {
            if (update.Stage == SolverProgressStage.Solving)
            {
                cancellationSource.Cancel();
            }
        });

        await Assert.ThrowsAsync<OperationCanceledException>(() => solver.RunSingleAsync(
            request,
            progress,
            cancellationSource.Token));
    }

    [Fact]
    public void SingleCaseSolveRequest_composes_existing_leaf_contracts_and_freezes_host_signature()
    {
        var geometry = new GeometryImportRequest(
            physicalReferenceChord: 1.0,
            elements:
            [
                new GeometryElementInput(
                    "main",
                    "Unit test foil\n1.0 0.0\n0.5 0.1\n0.0 0.0\n0.5 -0.1\n1.0 0.0",
                    "unit-test.dat")
            ],
            sectionName: "Unit test");
        var medium = WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air);
        var freestream = new FreestreamDefinition(32.0, 4.0);
        var initialization = TurbulenceInitializationPolicy.Explicit(0.02, 0.05);
        var options = new TurbulentFlowSolverOptions(IterationCount: 12, RelaxationFactor: 0.4, WarmStartIterations: 2);
        var request = new SingleCaseSolveRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(TargetSurfacePointsPerBody: 180),
            new MeshOperatingPointHint(1_200_000.0, 1.0),
            medium,
            freestream,
            TurbulenceModelKind.SstKOmega,
            initialization,
            options);

        Assert.Same(geometry, request.Geometry);
        Assert.Equal(MeshGenerationPreset.SolverDefault, request.MeshPreset);
        Assert.Equal(180, request.MeshOverrides!.TargetSurfacePointsPerBody);
        Assert.Equal(1_200_000.0, request.MeshOperatingPointHint!.ReferenceReynoldsNumber);
        Assert.Same(medium, request.Medium);
        Assert.Same(freestream, request.Freestream);
        Assert.Equal(TurbulenceModelKind.SstKOmega, request.ModelKind);
        Assert.Same(initialization, request.Initialization);
        Assert.Same(options, request.SolverOptions);
    }

    [Fact]
    public void Completed_single_case_result_keeps_host_friendly_status_with_optional_advanced_detail()
    {
        var completed = new SingleCaseSolveResult.Completed(
            SolveTerminalStatus.Converged,
            Outputs: null,
            Warnings: [],
            AdvancedDetail: null);

        Assert.Equal(SolveTerminalStatus.Converged, completed.Status);
        Assert.Null(completed.AdvancedDetail);
        Assert.Empty(completed.Warnings);
    }

    [Fact]
    public void Facade_interface_accepts_progress_and_cancellation_from_day_one()
    {
        var method = typeof(ICustomFoilSolver).GetMethod(nameof(ICustomFoilSolver.RunSingleAsync));

        Assert.NotNull(method);
        Assert.Equal(typeof(IProgress<SolverProgress>), method!.GetParameters()[1].ParameterType);
        Assert.Equal(typeof(CancellationToken), method.GetParameters()[2].ParameterType);
    }

    private static SingleCaseSolveRequest CreateBaselineRequest(
        string rawGeometry,
        WorkingMediumDefinition? medium = null,
        MeshGenerationOverrides? meshOverrides = null,
        TurbulentFlowSolverOptions? solverOptions = null)
    {
        return new SingleCaseSolveRequest(
            new GeometryImportRequest(
                physicalReferenceChord: 1.0,
                elements:
                [
                    new GeometryElementInput(
                        "main",
                        rawGeometry,
                        "fixture.dat")
                ],
                sectionName: "Fixture"),
            MeshGenerationPreset.SolverDefault,
            meshOverrides,
            MeshOperatingPointHint: null,
            medium ?? WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air),
            new FreestreamDefinition(32.0, 4.0),
            TurbulenceModelKind.StandardKOmega,
            Initialization: null,
            solverOptions ?? new TurbulentFlowSolverOptions(IterationCount: 1, WarmStartIterations: 1));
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

    private sealed class CallbackProgress<T>(Action<T> callback) : IProgress<T>
    {
        private readonly Action<T> callback = callback ?? throw new ArgumentNullException(nameof(callback));

        public void Report(T value)
        {
            callback(value);
        }
    }
}
