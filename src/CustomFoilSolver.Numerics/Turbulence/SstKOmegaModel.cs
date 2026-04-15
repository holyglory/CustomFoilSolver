using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;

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
        double relaxationFactor,
        RansNumericalControls? numericalControls = null,
        TransportDiscretizationKind transportScheme = TransportDiscretizationKind.FirstOrderUpwind,
        TurbulenceInitializationPolicy? initialization = null)
    {
        return new KOmegaTransportSolver(mesh).Advance(
            simulationCase,
            flowFields,
            turbulence,
            wallDistance,
            freestreamBoundary,
            useSst: true,
            initialization ?? TurbulenceInitializationPolicy.CreateDocumentedDefault(simulationCase.Mesh.Recipe.ReferenceChord),
            relaxationFactor,
            numericalControls,
            transportScheme);
    }
}
