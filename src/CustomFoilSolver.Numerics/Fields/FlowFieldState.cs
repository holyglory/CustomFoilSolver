using CustomFoilSolver.Numerics.Mesh;

namespace CustomFoilSolver.Numerics.Fields;

public sealed class FlowFieldState
{
    private const double DefaultGamma = 1.4;

    private FlowFieldState(
        int cellCount,
        int faceCount,
        double[] density,
        double[] momentumX,
        double[] momentumY,
        double[] totalEnergy,
        double[] massResidual,
        double[] momentumXResidual,
        double[] momentumYResidual,
        double[] energyResidual,
        double[] faceMassFlux)
    {
        CellCount = cellCount;
        FaceCount = faceCount;
        Density = density;
        MomentumX = momentumX;
        MomentumY = momentumY;
        TotalEnergy = totalEnergy;
        MassResidual = massResidual;
        MomentumXResidual = momentumXResidual;
        MomentumYResidual = momentumYResidual;
        EnergyResidual = energyResidual;
        FaceMassFlux = faceMassFlux;
    }

    public int CellCount { get; }

    public int FaceCount { get; }

    public double[] Density { get; }

    public double[] MomentumX { get; }

    public double[] MomentumY { get; }

    public double[] TotalEnergy { get; }

    public double[] MassResidual { get; }

    public double[] MomentumXResidual { get; }

    public double[] MomentumYResidual { get; }

    public double[] EnergyResidual { get; }

    public double[] FaceMassFlux { get; }

    public static FlowFieldState Allocate(ControlVolumeMesh mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);

        return new FlowFieldState(
            mesh.CellCount,
            mesh.FaceCount,
            new double[mesh.CellCount],
            new double[mesh.CellCount],
            new double[mesh.CellCount],
            new double[mesh.CellCount],
            new double[mesh.CellCount],
            new double[mesh.CellCount],
            new double[mesh.CellCount],
            new double[mesh.CellCount],
            new double[mesh.FaceCount]);
    }

    public void FillUniformPrimitiveState(
        double density,
        double velocityX,
        double velocityY,
        double pressure)
    {
        if (!double.IsFinite(density) || density <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(density), "Density must be finite and positive.");
        }

        if (!double.IsFinite(velocityX))
        {
            throw new ArgumentOutOfRangeException(nameof(velocityX), "Velocity X must be finite.");
        }

        if (!double.IsFinite(velocityY))
        {
            throw new ArgumentOutOfRangeException(nameof(velocityY), "Velocity Y must be finite.");
        }

        if (!double.IsFinite(pressure) || pressure <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(pressure), "Pressure must be finite and positive.");
        }

        for (var cellIndex = 0; cellIndex < CellCount; cellIndex++)
        {
            SetPrimitiveState(cellIndex, density, velocityX, velocityY, pressure);
        }

        Array.Clear(MassResidual);
        Array.Clear(MomentumXResidual);
        Array.Clear(MomentumYResidual);
        Array.Clear(EnergyResidual);
        Array.Clear(FaceMassFlux);
    }

    public double GetVelocityX(int cellIndex)
    {
        return MomentumX[cellIndex] / Density[cellIndex];
    }

    public double GetVelocityY(int cellIndex)
    {
        return MomentumY[cellIndex] / Density[cellIndex];
    }

    public void SetPrimitiveState(
        int cellIndex,
        double density,
        double velocityX,
        double velocityY,
        double pressure)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cellIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(cellIndex, CellCount);

        if (!double.IsFinite(density) || density <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(density), "Density must be finite and positive.");
        }

        if (!double.IsFinite(velocityX))
        {
            throw new ArgumentOutOfRangeException(nameof(velocityX), "Velocity X must be finite.");
        }

        if (!double.IsFinite(velocityY))
        {
            throw new ArgumentOutOfRangeException(nameof(velocityY), "Velocity Y must be finite.");
        }

        if (!double.IsFinite(pressure) || pressure <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(pressure), "Pressure must be finite and positive.");
        }

        Density[cellIndex] = density;
        MomentumX[cellIndex] = density * velocityX;
        MomentumY[cellIndex] = density * velocityY;
        TotalEnergy[cellIndex] = ComputeTotalEnergy(density, velocityX, velocityY, pressure);
    }

    public FlowFieldState Clone()
    {
        return new FlowFieldState(
            CellCount,
            FaceCount,
            (double[])Density.Clone(),
            (double[])MomentumX.Clone(),
            (double[])MomentumY.Clone(),
            (double[])TotalEnergy.Clone(),
            (double[])MassResidual.Clone(),
            (double[])MomentumXResidual.Clone(),
            (double[])MomentumYResidual.Clone(),
            (double[])EnergyResidual.Clone(),
            (double[])FaceMassFlux.Clone());
    }

    private static double ComputeTotalEnergy(
        double density,
        double velocityX,
        double velocityY,
        double pressure)
    {
        var kineticEnergy = 0.5 * density * ((velocityX * velocityX) + (velocityY * velocityY));
        var internalEnergy = pressure / (DefaultGamma - 1.0);
        return internalEnergy + kineticEnergy;
    }
}
