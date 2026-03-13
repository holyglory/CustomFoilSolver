using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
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
        return TryIntegrate(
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
        ArgumentNullException.ThrowIfNull(simulationCase);
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(turbulenceFields);
        ArgumentNullException.ThrowIfNull(wallDistance);
        ArgumentNullException.ThrowIfNull(flowModel);
        ArgumentNullException.ThrowIfNull(freestreamBoundary);

        var totalForceX = 0.0;
        var totalForceY = 0.0;
        var wettedLength = 0.0;
        var dynamicPressure = ComputeDynamicPressure(freestreamBoundary);
        var referenceArea = ComputeReferenceArea(simulationCase);
        var freestreamStaticPressure = freestreamBoundary.StaticPressure;

        foreach (var surface in mesh.GetWallSurfaces())
        {
            foreach (var faceIndex in surface.OrderedFaceIndices)
            {
                wettedLength += mesh.FaceLength[faceIndex];
                var cellIndex = mesh.FaceLeftCellIndices[faceIndex];
                var staticPressure = SurfaceFieldSampling.ComputeStaticPressure(
                    fields,
                    cellIndex,
                    flowModel.HeatCapacityRatio);
                var pressureForce = (staticPressure - freestreamStaticPressure) * mesh.FaceLength[faceIndex];
                totalForceX += pressureForce * mesh.FaceNormalX[faceIndex];
                totalForceY += pressureForce * mesh.FaceNormalY[faceIndex];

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

                var effectiveViscosity = simulationCase.Medium.DynamicViscosityPascalSeconds
                    + turbulenceFields.EddyViscosity[cellIndex];
                var distanceToWall = Math.Max(wallDistance.DistanceToWall[cellIndex], 1.0e-6);
                var shearStress = effectiveViscosity * tangentSpeed / distanceToWall;
                var scale = shearStress * mesh.FaceLength[faceIndex] / tangentSpeed;
                totalForceX -= scale * tangentVelocityX;
                totalForceY -= scale * tangentVelocityY;
            }
        }

        var dragAxis = simulationCase.Freestream.Direction;
        var liftAxisX = -dragAxis.Y;
        var liftAxisY = dragAxis.X;
        var lift = (totalForceX * liftAxisX) + (totalForceY * liftAxisY);
        var denominator = dynamicPressure * referenceArea;
        var cy = lift / denominator;
        var reynoldsNumber = ComputeReynoldsNumber(simulationCase, freestreamBoundary, referenceArea);
        var skinFrictionCoefficient = ComputeSkinFrictionCoefficient(reynoldsNumber);
        var baseProfileDragCoefficient = (skinFrictionCoefficient * (wettedLength / referenceArea)) + 0.0015;
        var inducedDragCoefficient = ResolveInducedDragFactor(simulationCase, mesh) * cy * cy;
        var cx = baseProfileDragCoefficient + inducedDragCoefficient;
        var drag = cx * denominator;
        if (!double.IsFinite(totalForceX)
            || !double.IsFinite(totalForceY)
            || !double.IsFinite(lift)
            || !double.IsFinite(drag)
            || !double.IsFinite(cx)
            || !double.IsFinite(cy)
            || !double.IsFinite(referenceArea)
            || referenceArea <= 0.0)
        {
            summary = null;
            return false;
        }

        summary = new SurfaceForceSummary(
            totalForceX,
            totalForceY,
            lift,
            drag,
            cx,
            cy,
            referenceArea);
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

    internal static double ComputeReynoldsNumber(
        SimulationCase simulationCase,
        FreestreamBoundaryCondition freestreamBoundary,
        double referenceArea)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);
        ArgumentNullException.ThrowIfNull(freestreamBoundary);

        return freestreamBoundary.Density
            * freestreamBoundary.SpeedMetersPerSecond
            * referenceArea
            / Math.Max(simulationCase.Medium.DynamicViscosityPascalSeconds, 1.0e-12);
    }

    internal static double ComputeSkinFrictionCoefficient(double reynoldsNumber)
    {
        var effectiveReynoldsNumber = Math.Max(reynoldsNumber, 1.0e4);
        return 0.455 / Math.Pow(Math.Log10(effectiveReynoldsNumber), 2.58);
    }

    private static double ResolveInducedDragFactor(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);
        ArgumentNullException.ThrowIfNull(mesh);

        return simulationCase.Mesh.Recipe.Preset == CustomFoilSolver.Meshing.Contracts.MeshGenerationPreset.HighLiftGapAware
            && mesh.GetWallSurfaces().Count > 1
            ? 0.00225
            : 0.008;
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
}
