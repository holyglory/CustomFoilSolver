using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Surface;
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
    public async Task RunPolarAsync_reports_point_metadata_on_point_level_stages()
    {
        var solver = new TestCustomFoilSolverFacade((request, _, _, _) => CreateConvergedOutcome(request.Case.Freestream.AngleOfAttackDegrees));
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
            AnglesOfAttackDegrees: [-2.0, 4.0],
            TurbulenceModelKind.StandardKOmega,
            Initialization: null,
            new TurbulentFlowSolverOptions(IterationCount: 1, WarmStartIterations: 1));

        var result = await solver.RunPolarAsync(request, new CollectingProgress(updates));

        Assert.IsType<PolarSweepRunResult.Completed>(result);
        Assert.Equal(8, updates.Count);
        Assert.Equal(SolverProgressStage.ImportingGeometry, updates[0].Stage);
        Assert.Null(updates[0].SweepPointIndex);
        Assert.Equal(SolverProgressStage.GeneratingMesh, updates[1].Stage);
        Assert.Null(updates[1].SweepPointIndex);
        Assert.Equal([0, 0, 0, 1, 1, 1], updates.Skip(2).Select(update => update.SweepPointIndex).ToArray());
        Assert.Equal([-2.0, -2.0, -2.0, 4.0, 4.0, 4.0], updates.Skip(2).Select(update => update.AngleOfAttackDegrees).ToArray());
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
            new SingleRunEvidence(
                [new SingleRunResidualSample(1, 1.0e-2, 1.0e-2, 0.0, 1.0e-2, 1.0e-2, 1.0e-4, 1.0, 1.0)],
                [new SingleRunForceSample(1, 0.02, 0.3, 0.3, 0.02, 0.02, 0.3)],
                new SingleRunTerminationEvidence(
                    SolveTerminalStatus.Converged,
                    "ResidualAndForceWindowSatisfied",
                    ResidualWindow: 3,
                    ForceWindow: 3,
                    MinimumIterationsSatisfied: true,
                    ResidualImprovementRatio: 0.01,
                    MaximumRecentForceDelta: 1.0e-4,
                    RunawayGrowthRatio: null,
                    TriggerIteration: 1)),
            new SingleRunProvenance(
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
                IterationCap: 8),
            Warnings: []);
    }
}
