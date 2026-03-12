using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Surface;

namespace CustomFoilSolver.Tests;

public sealed class ResultContractTests
{
    [Fact]
    public void PolarSweepRequest_composes_existing_leaf_contracts_with_fixed_speed_and_angle_list()
    {
        var geometry = new GeometryImportRequest(
            physicalReferenceChord: 1.0,
            elements:
            [
                new GeometryElementInput("main", "Clark Y\n1.0 0.0\n0.5 0.1\n0.0 0.0\n0.5 -0.1\n1.0 0.0", "fixture.dat")
            ],
            sectionName: "Fixture");
        var medium = WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air);
        var options = new TurbulentFlowSolverOptions(IterationCount: 8, WarmStartIterations: 2);
        var request = new PolarSweepRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(TargetSurfacePointsPerBody: 180),
            new MeshOperatingPointHint(1_200_000.0, 1.0),
            medium,
            SpeedMetersPerSecond: 32.0,
            AnglesOfAttackDegrees: [-2.0, 4.0],
            TurbulenceModelKind.SstKOmega,
            TurbulenceInitializationPolicy.Explicit(0.02, 0.05),
            options);

        Assert.Same(geometry, request.Geometry);
        Assert.Equal(MeshGenerationPreset.SolverDefault, request.MeshPreset);
        Assert.Equal(32.0, request.SpeedMetersPerSecond);
        Assert.Equal([-2.0, 4.0], request.AnglesOfAttackDegrees.ToArray());
        Assert.Same(medium, request.Medium);
        Assert.Same(options, request.SolverOptions);
    }

    [Fact]
    public void PolarSweepRunResult_distinguishes_completed_points_from_aborted_failure()
    {
        var completed = new PolarSweepRunResult.Completed(
            [
                new PolarSweepPointResult(
                    new PolarSweepPointReference(0, 2, -2.0),
                    new SingleRunResult(
                        Lift: 0.4,
                        Drag: 0.02,
                        Cx: 0.03,
                        Cy: 0.4,
                        ReferenceArea: 1.0,
                        CpByBody:
                        [
                            new SurfacePressureSeries("main", "Main", 0, [new SurfacePressurePoint(0.5, 0.02, -0.4)])
                        ],
                        Warnings: [],
                        new SingleRunMetadata(TurbulenceModelKind.StandardKOmega, "test-model")),
                    Warnings: [],
                    AdvancedDetail: null)
            ]);
        var aborted = new PolarSweepRunResult.Aborted(
            new PolarSweepPointReference(1, 2, 4.0),
            new SingleCaseSolveResult.Completed(
                SolveTerminalStatus.Stalled,
                Outputs: null,
                Warnings: [],
                AdvancedDetail: CreateStalledOutcome(4.0)));

        Assert.Single(completed.Points);
        Assert.Equal(0, completed.Points[0].Point.PointIndex);
        Assert.NotNull(aborted.FailedPoint);
        Assert.Equal(1, aborted.FailedPoint!.PointIndex);
        Assert.IsType<SingleCaseSolveResult.Completed>(aborted.Failure);
    }

    private static SingleRunOutcome CreateStalledOutcome(double angleOfAttackDegrees)
    {
        return new SingleRunOutcome(
            SolveTerminalStatus.Stalled,
            Outputs: null,
            new SingleRunEvidence(
                [new SingleRunResidualSample(1, 1.0e-2, 1.0e-2, 0.0, 1.0e-2, 1.0e-2, 1.0e-4, 1.0, 1.0)],
                [new SingleRunForceSample(1, 0.02, 0.3, 0.3, 0.02, 0.02, 0.3)],
                new SingleRunTerminationEvidence(
                    SolveTerminalStatus.Stalled,
                    "ResidualPlateau",
                    ResidualWindow: 3,
                    ForceWindow: 3,
                    MinimumIterationsSatisfied: true,
                    ResidualImprovementRatio: 1.0,
                    MaximumRecentForceDelta: 0.2,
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
