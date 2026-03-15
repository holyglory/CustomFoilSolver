using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;

namespace CustomFoilSolver.Cases.Tests.Contracts;

public sealed class TurbulenceRunContractTests
{
    [Fact]
    public void Create_applies_documented_defaults_when_initialization_is_omitted()
    {
        var simulationCase = CreateSimulationCase();

        var request = TurbulentRunRequest.Create(
            simulationCase,
            TurbulenceModelKind.StandardKOmega);

        Assert.Equal(TurbulenceModelKind.StandardKOmega, request.ModelKind);
        Assert.True(request.UsesDocumentedDefaultInitialization);
        Assert.Equal(TurbulenceInitializationPolicy.DocumentedDefaultIntensity, request.Initialization.TurbulenceIntensity, 12);
        Assert.Equal(0.07 * simulationCase.Mesh.Recipe.ReferenceChord, request.Initialization.LengthScaleMeters, 12);
    }

    [Fact]
    public void Create_preserves_explicit_turbulence_initialization()
    {
        var simulationCase = CreateSimulationCase();
        var initialization = TurbulenceInitializationPolicy.Explicit(
            turbulenceIntensity: 0.025,
            lengthScaleMeters: 0.12);

        var request = TurbulentRunRequest.Create(
            simulationCase,
            TurbulenceModelKind.SstKOmega,
            initialization);

        Assert.Equal(TurbulenceModelKind.SstKOmega, request.ModelKind);
        Assert.False(request.UsesDocumentedDefaultInitialization);
        Assert.Equal(initialization, request.Initialization);
    }

    [Fact]
    public void Create_supports_dual_time_urans_and_sst_transition_pairing()
    {
        var simulationCase = CreateSimulationCase();

        var request = TurbulentRunRequest.Create(
            simulationCase,
            TurbulenceModelKind.SstKOmega,
            initialization: null,
            flowRegime: FlowRegimeKind.DualTimeUrans,
            transitionModel: TransitionModelKind.LangtryMenter2009);

        Assert.Equal(FlowRegimeKind.DualTimeUrans, request.FlowRegime);
        Assert.Equal(TransitionModelKind.LangtryMenter2009, request.TransitionModel);
    }

    [Fact]
    public void Create_rejects_transition_when_not_using_sst_model()
    {
        var simulationCase = CreateSimulationCase();

        var exception = Assert.Throws<ArgumentException>(() => TurbulentRunRequest.Create(
            simulationCase,
            TurbulenceModelKind.StandardKOmega,
            initialization: null,
            flowRegime: FlowRegimeKind.SteadyRans,
            transitionModel: TransitionModelKind.LangtryMenter2009));

        Assert.Contains("SST", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static SimulationCase CreateSimulationCase()
    {
        var preflight = SimulationCase.TryCreate(
            CreateWallAwareMesh(),
            WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air),
            new FreestreamDefinition(
                speedMetersPerSecond: 38.0,
                angleOfAttackDegrees: 4.0));

        Assert.True(preflight.Accepted);
        Assert.NotNull(preflight.Case);
        return preflight.Case!;
    }

    private static SolverMesh CreateWallAwareMesh()
    {
        var recipe = MeshRecipeMetadata.ForAcceptedMesh(
            MeshGenerationPreset.SolverDefault,
            new MeshWallSpacingAssumption(
                AssumptionId: "phase4-contract-test",
                ReferenceReynoldsNumber: 850_000.0,
                TargetWallYPlus: 1.0,
                FirstLayerHeight: 5.0e-5,
                Notes: "Contract-test wall spacing"),
            referenceChord: 1.0,
            warningsIssued: false,
            overrideSummary: "Preset only",
            referenceConventions: CreateReferenceConventions(referenceChord: 1.0));

        return new SolverMesh(
            Cells: [new SolverCell(0, [0, 1, 2], SolverCellType.CutCell)],
            Faces:
            [
                new SolverFace(0, new SolverPoint(0.0, 0.0), new SolverPoint(1.0, 0.0), 0, null, "body-main"),
                new SolverFace(1, new SolverPoint(1.0, 0.0), new SolverPoint(0.25, 1.0), 0, null, "farfield-upper"),
                new SolverFace(2, new SolverPoint(0.25, 1.0), new SolverPoint(0.0, 0.0), 0, null, "farfield-lower"),
            ],
            Boundaries:
            [
                new SolverBoundarySegment("body-main", SolverBoundaryType.Wall, "main", [0]),
                new SolverBoundarySegment("farfield-upper", SolverBoundaryType.Farfield, null, [1]),
                new SolverBoundarySegment("farfield-lower", SolverBoundaryType.Farfield, null, [2]),
            ],
            BodyIdentities: [new SolverBodyIdentity("main", "Main element", 0)],
            Recipe: recipe);
    }

    private static MeshReferenceConventions CreateReferenceConventions(double referenceChord)
    {
        return new MeshReferenceConventions(
            ReferenceArea: referenceChord,
            UnitSpan: 1.0,
            ChordSource: "ExplicitPhysicalChord",
            AreaConvention: "ReferenceChordTimesUnitSpan",
            AxisConvention: "FreestreamAxes");
    }
}
