using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Solvers;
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
}
