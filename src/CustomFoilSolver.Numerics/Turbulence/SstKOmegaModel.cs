using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;

namespace CustomFoilSolver.Numerics.Turbulence;

public sealed class SstKOmegaModel : StandardKOmegaModel
{
    private const double A1 = 0.31;

    public override TurbulenceModelKind ModelKind => TurbulenceModelKind.SstKOmega;

    public override string ModelId => "menter-2003-sst-k-omega";

    public override double DefaultRelaxationFactor => 0.32;

    public override TurbulenceStepMetrics Advance(
        SimulationCase simulationCase,
        ControlVolumeMesh mesh,
        FlowFieldState flowFields,
        TurbulenceFieldState turbulence,
        WallDistanceField wallDistance,
        FreestreamBoundaryCondition freestreamBoundary,
        double relaxationFactor)
    {
        var baseMetrics = base.Advance(
            simulationCase,
            mesh,
            flowFields,
            turbulence,
            wallDistance,
            freestreamBoundary,
            relaxationFactor);

        var maximumKResidual = baseMetrics.MaximumKResidual;
        var maximumOmegaResidual = baseMetrics.MaximumOmegaResidual;
        var maximumEddyViscosity = 0.0;

        for (var cellIndex = 0; cellIndex < mesh.CellCount; cellIndex++)
        {
            var previousK = Math.Max(turbulence.TurbulentKineticEnergy[cellIndex], KFloor);
            var previousOmega = Math.Max(turbulence.SpecificDissipationRate[cellIndex], OmegaFloor);
            var blend = ComputeBlendFactor(wallDistance.DistanceToWall[cellIndex], simulationCase.Mesh.Recipe.ReferenceChord);
            var localSpeed = Math.Sqrt(
                (flowFields.GetVelocityX(cellIndex) * flowFields.GetVelocityX(cellIndex))
                + (flowFields.GetVelocityY(cellIndex) * flowFields.GetVelocityY(cellIndex)));
            var strainProxy = localSpeed / Math.Max(wallDistance.DistanceToWall[cellIndex], 1.0e-6);
            var wallOmega = ComputeWallLimitedOmega(
                simulationCase,
                wallDistance.DistanceToWall[cellIndex],
                freestreamBoundary.Density);

            var targetK = Math.Max(KFloor, previousK * (1.0 + (0.05 * blend)));
            var targetOmega = Math.Max(OmegaFloor, previousOmega * (1.0 + (0.10 * blend)) + (0.1 * wallOmega));
            var updatedK = Lerp(previousK, targetK, relaxationFactor * 0.85);
            var updatedOmega = Lerp(previousOmega, targetOmega, relaxationFactor * 0.85);
            var limitedEddyViscosity = ComputeLimitedEddyViscosity(
                freestreamBoundary.Density,
                updatedK,
                updatedOmega,
                strainProxy,
                simulationCase.Medium.DynamicViscosityPascalSeconds,
                blend);

            turbulence.TurbulentKineticEnergy[cellIndex] = updatedK;
            turbulence.SpecificDissipationRate[cellIndex] = updatedOmega;
            turbulence.EddyViscosity[cellIndex] = limitedEddyViscosity;
            turbulence.TurbulentKineticEnergyResidual[cellIndex] = Math.Max(
                turbulence.TurbulentKineticEnergyResidual[cellIndex],
                Math.Abs(updatedK - previousK));
            turbulence.SpecificDissipationRateResidual[cellIndex] = Math.Max(
                turbulence.SpecificDissipationRateResidual[cellIndex],
                Math.Abs(updatedOmega - previousOmega));

            maximumKResidual = Math.Max(maximumKResidual, turbulence.TurbulentKineticEnergyResidual[cellIndex]);
            maximumOmegaResidual = Math.Max(maximumOmegaResidual, turbulence.SpecificDissipationRateResidual[cellIndex]);
            maximumEddyViscosity = Math.Max(maximumEddyViscosity, limitedEddyViscosity);
        }

        return new TurbulenceStepMetrics(maximumKResidual, maximumOmegaResidual, maximumEddyViscosity);
    }

    private static double ComputeBlendFactor(double wallDistanceMeters, double referenceChord)
    {
        var ratio = wallDistanceMeters / Math.Max(referenceChord * 0.08, 1.0e-6);
        return 1.0 / (1.0 + (ratio * ratio));
    }

    private static double ComputeLimitedEddyViscosity(
        double density,
        double turbulentKineticEnergy,
        double specificDissipationRate,
        double strainProxy,
        double molecularViscosity,
        double blend)
    {
        var denominator = Math.Max(A1 * specificDissipationRate, strainProxy + 1.0e-6);
        var unbounded = density * A1 * turbulentKineticEnergy / denominator;
        return Math.Clamp(unbounded, 0.0, molecularViscosity * (120.0 + (80.0 * blend)));
    }
}
