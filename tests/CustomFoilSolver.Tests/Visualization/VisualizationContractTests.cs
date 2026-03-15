using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;

namespace CustomFoilSolver.Tests.Visualization;

public sealed class VisualizationContractTests
{
    [Fact]
    public void VisualizationRequestOptions_defaults_to_review_preset_and_resolves_realized_quality()
    {
        var options = new VisualizationRequestOptions();

        var realized = options.ResolveRealizedQuality();

        Assert.Equal(VisualizationQualityPreset.Review, options.Preset);
        Assert.Equal(VisualizationQualityPreset.Review, realized.Preset);
        Assert.Equal(192, realized.ColumnCount);
        Assert.Equal(128, realized.RowCount);
        Assert.Equal("BodyAwareDualViewportSvgV2", realized.ArtifactStyleId);
        Assert.False(realized.OverridesApplied);
        Assert.Contains("not yet a final contour-grade", realized.ArtifactHonestyNote, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void VisualizationRequestOptions_applies_advanced_grid_overrides()
    {
        var options = new VisualizationRequestOptions(
            VisualizationQualityPreset.DenseReview,
            ColumnCountOverride: 240,
            RowCountOverride: 180);

        var realized = options.ResolveRealizedQuality();

        Assert.Equal(240, realized.ColumnCount);
        Assert.Equal(180, realized.RowCount);
        Assert.True(realized.OverridesApplied);
    }

    [Fact]
    public void VisualizationResult_supports_typed_non_converged_branch()
    {
        var quality = new VisualizationRequestOptions(VisualizationQualityPreset.Preview).ResolveRealizedQuality();
        var outcome = CreateOutcome(SolveTerminalStatus.IterationLimitReached);

        var result = new SingleCaseVisualizationResult.NotConverged(
            SolveTerminalStatus.IterationLimitReached,
            quality,
            [],
            outcome);

        Assert.Equal(SolveTerminalStatus.IterationLimitReached, result.Status);
        Assert.Same(quality, result.Quality);
        Assert.Same(outcome, result.AdvancedDetail);
    }

    [Fact]
    public void VisualizationContract_remains_separate_from_standard_single_run_result()
    {
        Assert.DoesNotContain(
            typeof(SingleCaseSolveResult.Completed).GetProperties(),
            property => property.Name is nameof(SingleCaseVisualizationResult.Completed.Visualization)
                or nameof(SingleCaseVisualizationResult.Completed.Artifacts)
                or nameof(SingleCaseVisualizationResult.Completed.Quality));
    }

    [Fact]
    public void SingleCaseVisualizationRequest_wraps_standard_solve_request_with_explicit_output_root()
    {
        var solve = new SingleCaseSolveRequest(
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
            WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air),
            new FreestreamDefinition(32.0, 4.0),
            TurbulenceModelKind.StandardKOmega,
            Initialization: null,
            SolverOptions: new TurbulentFlowSolverOptions(IterationCount: 8, WarmStartIterations: 2));
        var request = new SingleCaseVisualizationRequest(
            solve,
            new VisualizationRequestOptions(VisualizationQualityPreset.DenseReview),
            OutputRoot: "D:\\visualization-output",
            ArtifactId: "fixture-run");

        Assert.Same(solve, request.Solve);
        Assert.Equal(VisualizationQualityPreset.DenseReview, request.Visualization.Preset);
        Assert.Equal("D:\\visualization-output", request.OutputRoot);
        Assert.Equal("fixture-run", request.ArtifactId);
    }

    private static SingleRunOutcome CreateOutcome(SolveTerminalStatus status)
    {
        return new SingleRunOutcome(
            status,
            Outputs: null,
            new SingleRunEvidence(
                [new SingleRunResidualSample(1, 1.0e-2, 1.0e-2, 0.0, 1.0e-2, 1.0e-2, 1.0e-4, 1.0, 1.0)],
                [new SingleRunForceSample(1, 0.02, 0.3, 0.3, 0.02, 0.02, 0.3)],
                new SingleRunTerminationEvidence(
                    status,
                    "SyntheticTermination",
                    ResidualWindow: 3,
                    ForceWindow: 3,
                    MinimumIterationsSatisfied: true,
                    ResidualImprovementRatio: 1.0,
                    MaximumRecentForceDelta: 0.2,
                    RunawayGrowthRatio: null,
                    TriggerIteration: 1)),
            new SingleRunProvenance(
                new SingleRunMediumProvenance("Air", WorkingMediumPreset.Air, 1.225, 1.7894e-5, 340.0),
                new SingleRunOperatingConditionsProvenance(32.0, 4.0, 0.094, 0.30, OperatingEnvelopeStatus.Accepted, 2_190_000.0),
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
