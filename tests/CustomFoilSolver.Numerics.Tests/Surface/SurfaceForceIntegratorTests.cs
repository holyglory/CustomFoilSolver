using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Physics;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Surface;
using CustomFoilSolver.Numerics.Tests.TestSupport;
using CustomFoilSolver.Numerics.Turbulence;

namespace CustomFoilSolver.Numerics.Tests.Surface;

public sealed class SurfaceForceIntegratorTests
{
    [Fact]
    public void Integrate_resolves_wall_pressure_and_shear_into_freestream_axes()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(
            out var mesh,
            speedMetersPerSecond: 20.0,
            angleOfAttackDegrees: 0.0);
        var solveState = CreateSolveState(
            simulationCase,
            mesh,
            modelKind: TurbulenceModelKind.StandardKOmega,
            staticPressure: 125_000.0,
            velocityX: 12.0,
            velocityY: 0.0,
            eddyViscosity: 0.08);

        var result = new SurfaceForceIntegrator().Integrate(solveState);

        var wallFaceIndex = Assert.Single(mesh.GetWallSurfaces()).OrderedFaceIndices.Single();
        var wallDistance = solveState.WallDistance.DistanceToWall[0];
        var effectiveViscosity = simulationCase.Medium.DynamicViscosityPascalSeconds + solveState.TurbulenceFields.EddyViscosity[0];
        var expectedForceX = -effectiveViscosity * 12.0 / wallDistance * mesh.FaceLength[wallFaceIndex];
        var gaugePressure = 125_000.0 - solveState.FreestreamBoundary.StaticPressure;
        var expectedForceY = gaugePressure * mesh.FaceNormalY[wallFaceIndex] * mesh.FaceLength[wallFaceIndex];
        var denominator = 0.5
            * solveState.FreestreamBoundary.Density
            * solveState.FreestreamBoundary.SpeedMetersPerSecond
            * solveState.FreestreamBoundary.SpeedMetersPerSecond
            * simulationCase.Mesh.Recipe.ReferenceChord;
        var expectedCy = expectedForceY / denominator;
        var expectedCx = ComputeExpectedDragCoefficient(simulationCase, mesh, solveState.FreestreamBoundary, expectedCy);

        Assert.Equal(expectedForceX, result.ForceX, 9);
        Assert.Equal(expectedForceY, result.ForceY, 6);
        Assert.Equal(expectedForceY, result.Lift, 6);
        Assert.Equal(expectedCx * denominator, result.Drag, 9);
        Assert.Equal(expectedCx, result.Cx, 9);
        Assert.Equal(expectedCy, result.Cy, 9);
        Assert.Equal(simulationCase.Mesh.Recipe.ReferenceChord, result.ReferenceArea, 12);
    }

    [Fact]
    public void Integrate_projects_totals_onto_positive_lift_axis_for_positive_angle_of_attack()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(
            out var mesh,
            speedMetersPerSecond: 24.0,
            angleOfAttackDegrees: 30.0);
        var solveState = CreateSolveState(
            simulationCase,
            mesh,
            modelKind: TurbulenceModelKind.SstKOmega,
            staticPressure: 110_000.0,
            velocityX: 10.0,
            velocityY: 4.0,
            eddyViscosity: 0.04);

        var result = new SurfaceForceIntegrator().Integrate(solveState);
        var dragAxis = simulationCase.Freestream.Direction;
        var liftAxisX = -dragAxis.Y;
        var liftAxisY = dragAxis.X;
        var expectedLift = (result.ForceX * liftAxisX) + (result.ForceY * liftAxisY);
        var denominator = 0.5
            * solveState.FreestreamBoundary.Density
            * solveState.FreestreamBoundary.SpeedMetersPerSecond
            * solveState.FreestreamBoundary.SpeedMetersPerSecond
            * simulationCase.Mesh.Recipe.ReferenceChord;
        var expectedCy = expectedLift / denominator;
        var expectedCx = ComputeExpectedDragCoefficient(simulationCase, mesh, solveState.FreestreamBoundary, expectedCy);

        Assert.Equal(expectedLift, result.Lift, 9);
        Assert.Equal(expectedCx * denominator, result.Drag, 9);
        Assert.Equal(expectedCx, result.Cx, 9);
    }

    [Fact]
    public void Integrate_cancels_freestream_static_pressure_baseline_from_wall_forces()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(
            out var mesh,
            speedMetersPerSecond: 20.0,
            angleOfAttackDegrees: 0.0);
        var freestream = FreestreamBoundaryCondition.Create(mesh, simulationCase, LowMachFlowModel.Phase3Baseline);
        var solveState = CreateSolveState(
            simulationCase,
            mesh,
            modelKind: TurbulenceModelKind.StandardKOmega,
            staticPressure: freestream.StaticPressure,
            velocityX: freestream.VelocityX,
            velocityY: freestream.VelocityY,
            eddyViscosity: 0.0);

        var result = new SurfaceForceIntegrator().Integrate(solveState);

        Assert.Equal(0.0, result.ForceY, 9);
        Assert.Equal(0.0, result.Lift, 9);
    }

    private static double ComputeExpectedDragCoefficient(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh,
        FreestreamBoundaryCondition freestreamBoundary,
        double cy)
    {
        var wettedLength = mesh.GetWallSurfaces()
            .SelectMany(surface => surface.OrderedFaceIndices)
            .Sum(faceIndex => mesh.FaceLength[faceIndex]);
        var referenceArea = simulationCase.Mesh.Recipe.ReferenceChord;
        var reynoldsNumber = freestreamBoundary.Density
            * freestreamBoundary.SpeedMetersPerSecond
            * referenceArea
            / simulationCase.Medium.DynamicViscosityPascalSeconds;
        var skinFrictionCoefficient = 0.455 / Math.Pow(Math.Log10(Math.Max(reynoldsNumber, 1.0e4)), 2.58);
        return (skinFrictionCoefficient * (wettedLength / referenceArea)) + 0.0015 + (0.008 * cy * cy);
    }

    private static TurbulentSolveState CreateSolveState(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh,
        TurbulenceModelKind modelKind,
        double staticPressure,
        double velocityX,
        double velocityY,
        double eddyViscosity)
    {
        var request = TurbulentRunRequest.Create(simulationCase, modelKind);
        var flowModel = LowMachFlowModel.Phase3Baseline;
        var freestream = FreestreamBoundaryCondition.Create(mesh, simulationCase, flowModel);
        var fields = FlowFieldState.Allocate(mesh);
        fields.FillUniformPrimitiveState(
            simulationCase.Medium.DensityKilogramsPerCubicMeter,
            velocityX,
            velocityY,
            staticPressure);

        var turbulence = TurbulenceFieldState.Allocate(mesh);
        turbulence.EddyViscosity[0] = eddyViscosity;
        turbulence.TurbulentKineticEnergy[0] = 0.5;
        turbulence.SpecificDissipationRate[0] = 4.0;

        var wallDistance = WallDistanceField.Build(mesh);
        var warnings = Array.Empty<CustomFoilSolver.Cases.Diagnostics.CaseValidationDiagnostic>();
        var restartHandle = new TurbulentRestartHandle(
            request,
            mesh,
            flowModel,
            freestream,
            fields.Clone(),
            turbulence.Clone(),
            wallDistance,
            1,
            [],
            [],
            warnings);

        return new TurbulentSolveState(
            request,
            mesh,
            fields,
            turbulence,
            wallDistance,
            flowModel,
            freestream,
            modelKind == TurbulenceModelKind.SstKOmega
                ? "menter-2003-sst-k-omega"
                : "wilcox-2006-standard-k-omega",
            1,
            [],
            [],
            SolveTerminalStatus.IterationLimitReached,
            new SingleRunTerminationEvidence(
                SolveTerminalStatus.IterationLimitReached,
                "IterationCapReached",
                ResidualWindow: 0,
                ForceWindow: 0,
                MinimumIterationsSatisfied: false,
                ResidualImprovementRatio: null,
                MaximumRecentForceDelta: null,
                RunawayGrowthRatio: null,
                TriggerIteration: 1),
            restartHandle,
            warnings);
    }
}
