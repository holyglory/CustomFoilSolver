using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Physics;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Turbulence;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Tests;

public sealed class PolarSweepAsyncTests
{
    [Fact]
    public async Task RunPolarAsync_returns_request_order_points_when_execution_is_sorted_and_all_points_converge()
    {
        var invocations = new List<SolveInvocation>();
        var solver = new TestCustomFoilSolverFacade((request, topology, _, warmStartSeed, _) =>
        {
            invocations.Add(new SolveInvocation(
                request.Case.Freestream.AngleOfAttackDegrees,
                warmStartSeed?.SourceAngleOfAttackDegrees));
            return CreateSolveState(
                request,
                topology,
                SolveTerminalStatus.Converged,
                responseBias: request.Case.Freestream.AngleOfAttackDegrees);
        });
        var request = CreateBaselineRequest([4.0, -2.0]);

        var result = await solver.RunPolarAsync(request);

        Assert.True(result.SetupAccepted);
        Assert.Equal([4.0, -2.0], result.Points.Select(point => point.Point.AngleOfAttackDegrees).ToArray());
        Assert.All(result.Points, point => Assert.Equal(PolarSweepPointStatus.Converged, point.Status));
        Assert.Equal([1, 0], result.Points.Select(point => point.Execution.FirstExecutionIndex).ToArray());
        Assert.True(result.Points[0].Execution.WarmStartAttempted);
        Assert.False(result.Points[1].Execution.WarmStartAttempted);
        Assert.NotNull(result.Polar);
        Assert.Equal(
            [PolarSweepPolarPointSourceKind.Converged, PolarSweepPolarPointSourceKind.Converged],
            result.Polar!.Points.Select(point => point.SourceKind).ToArray());
        var firstPathDependence = Assert.IsType<PolarSweepPathDependenceCheck>(result.Points[0].PathDependence);
        Assert.False(firstPathDependence.WarningIssued);
        Assert.Equal([-2.0, 4.0, 4.0], invocations.Select(entry => entry.AngleOfAttackDegrees).ToArray());
        Assert.Equal([-2.0], invocations.Where(entry => entry.WarmStartSourceAngleDegrees is not null).Select(entry => entry.WarmStartSourceAngleDegrees!.Value).ToArray());
    }

    [Fact]
    public async Task RunPolarAsync_retains_failed_points_and_continues_from_the_last_converged_seed()
    {
        var invocations = new List<SolveInvocation>();
        var solver = new TestCustomFoilSolverFacade((request, topology, _, warmStartSeed, _) =>
        {
            invocations.Add(new SolveInvocation(
                request.Case.Freestream.AngleOfAttackDegrees,
                warmStartSeed?.SourceAngleOfAttackDegrees));

            return request.Case.Freestream.AngleOfAttackDegrees switch
            {
                -2.0 => CreateSolveState(request, topology, SolveTerminalStatus.Converged, responseBias: -2.0),
                4.0 => CreateSolveState(request, topology, SolveTerminalStatus.Stalled, responseBias: 4.0),
                8.0 when warmStartSeed is not null => CreateSolveState(request, topology, SolveTerminalStatus.Converged, responseBias: 12.0),
                8.0 => CreateSolveState(request, topology, SolveTerminalStatus.Converged, responseBias: 8.0),
                _ => throw new InvalidOperationException("Unexpected test point."),
            };
        });
        var request = CreateBaselineRequest([4.0, -2.0, 8.0]);

        var result = await solver.RunPolarAsync(request);

        Assert.True(result.SetupAccepted);
        Assert.Equal(
            [PolarSweepPointStatus.Stalled, PolarSweepPointStatus.Converged, PolarSweepPointStatus.Converged],
            result.Points.Select(point => point.Status).ToArray());
        Assert.Equal([1, 0, 3], result.Points.Select(point => point.Execution.FirstExecutionIndex).ToArray());
        Assert.True(result.Points[0].Execution.RetriedCold);
        Assert.Equal(1, result.Points[2].Execution.InitialWarmStartSourcePointIndex);
        Assert.Equal(0, result.Points[2].Execution.InitialWarmStartSourceExecutionIndex);
        Assert.Null(result.Points[0].Outputs);
        Assert.NotNull(result.Polar);
        Assert.Equal(
            [PolarSweepPolarPointSourceKind.Interpolated, PolarSweepPolarPointSourceKind.Converged, PolarSweepPolarPointSourceKind.Converged],
            result.Polar!.Points.Select(point => point.SourceKind).ToArray());
        var trailingPathDependence = Assert.IsType<PolarSweepPathDependenceCheck>(result.Points[2].PathDependence);
        Assert.True(trailingPathDependence.WarningIssued);
        Assert.NotNull(trailingPathDependence.DeltaCx);
        Assert.NotNull(trailingPathDependence.DeltaCy);
        Assert.Equal([-2.0, 4.0, 4.0, 8.0, 8.0], invocations.Select(entry => entry.AngleOfAttackDegrees).ToArray());
        Assert.Equal([-2.0, -2.0], invocations.Where(entry => entry.WarmStartSourceAngleDegrees is not null).Select(entry => entry.WarmStartSourceAngleDegrees!.Value).ToArray());
    }

    [Fact]
    public async Task RunPolarAsync_retries_a_warm_started_failure_cold_when_policy_allows()
    {
        var attemptCounts = new Dictionary<double, int>();
        var invocations = new List<SolveInvocation>();
        var solver = new TestCustomFoilSolverFacade((request, topology, _, warmStartSeed, _) =>
        {
            var angle = request.Case.Freestream.AngleOfAttackDegrees;
            attemptCounts[angle] = attemptCounts.TryGetValue(angle, out var count) ? count + 1 : 1;
            invocations.Add(new SolveInvocation(angle, warmStartSeed?.SourceAngleOfAttackDegrees));

            if (angle == -2.0)
            {
                return CreateSolveState(request, topology, SolveTerminalStatus.Converged, responseBias: -2.0);
            }

            return warmStartSeed is not null && attemptCounts[angle] == 1
                ? CreateSolveState(request, topology, SolveTerminalStatus.Stalled, responseBias: 4.0)
                : CreateSolveState(request, topology, SolveTerminalStatus.Converged, responseBias: 4.5);
        });
        var request = CreateBaselineRequest([-2.0, 4.0]);

        var result = await solver.RunPolarAsync(request);

        Assert.True(result.SetupAccepted);
        Assert.Equal([PolarSweepPointStatus.Converged, PolarSweepPointStatus.Converged], result.Points.Select(point => point.Status).ToArray());
        Assert.Equal(2, result.Points[1].Execution.AttemptCount);
        Assert.True(result.Points[1].Execution.WarmStartAttempted);
        Assert.True(result.Points[1].Execution.RetriedCold);
        Assert.Equal(2, result.Points[1].Execution.FinalExecutionIndex);
        Assert.NotNull(result.Polar);
        Assert.All(result.Polar!.Points, point => Assert.Equal(PolarSweepPolarPointSourceKind.Converged, point.SourceKind));
        Assert.IsType<PolarSweepPathDependenceCheck>(result.Points[1].PathDependence);
        Assert.Equal(
            [(-2.0, null as double?), (4.0, -2.0), (4.0, null as double?), (4.0, null as double?)],
            invocations.Select(entry => (entry.AngleOfAttackDegrees, entry.WarmStartSourceAngleDegrees)).ToArray());
    }

    [Fact]
    public async Task RunPolarAsync_returns_setup_failure_for_rejected_setup_before_point_loop()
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

        Assert.False(result.SetupAccepted);
        Assert.Empty(result.Points);
        Assert.IsType<SingleCaseSolveResult.MeshRejected>(result.SetupFailure);
        Assert.Null(result.Polar);
    }

    [Fact]
    public async Task RunPolarAsync_throws_operation_canceled_exception_when_point_solving_is_canceled()
    {
        using var cancellationSource = new CancellationTokenSource();
        var solver = new TestCustomFoilSolverFacade((request, topology, _, _, cancellationToken) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return CreateSolveState(
                request,
                topology,
                SolveTerminalStatus.Converged,
                responseBias: request.Case.Freestream.AngleOfAttackDegrees);
        });
        var request = CreateBaselineRequest([-2.0, 4.0]);
        var progress = new CallbackProgress<SolverProgress>(update =>
        {
            if (update.Stage == SolverProgressStage.Solving && update.SweepExecutionIndex == 0)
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

    private static TurbulentSolveState CreateSolveState(
        TurbulentRunRequest request,
        ControlVolumeMesh topology,
        SolveTerminalStatus status,
        double responseBias,
        IReadOnlyList<CaseValidationDiagnostic>? warnings = null)
    {
        var flowModel = LowMachFlowModel.Phase3Baseline;
        var freestream = FreestreamBoundaryCondition.Create(topology, request.Case, flowModel);
        var fields = FlowFieldState.Allocate(topology);
        var velocityScale = 0.35 + (0.01 * Math.Abs(responseBias));
        fields.FillUniformPrimitiveState(
            request.Case.Medium.DensityKilogramsPerCubicMeter,
            request.Case.Freestream.Direction.X * request.Case.Freestream.SpeedMetersPerSecond * velocityScale,
            request.Case.Freestream.Direction.Y * request.Case.Freestream.SpeedMetersPerSecond * (0.20 + (0.01 * Math.Abs(responseBias))),
            freestream.StaticPressure * (1.0 + (0.002 * responseBias)));

        var turbulence = TurbulenceFieldState.Allocate(topology);
        for (var cellIndex = 0; cellIndex < topology.CellCount; cellIndex++)
        {
            turbulence.EddyViscosity[cellIndex] = 0.02 + (0.001 * Math.Abs(responseBias));
            turbulence.TurbulentKineticEnergy[cellIndex] = 0.5 + (0.01 * Math.Abs(responseBias));
            turbulence.SpecificDissipationRate[cellIndex] = 4.0 + (0.1 * Math.Abs(responseBias));
        }

        var wallDistance = WallDistanceField.Build(topology);
        var warningSnapshot = warnings?.ToArray() ?? [];
        var iterationHistory = new[]
        {
            new TurbulentIterationSample(
                Iteration: 1,
                MaximumMassResidual: 1.0e-3,
                L2MassResidual: 8.0e-4,
                BoundaryMassImbalance: 0.0,
                MaximumKResidual: 5.0e-4,
                MaximumOmegaResidual: 5.0e-4,
                MaximumEddyViscosity: turbulence.EddyViscosity.Max(),
                MinimumDensity: fields.Density.Min(),
                MaximumDensity: fields.Density.Max()),
        };
        var forceHistory = new[]
        {
            new SingleRunForceSample(
                Iteration: 1,
                ForceX: 0.01 + responseBias,
                ForceY: 0.10 + responseBias,
                Lift: 0.10 + responseBias,
                Drag: 0.01 + responseBias,
                Cx: 0.02 + (0.001 * responseBias),
                Cy: 0.30 + (0.001 * responseBias)),
        };
        var restartHandle = new TurbulentRestartHandle(
            request,
            topology,
            flowModel,
            freestream,
            fields.Clone(),
            turbulence.Clone(),
            wallDistance,
            IterationLimit: 1,
            IterationHistory: iterationHistory,
            ForceHistory: forceHistory,
            Warnings: warningSnapshot);

        return new TurbulentSolveState(
            request,
            topology,
            fields,
            turbulence,
            wallDistance,
            flowModel,
            freestream,
            "test-model",
            IterationLimit: 1,
            IterationHistory: iterationHistory,
            ForceHistory: forceHistory,
            Status: status,
            TerminationEvidence: CreateTermination(status),
            RestartHandle: restartHandle,
            Warnings: warningSnapshot);
    }

    private static SingleRunTerminationEvidence CreateTermination(SolveTerminalStatus status)
    {
        return new SingleRunTerminationEvidence(
            status,
            status == SolveTerminalStatus.Converged ? "ResidualAndForceWindowSatisfied" : "ResidualPlateau",
            ResidualWindow: 3,
            ForceWindow: 3,
            MinimumIterationsSatisfied: true,
            ResidualImprovementRatio: status == SolveTerminalStatus.Converged ? 0.01 : 1.0,
            MaximumRecentForceDelta: status == SolveTerminalStatus.Converged ? 1.0e-4 : 0.2,
            RunawayGrowthRatio: null,
            TriggerIteration: 1);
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

    private sealed record SolveInvocation(
        double AngleOfAttackDegrees,
        double? WarmStartSourceAngleDegrees);

    private sealed class TestCustomFoilSolverFacade(
        Func<TurbulentRunRequest, ControlVolumeMesh, TurbulentFlowSolverOptions?, TurbulentRestartHandle?, CancellationToken, TurbulentSolveState> runSolve)
        : CustomFoilSolverFacade
    {
        private readonly Func<TurbulentRunRequest, ControlVolumeMesh, TurbulentFlowSolverOptions?, TurbulentRestartHandle?, CancellationToken, TurbulentSolveState> runSolve =
            runSolve ?? throw new ArgumentNullException(nameof(runSolve));

        protected override TurbulentSolveState RunPreparedSolve(
            TurbulentRunRequest request,
            ControlVolumeMesh topology,
            TurbulentFlowSolverOptions? options,
            TurbulentRestartHandle? warmStartSeed,
            CancellationToken cancellationToken)
        {
            return runSolve(request, topology, options, warmStartSeed, cancellationToken);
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
