using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;

namespace CustomFoilSolver.Numerics.Turbulence;

public sealed record TurbulenceStepMetrics(
    double MaximumKResidual,
    double MaximumOmegaResidual,
    double MaximumEddyViscosity,
    LinearSolveEvidence? KLinearSolve = null,
    LinearSolveEvidence? OmegaLinearSolve = null)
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

    public LinearSolveEvidence? KLinearSolve { get; } = KLinearSolve;

    public LinearSolveEvidence? OmegaLinearSolve { get; } = OmegaLinearSolve;
}

public class StandardKOmegaModel
{
    internal const double BetaStar = 0.09;
    internal const double KFloor = 1.0e-8;
    internal const double OmegaFloor = 1.0e-6;
    internal const double StartupEddyViscosityCapRatio = 10.0;
    internal const double DynamicEddyViscosityCapRatio = 50.0;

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
            var k = Math.Max(KFloor, freestreamK);
            var omega = Math.Max(
                ComputeWallLimitedOmega(simulationCase, wallDistance.DistanceToWall[cellIndex], density),
                freestreamOmega);

            turbulence.TurbulentKineticEnergy[cellIndex] = k;
            turbulence.SpecificDissipationRate[cellIndex] = omega;
            turbulence.EddyViscosity[cellIndex] = ComputeInitializationEddyViscosity(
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
        double relaxationFactor,
        RansNumericalControls? numericalControls = null,
        TransportDiscretizationKind transportScheme = TransportDiscretizationKind.FirstOrderUpwind,
        TurbulenceInitializationPolicy? initialization = null)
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

        return new KOmegaTransportSolver(mesh).Advance(
            simulationCase,
            flowFields,
            turbulence,
            wallDistance,
            freestreamBoundary,
            useSst: false,
            initialization ?? TurbulenceInitializationPolicy.CreateDocumentedDefault(simulationCase.Mesh.Recipe.ReferenceChord),
            relaxationFactor,
            numericalControls,
            transportScheme);
    }

    protected virtual double ComputeEddyViscosity(
        double density,
        double turbulentKineticEnergy,
        double specificDissipationRate,
        double molecularViscosity)
    {
        var eddyViscosity = density * turbulentKineticEnergy / Math.Max(specificDissipationRate, OmegaFloor);
        return Math.Clamp(eddyViscosity, 0.0, molecularViscosity * DynamicEddyViscosityCapRatio);
    }

    internal static double ComputeFreestreamK(double freestreamSpeed, double turbulenceIntensity)
    {
        return Math.Max(KFloor, 1.5 * Math.Pow(freestreamSpeed * turbulenceIntensity, 2.0));
    }

    internal static double ComputeFreestreamOmega(double freestreamK, double lengthScaleMeters)
    {
        return Math.Max(OmegaFloor, Math.Sqrt(Math.Max(freestreamK, KFloor)) / Math.Max(lengthScaleMeters, 1.0e-6));
    }

    protected static double ComputeWallBias(double wallDistanceMeters, double referenceChord)
    {
        var decayLength = Math.Max(referenceChord * 0.12, 1.0e-6);
        return 1.0 + Math.Exp(-wallDistanceMeters / decayLength);
    }

    protected virtual double ComputeInitializationEddyViscosity(
        double density,
        double turbulentKineticEnergy,
        double specificDissipationRate,
        double molecularViscosity)
    {
        var eddyViscosity = density * turbulentKineticEnergy / Math.Max(specificDissipationRate, OmegaFloor);
        return Math.Clamp(eddyViscosity, 0.0, molecularViscosity * StartupEddyViscosityCapRatio);
    }

    protected static double Lerp(double current, double target, double relaxationFactor)
    {
        return current + (relaxationFactor * (target - current));
    }

    internal static double ComputeWallLimitedOmega(
        SimulationCase simulationCase,
        double wallDistanceMeters,
        double density)
    {
        var numerator = 6.0 * simulationCase.Medium.DynamicViscosityPascalSeconds;
        var denominator = density * BetaStar * Math.Pow(Math.Max(wallDistanceMeters, 1.0e-6), 2.0);
        return Math.Max(OmegaFloor, numerator / denominator);
    }
}
