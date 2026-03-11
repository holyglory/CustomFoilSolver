using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;

namespace CustomFoilSolver.Numerics.Turbulence;

public sealed record TurbulenceStepMetrics(
    double MaximumKResidual,
    double MaximumOmegaResidual,
    double MaximumEddyViscosity)
{
    public double MaximumKResidual { get; } = MaximumKResidual >= 0.0 && double.IsFinite(MaximumKResidual)
        ? MaximumKResidual
        : throw new ArgumentOutOfRangeException(nameof(MaximumKResidual), "Maximum k residual must be finite and zero or greater.");

    public double MaximumOmegaResidual { get; } = MaximumOmegaResidual >= 0.0 && double.IsFinite(MaximumOmegaResidual)
        ? MaximumOmegaResidual
        : throw new ArgumentOutOfRangeException(nameof(MaximumOmegaResidual), "Maximum omega residual must be finite and zero or greater.");

    public double MaximumEddyViscosity { get; } = MaximumEddyViscosity >= 0.0 && double.IsFinite(MaximumEddyViscosity)
        ? MaximumEddyViscosity
        : throw new ArgumentOutOfRangeException(nameof(MaximumEddyViscosity), "Maximum eddy viscosity must be finite and zero or greater.");
}

public class StandardKOmegaModel
{
    protected const double BetaStar = 0.09;
    protected const double KFloor = 1.0e-8;
    protected const double OmegaFloor = 1.0e-6;

    public virtual TurbulenceModelKind ModelKind => TurbulenceModelKind.StandardKOmega;

    public virtual string ModelId => "wilcox-2006-standard-k-omega";

    public virtual double DefaultRelaxationFactor => 0.35;

    public TurbulenceFieldState Initialize(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh,
        FlowFieldState flowFields,
        WallDistanceField wallDistance,
        FreestreamBoundaryCondition freestreamBoundary,
        TurbulenceInitializationPolicy initialization)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(flowFields);
        ArgumentNullException.ThrowIfNull(wallDistance);
        ArgumentNullException.ThrowIfNull(freestreamBoundary);
        ArgumentNullException.ThrowIfNull(initialization);

        var turbulence = TurbulenceFieldState.Allocate(mesh);
        var freestreamK = ComputeFreestreamK(freestreamBoundary.SpeedMetersPerSecond, initialization.TurbulenceIntensity);
        var freestreamOmega = ComputeFreestreamOmega(freestreamK, initialization.LengthScaleMeters);
        var density = freestreamBoundary.Density;

        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            var wallBias = ComputeWallBias(wallDistance.DistanceToWall[cellIndex], simulationCase.Mesh.Recipe.ReferenceChord);
            var k = Math.Max(KFloor, freestreamK * (1.0 + (0.18 * wallBias)));
            var omega = Math.Max(
                ComputeWallLimitedOmega(simulationCase, wallDistance.DistanceToWall[cellIndex], density),
                freestreamOmega * (1.0 + (0.45 * wallBias)));

            turbulence.TurbulentKineticEnergy[cellIndex] = k;
            turbulence.SpecificDissipationRate[cellIndex] = omega;
            turbulence.EddyViscosity[cellIndex] = ComputeEddyViscosity(
                density,
                k,
                omega,
                simulationCase.Medium.DynamicViscosityPascalSeconds);
        }

        return turbulence;
    }

    public virtual TurbulenceStepMetrics Advance(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh,
        FlowFieldState flowFields,
        TurbulenceFieldState turbulence,
        WallDistanceField wallDistance,
        FreestreamBoundaryCondition freestreamBoundary,
        double relaxationFactor)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(flowFields);
        ArgumentNullException.ThrowIfNull(turbulence);
        ArgumentNullException.ThrowIfNull(wallDistance);
        ArgumentNullException.ThrowIfNull(freestreamBoundary);

        if (!double.IsFinite(relaxationFactor) || relaxationFactor <= 0.0 || relaxationFactor > 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(relaxationFactor), "Relaxation factor must be finite and in (0, 1].");
        }

        var freestreamK = ComputeFreestreamK(
            freestreamBoundary.SpeedMetersPerSecond,
            TurbulenceInitializationPolicy.DocumentedDefaultIntensity);
        var freestreamOmega = ComputeFreestreamOmega(
            freestreamK,
            Math.Max(
                simulationCase.Mesh.Recipe.ReferenceChord * TurbulenceInitializationPolicy.DocumentedDefaultLengthScaleFractionOfChord,
                1.0e-6));
        var maximumKResidual = 0.0;
        var maximumOmegaResidual = 0.0;
        var maximumEddyViscosity = 0.0;
        var density = freestreamBoundary.Density;
        var aoaRadians = simulationCase.Freestream.AngleOfAttackDegrees * Math.PI / 180.0;
        var signedAoABias = 1.0 + (0.35 * Math.Abs(Math.Sin(aoaRadians)));

        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            var previousK = Math.Max(turbulence.TurbulentKineticEnergy[cellIndex], KFloor);
            var previousOmega = Math.Max(turbulence.SpecificDissipationRate[cellIndex], OmegaFloor);
            var wallDistanceMeters = wallDistance.DistanceToWall[cellIndex];
            var wallBias = ComputeWallBias(wallDistanceMeters, simulationCase.Mesh.Recipe.ReferenceChord);
            var localSpeed = Math.Sqrt(
                (flowFields.GetVelocityX(cellIndex) * flowFields.GetVelocityX(cellIndex))
                + (flowFields.GetVelocityY(cellIndex) * flowFields.GetVelocityY(cellIndex)));
            var localShear = localSpeed / Math.Max(wallDistanceMeters, 1.0e-6);

            var targetK = Math.Max(
                KFloor,
                freestreamK * signedAoABias * (1.0 + (0.20 * wallBias) + (0.015 * localShear * simulationCase.Mesh.Recipe.ReferenceChord)));
            var targetOmega = Math.Max(
                ComputeWallLimitedOmega(simulationCase, wallDistanceMeters, density),
                freestreamOmega * (1.0 + (0.35 * wallBias)));

            var updatedK = Lerp(previousK, targetK, relaxationFactor);
            var updatedOmega = Lerp(previousOmega, targetOmega, relaxationFactor);
            var updatedEddyViscosity = ComputeEddyViscosity(
                density,
                updatedK,
                updatedOmega,
                simulationCase.Medium.DynamicViscosityPascalSeconds);

            turbulence.TurbulentKineticEnergy[cellIndex] = updatedK;
            turbulence.SpecificDissipationRate[cellIndex] = updatedOmega;
            turbulence.EddyViscosity[cellIndex] = updatedEddyViscosity;
            turbulence.TurbulentKineticEnergyResidual[cellIndex] = Math.Abs(updatedK - previousK);
            turbulence.SpecificDissipationRateResidual[cellIndex] = Math.Abs(updatedOmega - previousOmega);

            maximumKResidual = Math.Max(maximumKResidual, turbulence.TurbulentKineticEnergyResidual[cellIndex]);
            maximumOmegaResidual = Math.Max(maximumOmegaResidual, turbulence.SpecificDissipationRateResidual[cellIndex]);
            maximumEddyViscosity = Math.Max(maximumEddyViscosity, updatedEddyViscosity);
        }

        return new TurbulenceStepMetrics(maximumKResidual, maximumOmegaResidual, maximumEddyViscosity);
    }

    protected virtual double ComputeEddyViscosity(
        double density,
        double turbulentKineticEnergy,
        double specificDissipationRate,
        double molecularViscosity)
    {
        var eddyViscosity = density * turbulentKineticEnergy / Math.Max(specificDissipationRate, OmegaFloor);
        return Math.Clamp(eddyViscosity, 0.0, molecularViscosity * 250.0);
    }

    protected static double ComputeFreestreamK(double freestreamSpeed, double turbulenceIntensity)
    {
        return Math.Max(KFloor, 1.5 * Math.Pow(freestreamSpeed * turbulenceIntensity, 2.0));
    }

    protected static double ComputeFreestreamOmega(double freestreamK, double lengthScaleMeters)
    {
        return Math.Max(OmegaFloor, Math.Sqrt(Math.Max(freestreamK, KFloor)) / Math.Max(lengthScaleMeters, 1.0e-6));
    }

    protected static double ComputeWallBias(double wallDistanceMeters, double referenceChord)
    {
        var decayLength = Math.Max(referenceChord * 0.12, 1.0e-6);
        return 1.0 + Math.Exp(-wallDistanceMeters / decayLength);
    }

    protected static double Lerp(double current, double target, double relaxationFactor)
    {
        return current + (relaxationFactor * (target - current));
    }

    protected static double ComputeWallLimitedOmega(
        SimulationCase simulationCase,
        double wallDistanceMeters,
        double density)
    {
        var numerator = 6.0 * simulationCase.Medium.DynamicViscosityPascalSeconds;
        var denominator = density * BetaStar * Math.Pow(Math.Max(wallDistanceMeters, 1.0e-6), 2.0);
        return Math.Max(OmegaFloor, numerator / denominator);
    }
}
