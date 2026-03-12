using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Surface;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Tests;

public sealed class PolarSweepAsyncTests
{
    [Fact]
    public async Task RunPolarAsync_returns_completed_result_when_all_points_converge()
    {
        var solver = new TestCustomFoilSolverFacade((request, _, _, _) => CreateConvergedOutcome(request.Case.Freestream.AngleOfAttackDegrees));
        var request = CreateBaselineRequest([-2.0, 4.0]);

        var result = await solver.RunPolarAsync(request);

        var completed = Assert.IsType<PolarSweepRunResult.Completed>(result);
        Assert.Equal(2, completed.Points.Count);
        Assert.Equal([-2.0, 4.0], completed.Points.Select(point => point.Point.AngleOfAttackDegrees).ToArray());
        Assert.All(completed.Points, point => Assert.Equal(1.0, point.Outputs.ReferenceArea));
    }

    [Fact]
    public async Task RunPolarAsync_returns_aborted_result_for_first_non_success_runtime_point()
    {
        var solver = new TestCustomFoilSolverFacade((request, _, _, _) =>
        {
            return request.Case.Freestream.AngleOfAttackDegrees < 0.0
                ? CreateConvergedOutcome(request.Case.Freestream.AngleOfAttackDegrees)
                : CreateStalledOutcome(request.Case.Freestream.AngleOfAttackDegrees);
        });
        var request = CreateBaselineRequest([-2.0, 4.0]);

        var result = await solver.RunPolarAsync(request);

        var aborted = Assert.IsType<PolarSweepRunResult.Aborted>(result);
        Assert.NotNull(aborted.FailedPoint);
        Assert.Equal(1, aborted.FailedPoint!.PointIndex);
        Assert.Equal(4.0, aborted.FailedPoint.AngleOfAttackDegrees);
        var failure = Assert.IsType<SingleCaseSolveResult.Completed>(aborted.Failure);
        Assert.Equal(SolveTerminalStatus.Stalled, failure.Status);
    }

    [Fact]
    public async Task RunPolarAsync_returns_aborted_result_for_rejected_setup_before_point_loop()
    {
        var solver = new CustomFoilSolverFacade();
        var request = new PolarSweepRequest(
            CreateGeometryRequest(LoadGeometryFixture(Path.Combine("Geometry", "Corpus", "uiuc-clarky.dat"))),
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(FarfieldRadiusInReferenceChords: 5.0),
            MeshOperatingPointHint: null,
            WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air),
            SpeedMetersPerSecond: 32.0,
            AnglesOfAttackDegrees: [-2.0, 4.0],
            TurbulenceModelKind.StandardKOmega,
            Initialization: null,
            SolverOptions: new TurbulentFlowSolverOptions(IterationCount: 1, WarmStartIterations: 1));

        var result = await solver.RunPolarAsync(request);

        var aborted = Assert.IsType<PolarSweepRunResult.Aborted>(result);
        Assert.Null(aborted.FailedPoint);
        Assert.IsType<SingleCaseSolveResult.MeshRejected>(aborted.Failure);
    }

    [Fact]
    public async Task RunPolarAsync_throws_operation_canceled_exception_when_point_solving_is_canceled()
    {
        using var cancellationSource = new CancellationTokenSource();
        var solver = new TestCustomFoilSolverFacade((request, _, _, cancellationToken) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return CreateConvergedOutcome(request.Case.Freestream.AngleOfAttackDegrees);
        });
        var request = CreateBaselineRequest([-2.0, 4.0]);
        var progress = new CallbackProgress<SolverProgress>(update =>
        {
            if (update.Stage == SolverProgressStage.Solving && update.SweepPointIndex == 0)
            {
                cancellationSource.Cancel();
            }
        });

        await Assert.ThrowsAsync<OperationCanceledException>(() => solver.RunPolarAsync(
            request,
            progress,
            cancellationSource.Token));
    }

    private static PolarSweepRequest CreateBaselineRequest(IReadOnlyList<double> angles)
    {
        return new PolarSweepRequest(
            CreateGeometryRequest(LoadGeometryFixture(Path.Combine("Geometry", "Corpus", "uiuc-clarky.dat"))),
            MeshGenerationPreset.SolverDefault,
            MeshOverrides: null,
            MeshOperatingPointHint: null,
            WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air),
            SpeedMetersPerSecond: 32.0,
            AnglesOfAttackDegrees: angles,
            TurbulenceModelKind.StandardKOmega,
            Initialization: null,
            SolverOptions: new TurbulentFlowSolverOptions(IterationCount: 1, WarmStartIterations: 1));
    }

    private static GeometryImportRequest CreateGeometryRequest(string rawGeometry)
    {
        return new GeometryImportRequest(
            physicalReferenceChord: 1.0,
            elements:
            [
                new GeometryElementInput("main", rawGeometry, "fixture.dat"),
            ],
            sectionName: "Fixture");
    }

    private static SingleRunOutcome CreateConvergedOutcome(double angleOfAttackDegrees)
    {
        return new SingleRunOutcome(
            SolveTerminalStatus.Converged,
            new SingleRunResult(
                Lift: 0.1 + angleOfAttackDegrees,
                Drag: 0.01,
                Cx: 0.02,
                Cy: 0.3,
                ReferenceArea: 1.0,
                CpByBody:
                [
                    new SurfacePressureSeries("main", "Main", 0, [new SurfacePressurePoint(0.25, 0.05, -0.4)])
                ],
                Warnings: [],
                new SingleRunMetadata(TurbulenceModelKind.StandardKOmega, "test-model")),
            CreateEvidence(SolveTerminalStatus.Converged, "ResidualAndForceWindowSatisfied"),
            CreateProvenance(angleOfAttackDegrees),
            Warnings: []);
    }

    private static SingleRunOutcome CreateStalledOutcome(double angleOfAttackDegrees)
    {
        return new SingleRunOutcome(
            SolveTerminalStatus.Stalled,
            Outputs: null,
            CreateEvidence(SolveTerminalStatus.Stalled, "ResidualPlateau"),
            CreateProvenance(angleOfAttackDegrees),
            Warnings:
            [
                new CaseValidationDiagnostic(
                    CaseDiagnosticCodes.MachLimitExceededWarning,
                    CaseDiagnosticSeverity.Warning,
                    "Stalled test warning.")
            ]);
    }

    private static SingleRunEvidence CreateEvidence(SolveTerminalStatus status, string reasonCode)
    {
        return new SingleRunEvidence(
            [
                new SingleRunResidualSample(1, 1.0e-2, 1.0e-2, 0.0, 1.0e-2, 1.0e-2, 1.0e-4, 1.0, 1.0)
            ],
            [
                new SingleRunForceSample(1, 0.02, 0.3, 0.3, 0.02, 0.02, 0.3)
            ],
            new SingleRunTerminationEvidence(
                status,
                reasonCode,
                ResidualWindow: 3,
                ForceWindow: 3,
                MinimumIterationsSatisfied: true,
                ResidualImprovementRatio: status == SolveTerminalStatus.Converged ? 0.01 : 1.0,
                MaximumRecentForceDelta: status == SolveTerminalStatus.Converged ? 1.0e-4 : 0.2,
                RunawayGrowthRatio: null,
                TriggerIteration: 1));
    }

    private static SingleRunProvenance CreateProvenance(double angleOfAttackDegrees)
    {
        return new SingleRunProvenance(
            new SingleRunMediumProvenance("Air", WorkingMediumPreset.Air, 1.225, 1.7894e-5, 340.0),
            new SingleRunOperatingConditionsProvenance(32.0, angleOfAttackDegrees, 0.094, 0.30, OperatingEnvelopeStatus.Accepted, 2_190_000.0),
            new SingleRunMeshProvenance(
                MeshGenerationPreset.SolverDefault,
                1.0,
                WarningsIssued: false,
                OverrideSummary: "Preset only",
                new SingleRunWallSpacingProvenance("wall-default", 1_000_000.0, 1.0, 0.001, "Conservative")),
            new SingleRunReferenceConventions(1.0, 1.0, "ExplicitPhysicalChord", "ReferenceChordTimesUnitSpan", "CanonicalFreestreamPositiveX"),
            new SingleRunTurbulenceProvenance(TurbulenceModelKind.StandardKOmega, "test-model"),
            IterationCap: 8);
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

    private sealed class TestCustomFoilSolverFacade(
        Func<TurbulentRunRequest, ControlVolumeMesh, TurbulentFlowSolverOptions?, CancellationToken, SingleRunOutcome> runSingle)
        : CustomFoilSolverFacade
    {
        private readonly Func<TurbulentRunRequest, ControlVolumeMesh, TurbulentFlowSolverOptions?, CancellationToken, SingleRunOutcome> runSingle =
            runSingle ?? throw new ArgumentNullException(nameof(runSingle));

        protected override SingleRunOutcome RunPreparedSingle(
            TurbulentRunRequest request,
            ControlVolumeMesh topology,
            TurbulentFlowSolverOptions? options,
            CancellationToken cancellationToken)
        {
            return runSingle(request, topology, options, cancellationToken);
        }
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
