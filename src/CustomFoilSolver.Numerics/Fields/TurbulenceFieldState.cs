using CustomFoilSolver.Numerics.Mesh;

namespace CustomFoilSolver.Numerics.Fields;

public sealed class TurbulenceFieldState
{
    private TurbulenceFieldState(
        int cellCount,
        double[] turbulentKineticEnergy,
        double[] specificDissipationRate,
        double[] eddyViscosity,
        double[] turbulentKineticEnergyResidual,
        double[] specificDissipationRateResidual)
    {
        CellCount = cellCount;
        TurbulentKineticEnergy = turbulentKineticEnergy;
        SpecificDissipationRate = specificDissipationRate;
        EddyViscosity = eddyViscosity;
        TurbulentKineticEnergyResidual = turbulentKineticEnergyResidual;
        SpecificDissipationRateResidual = specificDissipationRateResidual;
    }

    public int CellCount { get; }

    public double[] TurbulentKineticEnergy { get; }

    public double[] SpecificDissipationRate { get; }

    public double[] EddyViscosity { get; }

    public double[] TurbulentKineticEnergyResidual { get; }

    public double[] SpecificDissipationRateResidual { get; }

    public static TurbulenceFieldState Allocate(ControlVolumeMesh mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);

        return new TurbulenceFieldState(
            mesh.CellCount,
            new double[mesh.CellCount],
            new double[mesh.CellCount],
            new double[mesh.CellCount],
            new double[mesh.CellCount],
            new double[mesh.CellCount]);
    }

    public TurbulenceFieldState Clone()
    {
        return new TurbulenceFieldState(
            CellCount,
            (double[])TurbulentKineticEnergy.Clone(),
            (double[])SpecificDissipationRate.Clone(),
            (double[])EddyViscosity.Clone(),
            (double[])TurbulentKineticEnergyResidual.Clone(),
            (double[])SpecificDissipationRateResidual.Clone());
    }
}
