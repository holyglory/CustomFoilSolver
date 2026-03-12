using CustomFoilSolver.Cases.Contracts;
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

namespace CustomFoilSolver.Tests.Progress;

public sealed class SolverProgressTests
{
    [Fact]
    public async Task RunSingleAsync_reports_stable_milestone_progress_order()
    {
        var solver = new CustomFoilSolverFacade();
        var updates = new List<SolverProgress>();
        var request = new SingleCaseSolveRequest(
            new GeometryImportRequest(
                physicalReferenceChord: 1.0,
                elements:
                [
                    new GeometryElementInput(
                        "main",
                        LoadGeometryFixture(Path.Combine("Geometry", "Corpus", "uiuc-clarky.dat")),
                        "uiuc-clarky.dat")
                ],
                sectionName: "Clark Y"),
            MeshGenerationPreset.SolverDefault,
            MeshOverrides: null,
            MeshOperatingPointHint: null,
            WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air),
            new FreestreamDefinition(32.0, 4.0),
            TurbulenceModelKind.StandardKOmega,
            Initialization: null,
            new TurbulentFlowSolverOptions(IterationCount: 1, WarmStartIterations: 1));

        var result = await solver.RunSingleAsync(request, new CollectingProgress(updates));

        Assert.IsType<SingleCaseSolveResult.Completed>(result);
        Assert.Equal(
            [
                SolverProgressStage.ImportingGeometry,
                SolverProgressStage.GeneratingMesh,
                SolverProgressStage.ValidatingCase,
                SolverProgressStage.Solving,
                SolverProgressStage.AssemblingResult,
            ],
            updates.Select(update => update.Stage).ToArray());
        Assert.Equal([1, 2, 3, 4, 5], updates.Select(update => update.CompletedMilestones).ToArray());
        Assert.All(updates, update => Assert.Equal(5, update.TotalMilestones));
    }

    [Fact]
    public void SolverProgressStage_surface_stays_milestone_based()
    {
        Assert.Equal(
            [
                SolverProgressStage.ImportingGeometry,
                SolverProgressStage.GeneratingMesh,
                SolverProgressStage.ValidatingCase,
                SolverProgressStage.Solving,
                SolverProgressStage.AssemblingResult,
            ],
            Enum.GetValues<SolverProgressStage>());
    }

    [Fact]
    public async Task RunPolarAsync_reports_request_order_and_execution_order_metadata_on_point_stages()
    {
        var solver = new TestCustomFoilSolverFacade((request, topology, _, _, _) => CreateSolveState(
            request,
            topology,
            SolveTerminalStatus.Converged,
            responseBias: request.Case.Freestream.AngleOfAttackDegrees));
        var updates = new List<SolverProgress>();
        var request = new PolarSweepRequest(
            new GeometryImportRequest(
                physicalReferenceChord: 1.0,
                elements:
                [
                    new GeometryElementInput(
                        "main",
                        LoadGeometryFixture(Path.Combine("Geometry", "Corpus", "uiuc-clarky.dat")),
                        "uiuc-clarky.dat")
                ],
                sectionName: "Clark Y"),
            MeshGenerationPreset.SolverDefault,
            MeshOverrides: null,
            MeshOperatingPointHint: null,
            WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air),
            SpeedMetersPerSecond: 32.0,
            AnglesOfAttackDegrees: [4.0, -2.0],
            TurbulenceModelKind.StandardKOmega,
            Initialization: null,
            SolverOptions: new TurbulentFlowSolverOptions(IterationCount: 1, WarmStartIterations: 1));

        var result = await solver.RunPolarAsync(request, new CollectingProgress(updates));

        Assert.True(result.SetupAccepted);
        Assert.Equal(8, updates.Count);
        Assert.Equal(SolverProgressStage.ImportingGeometry, updates[0].Stage);
        Assert.Null(updates[0].SweepPointIndex);
        Assert.Null(updates[0].SweepExecutionIndex);
        Assert.Equal(SolverProgressStage.GeneratingMesh, updates[1].Stage);
        Assert.Null(updates[1].SweepPointIndex);
        Assert.Null(updates[1].SweepExecutionIndex);
        Assert.Equal([1, 1, 1, 0, 0, 0], updates.Skip(2).Select(update => update.SweepPointIndex).ToArray());
        Assert.Equal([0, 0, 0, 1, 1, 1], updates.Skip(2).Select(update => update.SweepExecutionIndex).ToArray());
        Assert.Equal([1, 1, 1, 1, 1, 1], updates.Skip(2).Select(update => update.SweepAttemptNumber).ToArray());
        Assert.Equal([-2.0, -2.0, -2.0, 4.0, 4.0, 4.0], updates.Skip(2).Select(update => update.AngleOfAttackDegrees).ToArray());
    }

    private static TurbulentSolveState CreateSolveState(
        TurbulentRunRequest request,
        ControlVolumeMesh topology,
        SolveTerminalStatus status,
        double responseBias)
    {
        var flowModel = LowMachFlowModel.Phase3Baseline;
        var freestream = FreestreamBoundaryCondition.Create(topology, request.Case, flowModel);
        var fields = FlowFieldState.Allocate(topology);
        fields.FillUniformPrimitiveState(
            request.Case.Medium.DensityKilogramsPerCubicMeter,
            request.Case.Freestream.Direction.X * request.Case.Freestream.SpeedMetersPerSecond * 0.35,
            request.Case.Freestream.Direction.Y * request.Case.Freestream.SpeedMetersPerSecond * 0.20,
            freestream.StaticPressure * (1.0 + (0.002 * responseBias)));

        var turbulence = TurbulenceFieldState.Allocate(topology);
        for (var cellIndex = 0; cellIndex < topology.CellCount; cellIndex++)
        {
            turbulence.EddyViscosity[cellIndex] = 0.02;
            turbulence.TurbulentKineticEnergy[cellIndex] = 0.5;
            turbulence.SpecificDissipationRate[cellIndex] = 4.0;
        }

        var wallDistance = WallDistanceField.Build(topology);
        var iterationHistory = new[]
        {
            new TurbulentIterationSample(1, 1.0e-3, 8.0e-4, 0.0, 5.0e-4, 5.0e-4, 0.02, fields.Density.Min(), fields.Density.Max()),
        };
        var forceHistory = new[]
        {
            new SingleRunForceSample(1, 0.01 + responseBias, 0.10 + responseBias, 0.10, 0.01, 0.02, 0.30),
        };
        var restartHandle = new TurbulentRestartHandle(
            request,
            topology,
            flowModel,
            freestream,
            fields.Clone(),
            turbulence.Clone(),
            wallDistance,
            1,
            iterationHistory,
            forceHistory,
            []);

        return new TurbulentSolveState(
            request,
            topology,
            fields,
            turbulence,
            wallDistance,
            flowModel,
            freestream,
            "test-model",
            1,
            iterationHistory,
            forceHistory,
            status,
            new SingleRunTerminationEvidence(
                status,
                status == SolveTerminalStatus.Converged ? "ResidualAndForceWindowSatisfied" : "ResidualPlateau",
                ResidualWindow: 3,
                ForceWindow: 3,
                MinimumIterationsSatisfied: true,
                ResidualImprovementRatio: status == SolveTerminalStatus.Converged ? 0.01 : 1.0,
                MaximumRecentForceDelta: status == SolveTerminalStatus.Converged ? 1.0e-4 : 0.2,
                RunawayGrowthRatio: null,
                TriggerIteration: 1),
            restartHandle,
            []);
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

    private sealed class CollectingProgress(List<SolverProgress> updates) : IProgress<SolverProgress>
    {
        private readonly List<SolverProgress> updates = updates ?? throw new ArgumentNullException(nameof(updates));

        public void Report(SolverProgress value)
        {
            updates.Add(value);
        }
    }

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
}
