using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Surface;
using CustomFoilSolver.Polar;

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
            options,
            ExecutionOrder: PolarSweepExecutionOrder.DescendingAngleOfAttack,
            WarmStartMode: PolarSweepWarmStartMode.Disabled,
            RetryPolicy: new PolarSweepRetryPolicy(PolarSweepRetryMode.None, MaxAttemptsPerPoint: 1));

        Assert.Same(geometry, request.Geometry);
        Assert.Equal(MeshGenerationPreset.SolverDefault, request.MeshPreset);
        Assert.Equal(32.0, request.SpeedMetersPerSecond);
        Assert.Equal([-2.0, 4.0], request.AnglesOfAttackDegrees.ToArray());
        Assert.Same(medium, request.Medium);
        Assert.Same(options, request.SolverOptions);
        Assert.Equal(PolarSweepExecutionOrder.DescendingAngleOfAttack, request.ExecutionOrder);
        Assert.Equal(PolarSweepWarmStartMode.Disabled, request.WarmStartMode);
        Assert.Equal(PolarSweepRetryMode.None, request.RetryPolicy.Mode);
    }

    [Fact]
    public void PolarSweepRunResult_retains_point_results_and_execution_provenance_in_one_envelope()
    {
        var result = new PolarSweepRunResult(
            [
                new PolarSweepPointResult(
                    new PolarSweepPointReference(0, 2, -2.0),
                    new SingleCaseSolveResult.Completed(
                        SolveTerminalStatus.Converged,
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
                        AdvancedDetail: null),
                    new PolarSweepPointExecution(
                        FirstExecutionIndex: 1,
                        FinalExecutionIndex: 1,
                        AttemptCount: 1,
                        WarmStartAttempted: true,
                        InitialWarmStartSourcePointIndex: 1,
                        InitialWarmStartSourceExecutionIndex: 0,
                        RetriedCold: false)),
                new PolarSweepPointResult(
                    new PolarSweepPointReference(1, 2, 4.0),
                    new SingleCaseSolveResult.Completed(
                        SolveTerminalStatus.Stalled,
                        Outputs: null,
                        Warnings: [],
                        AdvancedDetail: CreateStalledOutcome(4.0)),
                    new PolarSweepPointExecution(
                        FirstExecutionIndex: 0,
                        FinalExecutionIndex: 0,
                        AttemptCount: 1,
                        WarmStartAttempted: false,
                        InitialWarmStartSourcePointIndex: null,
                        InitialWarmStartSourceExecutionIndex: null,
                        RetriedCold: false))
            ]);

        Assert.True(result.SetupAccepted);
        Assert.Equal(2, result.Points.Count);
        Assert.Equal(PolarSweepPointStatus.Converged, result.Points[0].Status);
        Assert.Equal(1, result.Points[0].Execution.FirstExecutionIndex);
        Assert.Equal(PolarSweepPointStatus.Stalled, result.Points[1].Status);
        Assert.Equal(0, result.Points[1].Execution.FirstExecutionIndex);
    }

    [Fact]
    public void PolarAssembler_uses_bounded_fallback_rules_for_linear_and_spline_interpolation()
    {
        var linearPoints = new[]
        {
            CreatePointResult(pointIndex: 0, pointCount: 3, angleOfAttackDegrees: -2.0, executionIndex: 0, status: SolveTerminalStatus.Converged, cx: 0.01, cy: 0.20),
            CreatePointResult(pointIndex: 1, pointCount: 3, angleOfAttackDegrees: 1.0, executionIndex: 1, status: SolveTerminalStatus.Stalled, cx: null, cy: null),
            CreatePointResult(pointIndex: 2, pointCount: 3, angleOfAttackDegrees: 4.0, executionIndex: 2, status: SolveTerminalStatus.Converged, cx: 0.04, cy: 0.50),
        };
        var splinePoints = new[]
        {
            CreatePointResult(pointIndex: 0, pointCount: 5, angleOfAttackDegrees: -2.0, executionIndex: 0, status: SolveTerminalStatus.Converged, cx: 0.01, cy: 0.20),
            CreatePointResult(pointIndex: 1, pointCount: 5, angleOfAttackDegrees: 1.0, executionIndex: 1, status: SolveTerminalStatus.Stalled, cx: null, cy: null),
            CreatePointResult(pointIndex: 2, pointCount: 5, angleOfAttackDegrees: 4.0, executionIndex: 2, status: SolveTerminalStatus.Converged, cx: 0.04, cy: 0.50),
            CreatePointResult(pointIndex: 3, pointCount: 5, angleOfAttackDegrees: 8.0, executionIndex: 3, status: SolveTerminalStatus.Converged, cx: 0.08, cy: 0.90),
            CreatePointResult(pointIndex: 4, pointCount: 5, angleOfAttackDegrees: 10.0, executionIndex: 4, status: SolveTerminalStatus.Stalled, cx: null, cy: null),
        };

        var linearPolar = new PolarAssembler().Build(linearPoints);
        var splinePolar = new PolarAssembler().Build(splinePoints);

        Assert.Equal(PolarSweepPolarPointSourceKind.Interpolated, linearPolar.Points[1].SourceKind);
        Assert.NotNull(linearPolar.Points[1].Cx);
        Assert.NotNull(linearPolar.Points[1].Cy);
        Assert.Equal(PolarSweepPolarPointSourceKind.Interpolated, splinePolar.Points[1].SourceKind);
        Assert.NotNull(splinePolar.Points[1].Cx);
        Assert.NotNull(splinePolar.Points[1].Cy);
        Assert.Equal(PolarSweepPolarPointSourceKind.Unavailable, splinePolar.Points[4].SourceKind);
        Assert.Null(splinePolar.Points[4].Cx);
        Assert.Null(splinePolar.Points[4].Cy);
    }

    private static PolarSweepPointResult CreatePointResult(
        int pointIndex,
        int pointCount,
        double angleOfAttackDegrees,
        int executionIndex,
        SolveTerminalStatus status,
        double? cx,
        double? cy)
    {
        var point = new PolarSweepPointReference(pointIndex, pointCount, angleOfAttackDegrees);
        var result = status == SolveTerminalStatus.Converged
            ? new SingleCaseSolveResult.Completed(
                SolveTerminalStatus.Converged,
                new SingleRunResult(
                    Lift: cy!.Value,
                    Drag: cx!.Value,
                    Cx: cx.Value,
                    Cy: cy.Value,
                    ReferenceArea: 1.0,
                    CpByBody:
                    [
                        new SurfacePressureSeries("main", "Main", 0, [new SurfacePressurePoint(0.5, 0.02, -0.4)])
                    ],
                    Warnings: [],
                    new SingleRunMetadata(TurbulenceModelKind.StandardKOmega, "test-model")),
                Warnings: [],
                AdvancedDetail: null)
            : new SingleCaseSolveResult.Completed(
                status,
                Outputs: null,
                Warnings: [],
                AdvancedDetail: CreateStalledOutcome(angleOfAttackDegrees));

        return new PolarSweepPointResult(
            point,
            result,
            new PolarSweepPointExecution(
                FirstExecutionIndex: executionIndex,
                FinalExecutionIndex: executionIndex,
                AttemptCount: 1,
                WarmStartAttempted: false,
                InitialWarmStartSourcePointIndex: null,
                InitialWarmStartSourceExecutionIndex: null,
                RetriedCold: false));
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
