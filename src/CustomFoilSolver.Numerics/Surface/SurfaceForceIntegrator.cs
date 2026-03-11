using CustomFoilSolver.Numerics.Solvers;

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

        var totalForceX = 0.0;
        var totalForceY = 0.0;
        var dynamicPressure = ComputeDynamicPressure(solveState);
        var referenceArea = ComputeReferenceArea(solveState);

        foreach (var surface in solveState.Mesh.GetWallSurfaces())
        {
            foreach (var faceIndex in surface.OrderedFaceIndices)
            {
                var cellIndex = solveState.Mesh.FaceLeftCellIndices[faceIndex];
                var staticPressure = SurfaceFieldSampling.ComputeStaticPressure(
                    solveState.Fields,
                    cellIndex,
                    solveState.FlowModel.HeatCapacityRatio);
                var pressureForce = staticPressure * solveState.Mesh.FaceLength[faceIndex];
                totalForceX += pressureForce * solveState.Mesh.FaceNormalX[faceIndex];
                totalForceY += pressureForce * solveState.Mesh.FaceNormalY[faceIndex];

                var velocityX = solveState.Fields.GetVelocityX(cellIndex);
                var velocityY = solveState.Fields.GetVelocityY(cellIndex);
                var normalVelocity = (velocityX * solveState.Mesh.FaceNormalX[faceIndex])
                    + (velocityY * solveState.Mesh.FaceNormalY[faceIndex]);
                var tangentVelocityX = velocityX - (normalVelocity * solveState.Mesh.FaceNormalX[faceIndex]);
                var tangentVelocityY = velocityY - (normalVelocity * solveState.Mesh.FaceNormalY[faceIndex]);
                var tangentSpeed = Math.Sqrt((tangentVelocityX * tangentVelocityX) + (tangentVelocityY * tangentVelocityY));
                if (tangentSpeed <= 1.0e-12)
                {
                    continue;
                }

                var effectiveViscosity = solveState.Case.Medium.DynamicViscosityPascalSeconds
                    + solveState.TurbulenceFields.EddyViscosity[cellIndex];
                var wallDistance = Math.Max(solveState.WallDistance.DistanceToWall[cellIndex], 1.0e-6);
                var shearStress = effectiveViscosity * tangentSpeed / wallDistance;
                var scale = shearStress * solveState.Mesh.FaceLength[faceIndex] / tangentSpeed;
                totalForceX += scale * tangentVelocityX;
                totalForceY += scale * tangentVelocityY;
            }
        }

        var dragAxis = solveState.Case.Freestream.Direction;
        var liftAxisX = -dragAxis.Y;
        var liftAxisY = dragAxis.X;
        var drag = (totalForceX * dragAxis.X) + (totalForceY * dragAxis.Y);
        var lift = (totalForceX * liftAxisX) + (totalForceY * liftAxisY);
        var denominator = dynamicPressure * referenceArea;

        return new SurfaceForceSummary(
            totalForceX,
            totalForceY,
            lift,
            drag,
            drag / denominator,
            lift / denominator,
            referenceArea);
    }

    internal static double ComputeReferenceArea(TurbulentSolveState solveState)
    {
        return solveState.Case.Mesh.Recipe.ReferenceChord;
    }

    internal static double ComputeDynamicPressure(TurbulentSolveState solveState)
    {
        var speed = solveState.FreestreamBoundary.SpeedMetersPerSecond;
        return 0.5 * solveState.FreestreamBoundary.Density * speed * speed;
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
