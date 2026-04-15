using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Operators;
using CustomFoilSolver.Numerics.Physics;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Turbulence;

namespace CustomFoilSolver.Numerics.Surface;

public sealed record SurfaceForceSummary(
    double ForceX,
    double ForceY,
    double Lift,
    double Drag,
    double Cx,
    double Cy,
    double ReferenceArea)
{
    public double ForceX { get; } = double.IsFinite(ForceX)
        ? ForceX
        : throw new ArgumentOutOfRangeException(nameof(ForceX), "Force X must be finite.");

    public double ForceY { get; } = double.IsFinite(ForceY)
        ? ForceY
        : throw new ArgumentOutOfRangeException(nameof(ForceY), "Force Y must be finite.");

    public double Lift { get; } = double.IsFinite(Lift)
        ? Lift
        : throw new ArgumentOutOfRangeException(nameof(Lift), "Lift must be finite.");

    public double Drag { get; } = double.IsFinite(Drag)
        ? Drag
        : throw new ArgumentOutOfRangeException(nameof(Drag), "Drag must be finite.");

    public double Cx { get; } = double.IsFinite(Cx)
        ? Cx
        : throw new ArgumentOutOfRangeException(nameof(Cx), "Cx must be finite.");

    public double Cy { get; } = double.IsFinite(Cy)
        ? Cy
        : throw new ArgumentOutOfRangeException(nameof(Cy), "Cy must be finite.");

    public double ReferenceArea { get; } = ReferenceArea > 0.0 && double.IsFinite(ReferenceArea)
        ? ReferenceArea
        : throw new ArgumentOutOfRangeException(nameof(ReferenceArea), "Reference area must be finite and positive.");
}

public sealed record SurfaceForceBreakdownSummary(
    double PressureForceX,
    double PressureForceY,
    double ShearForceX,
    double ShearForceY,
    double TotalForceX,
    double TotalForceY,
    double PressureLift,
    double PressureDrag,
    double ShearLift,
    double ShearDrag,
    double TotalLift,
    double TotalDrag,
    double PressureCx,
    double PressureCy,
    double ShearCx,
    double ShearCy,
    double TotalCx,
    double TotalCy,
    double ReferenceArea,
    double DynamicPressure)
{
    public double ReferenceArea { get; } = ReferenceArea > 0.0 && double.IsFinite(ReferenceArea)
        ? ReferenceArea
        : throw new ArgumentOutOfRangeException(nameof(ReferenceArea), "Reference area must be finite and positive.");

    public double DynamicPressure { get; } = DynamicPressure > 0.0 && double.IsFinite(DynamicPressure)
        ? DynamicPressure
        : throw new ArgumentOutOfRangeException(nameof(DynamicPressure), "Dynamic pressure must be finite and positive.");
}

public sealed class SurfaceForceIntegrator
{
    public SurfaceForceSummary Integrate(TurbulentSolveState solveState)
    {
        ArgumentNullException.ThrowIfNull(solveState);

        return Integrate(
            solveState.Case,
            solveState.Mesh,
            solveState.Fields,
            solveState.TurbulenceFields,
            solveState.WallDistance,
            solveState.FlowModel,
            solveState.FreestreamBoundary);
    }

    public SurfaceForceSummary Integrate(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh,
        FlowFieldState fields,
        TurbulenceFieldState turbulenceFields,
        WallDistanceField wallDistance,
        LowMachFlowModel flowModel,
        FreestreamBoundaryCondition freestreamBoundary)
    {
        var breakdown = IntegrateBreakdown(
            simulationCase,
            mesh,
            fields,
            turbulenceFields,
            wallDistance,
            flowModel,
            freestreamBoundary);

        return new SurfaceForceSummary(
            breakdown.TotalForceX,
            breakdown.TotalForceY,
            breakdown.TotalLift,
            breakdown.TotalDrag,
            breakdown.TotalCx,
            breakdown.TotalCy,
            breakdown.ReferenceArea);
    }

    public SurfaceForceBreakdownSummary IntegrateBreakdown(TurbulentSolveState solveState)
    {
        ArgumentNullException.ThrowIfNull(solveState);

        return IntegrateBreakdown(
            solveState.Case,
            solveState.Mesh,
            solveState.Fields,
            solveState.TurbulenceFields,
            solveState.WallDistance,
            solveState.FlowModel,
            solveState.FreestreamBoundary);
    }

    public SurfaceForceBreakdownSummary IntegrateBreakdown(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh,
        FlowFieldState fields,
        TurbulenceFieldState turbulenceFields,
        WallDistanceField wallDistance,
        LowMachFlowModel flowModel,
        FreestreamBoundaryCondition freestreamBoundary)
    {
        return TryIntegrateBreakdown(
            simulationCase,
            mesh,
            fields,
            turbulenceFields,
            wallDistance,
            flowModel,
            freestreamBoundary,
            out var summary)
            ? summary!
            : throw new InvalidOperationException("Surface force integration encountered an invalid non-finite state.");
    }

    internal bool TryIntegrate(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh,
        FlowFieldState fields,
        TurbulenceFieldState turbulenceFields,
        WallDistanceField wallDistance,
        LowMachFlowModel flowModel,
        FreestreamBoundaryCondition freestreamBoundary,
        out SurfaceForceSummary? summary)
    {
        if (!TryIntegrateBreakdown(
            simulationCase,
            mesh,
            fields,
            turbulenceFields,
            wallDistance,
            flowModel,
            freestreamBoundary,
            out var breakdown))
        {
            summary = null;
            return false;
        }

        summary = new SurfaceForceSummary(
            breakdown!.TotalForceX,
            breakdown.TotalForceY,
            breakdown.TotalLift,
            breakdown.TotalDrag,
            breakdown.TotalCx,
            breakdown.TotalCy,
            breakdown.ReferenceArea);
        return true;
    }

    internal bool TryIntegrateBreakdown(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh,
        FlowFieldState fields,
        TurbulenceFieldState turbulenceFields,
        WallDistanceField wallDistance,
        LowMachFlowModel flowModel,
        FreestreamBoundaryCondition freestreamBoundary,
        out SurfaceForceBreakdownSummary? summary)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(turbulenceFields);
        ArgumentNullException.ThrowIfNull(wallDistance);
        ArgumentNullException.ThrowIfNull(flowModel);
        ArgumentNullException.ThrowIfNull(freestreamBoundary);

        var pressureForceX = 0.0;
        var pressureForceY = 0.0;
        var shearForceX = 0.0;
        var shearForceY = 0.0;
        var dynamicPressure = ComputeDynamicPressure(freestreamBoundary);
        var referenceArea = ComputeReferenceArea(simulationCase);
        var freestreamStaticPressure = freestreamBoundary.StaticPressure;
        var staticPressure = new double[mesh.CellCount];
        var topology = FiniteVolumeTopology.Build(mesh);
        var pressureGradientX = new double[mesh.CellCount];
        var pressureGradientY = new double[mesh.CellCount];
        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            staticPressure[cellIndex] = SurfaceFieldSampling.ComputeStaticPressure(
                fields,
                cellIndex,
                flowModel.HeatCapacityRatio);
        }

        LeastSquaresGradientCalculator.ComputeScalarGradient(
            topology,
            staticPressure,
            (_, boundaryFace) => boundaryFace.BoundaryType == SolverBoundaryType.Farfield
                ? freestreamStaticPressure
                : double.NaN,
            pressureGradientX,
            pressureGradientY);

        foreach (var surface in mesh.GetWallSurfaces())
        {
            foreach (var faceIndex in surface.OrderedFaceIndices)
            {
                var cellIndex = mesh.FaceLeftCellIndices[faceIndex];
                var wallStaticPressure = SurfaceFieldSampling.ReconstructBoundaryStaticPressure(
                    mesh,
                    topology,
                    staticPressure,
                    pressureGradientX,
                    pressureGradientY,
                    freestreamStaticPressure,
                    faceIndex);
                var pressureForce = (wallStaticPressure - freestreamStaticPressure) * mesh.FaceLength[faceIndex];
                pressureForceX += pressureForce * mesh.FaceNormalX[faceIndex];
                pressureForceY += pressureForce * mesh.FaceNormalY[faceIndex];

                var velocityX = fields.GetVelocityX(cellIndex);
                var velocityY = fields.GetVelocityY(cellIndex);
                var normalVelocity = (velocityX * mesh.FaceNormalX[faceIndex])
                    + (velocityY * mesh.FaceNormalY[faceIndex]);
                var tangentVelocityX = velocityX - (normalVelocity * mesh.FaceNormalX[faceIndex]);
                var tangentVelocityY = velocityY - (normalVelocity * mesh.FaceNormalY[faceIndex]);
                var tangentSpeed = Math.Sqrt((tangentVelocityX * tangentVelocityX) + (tangentVelocityY * tangentVelocityY));
                if (tangentSpeed <= 1.0e-12)
                {
                    continue;
                }

                // Wall traction is evaluated at the solid boundary, where the resolved no-slip condition
                // drives turbulent viscosity to zero. Using the adjacent cell's mu_t here can overstate
                // skin friction by orders of magnitude on wall-resolved meshes.
                var effectiveViscosity = simulationCase.Medium.DynamicViscosityPascalSeconds;
                var distanceToWall = Math.Max(wallDistance.DistanceToWall[cellIndex], 1.0e-6);
                var shearStress = effectiveViscosity * tangentSpeed / distanceToWall;
                var scale = shearStress * mesh.FaceLength[faceIndex] / tangentSpeed;
                shearForceX -= scale * tangentVelocityX;
                shearForceY -= scale * tangentVelocityY;
            }
        }

        var dragAxis = simulationCase.Freestream.Direction;
        var liftAxisX = -dragAxis.Y;
        var liftAxisY = dragAxis.X;
        var totalForceX = pressureForceX + shearForceX;
        var totalForceY = pressureForceY + shearForceY;
        var pressureLift = (pressureForceX * liftAxisX) + (pressureForceY * liftAxisY);
        var pressureDrag = (pressureForceX * dragAxis.X) + (pressureForceY * dragAxis.Y);
        var shearLift = (shearForceX * liftAxisX) + (shearForceY * liftAxisY);
        var shearDrag = (shearForceX * dragAxis.X) + (shearForceY * dragAxis.Y);
        var totalLift = (totalForceX * liftAxisX) + (totalForceY * liftAxisY);
        var totalDrag = (totalForceX * dragAxis.X) + (totalForceY * dragAxis.Y);
        var denominator = dynamicPressure * referenceArea;
        var pressureCx = pressureDrag / denominator;
        var pressureCy = pressureLift / denominator;
        var shearCx = shearDrag / denominator;
        var shearCy = shearLift / denominator;
        var totalCx = totalDrag / denominator;
        var totalCy = totalLift / denominator;
        if (!double.IsFinite(pressureForceX)
            || !double.IsFinite(pressureForceY)
            || !double.IsFinite(shearForceX)
            || !double.IsFinite(shearForceY)
            || !double.IsFinite(totalForceX)
            || !double.IsFinite(totalForceY)
            || !double.IsFinite(pressureLift)
            || !double.IsFinite(pressureDrag)
            || !double.IsFinite(shearLift)
            || !double.IsFinite(shearDrag)
            || !double.IsFinite(totalLift)
            || !double.IsFinite(totalDrag)
            || !double.IsFinite(pressureCx)
            || !double.IsFinite(pressureCy)
            || !double.IsFinite(shearCx)
            || !double.IsFinite(shearCy)
            || !double.IsFinite(totalCx)
            || !double.IsFinite(totalCy)
            || !double.IsFinite(referenceArea)
            || referenceArea <= 0.0)
        {
            summary = null;
            return false;
        }

        summary = new SurfaceForceBreakdownSummary(
            pressureForceX,
            pressureForceY,
            shearForceX,
            shearForceY,
            totalForceX,
            totalForceY,
            pressureLift,
            pressureDrag,
            shearLift,
            shearDrag,
            totalLift,
            totalDrag,
            pressureCx,
            pressureCy,
            shearCx,
            shearCy,
            totalCx,
            totalCy,
            referenceArea,
            dynamicPressure);
        return true;
    }

    internal static double ComputeReferenceArea(TurbulentSolveState solveState)
    {
        ArgumentNullException.ThrowIfNull(solveState);

        return ComputeReferenceArea(solveState.Case);
    }

    internal static double ComputeReferenceArea(SimulationCase simulationCase)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);

        return simulationCase.Mesh.Recipe.ReferenceChord;
    }

    internal static double ComputeDynamicPressure(TurbulentSolveState solveState)
    {
        ArgumentNullException.ThrowIfNull(solveState);

        return ComputeDynamicPressure(solveState.FreestreamBoundary);
    }

    internal static double ComputeDynamicPressure(FreestreamBoundaryCondition freestreamBoundary)
    {
        ArgumentNullException.ThrowIfNull(freestreamBoundary);

        var speed = freestreamBoundary.SpeedMetersPerSecond;
        return 0.5 * freestreamBoundary.Density * speed * speed;
    }
}

internal static class SurfaceFieldSampling
{
    public static double ComputeStaticPressure(
        Fields.FlowFieldState fields,
        int cellIndex,
        double heatCapacityRatio)
    {
        var density = fields.Density[cellIndex];
        var velocityX = fields.GetVelocityX(cellIndex);
        var velocityY = fields.GetVelocityY(cellIndex);
        var kineticEnergy = 0.5 * density * ((velocityX * velocityX) + (velocityY * velocityY));
        var internalEnergy = Math.Max(fields.TotalEnergy[cellIndex] - kineticEnergy, 0.0);
        return Math.Max((heatCapacityRatio - 1.0) * internalEnergy, 1.0e-9);
    }

    public static double ReconstructBoundaryStaticPressure(
        ControlVolumeMesh mesh,
        FiniteVolumeTopology topology,
        ReadOnlySpan<double> staticPressure,
        ReadOnlySpan<double> gradientX,
        ReadOnlySpan<double> gradientY,
        double freestreamStaticPressure,
        int faceIndex)
    {
        var cellIndex = mesh.FaceLeftCellIndices[faceIndex];
        if (topology.Neighbors[cellIndex].Count < 2)
        {
            return Math.Max(staticPressure[cellIndex], 1.0e-9);
        }

        var deltaX = mesh.FaceCenterX[faceIndex] - mesh.CellCenterX[cellIndex];
        var deltaY = mesh.FaceCenterY[faceIndex] - mesh.CellCenterY[cellIndex];
        var reconstructed = staticPressure[cellIndex]
            + (gradientX[cellIndex] * deltaX)
            + (gradientY[cellIndex] * deltaY);

        var minimum = Math.Min(staticPressure[cellIndex], freestreamStaticPressure);
        var maximum = Math.Max(staticPressure[cellIndex], freestreamStaticPressure);
        foreach (var neighbor in topology.Neighbors[cellIndex])
        {
            minimum = Math.Min(minimum, staticPressure[neighbor.CellIndex]);
            maximum = Math.Max(maximum, staticPressure[neighbor.CellIndex]);
        }

        var limited = Math.Clamp(
            Math.Max(reconstructed, 1.0e-9),
            Math.Max(1.0e-9, minimum),
            maximum);
        var faceOffsetMagnitude = Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY));
        var characteristicLength = Math.Max(topology.CharacteristicLengths[cellIndex], 1.0e-9);
        var extrapolationWeight = Math.Clamp(faceOffsetMagnitude / characteristicLength, 0.0, 0.35);
        return Math.Max(
            staticPressure[cellIndex] + (extrapolationWeight * (limited - staticPressure[cellIndex])),
            1.0e-9);
    }
}
