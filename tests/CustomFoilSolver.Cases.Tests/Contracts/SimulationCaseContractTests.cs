using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;

namespace CustomFoilSolver.Cases.Tests.Contracts;

public sealed class SimulationCaseContractTests
{
    [Fact]
    public void WorkingMediumDefinition_supports_documented_air_preset()
    {
        var medium = WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air);

        Assert.Equal(WorkingMediumPreset.Air, medium.Preset);
        Assert.Equal("Air", medium.Name);
        Assert.Equal(1.225, medium.DensityKilogramsPerCubicMeter, 3);
        Assert.Equal(1.7894e-5, medium.DynamicViscosityPascalSeconds, 9);
        Assert.Equal(340.0, medium.ReferenceSpeedOfSoundMetersPerSecond, 3);
        Assert.NotNull(medium.ThermodynamicState);
        Assert.Equal("Documented preset medium properties.", medium.PropertyProvenance);
    }

    [Fact]
    public void SimulationCase_rejects_invalid_custom_medium_with_structured_errors()
    {
        var mesh = CreateMesh();
        var medium = WorkingMediumDefinition.Custom(
            name: "Broken medium",
            densityKilogramsPerCubicMeter: -1.0,
            dynamicViscosityPascalSeconds: 0.0,
            referenceSpeedOfSoundMetersPerSecond: 200.0);
        var freestream = new FreestreamDefinition(
            speedMetersPerSecond: 40.0,
            angleOfAttackDegrees: 2.0);

        var result = SimulationCase.TryCreate(mesh, medium, freestream);

        Assert.False(result.Accepted);
        Assert.Null(result.Case);
        Assert.True(result.Diagnostics.HasErrors);
        Assert.Contains(
            result.Diagnostics.Errors,
            diagnostic => diagnostic.Code == CaseDiagnosticCodes.MediumDensityInvalid);
        Assert.Contains(
            result.Diagnostics.Errors,
            diagnostic => diagnostic.Code == CaseDiagnosticCodes.MediumViscosityInvalid);
    }

    [Fact]
    public void FreestreamDefinition_derives_direction_from_scalar_speed_and_angle_of_attack()
    {
        var freestream = new FreestreamDefinition(
            speedMetersPerSecond: 72.0,
            angleOfAttackDegrees: 30.0);

        Assert.Equal(72.0, freestream.SpeedMetersPerSecond);
        Assert.Equal(30.0, freestream.AngleOfAttackDegrees);
        Assert.Equal(Math.Sqrt(3.0) / 2.0, freestream.Direction.X, 12);
        Assert.Equal(0.5, freestream.Direction.Y, 12);
    }

    [Fact]
    public void SimulationCase_accepts_warning_only_out_of_envelope_low_mach_case()
    {
        var mesh = CreateMesh();
        var medium = WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air);
        var freestream = new FreestreamDefinition(
            speedMetersPerSecond: 120.0,
            angleOfAttackDegrees: 5.0);

        var result = SimulationCase.TryCreate(mesh, medium, freestream);

        Assert.True(result.Accepted);
        Assert.NotNull(result.Case);
        Assert.NotNull(result.EnvelopeAssessment);
        Assert.Equal(OperatingEnvelopeStatus.Warning, result.EnvelopeAssessment!.Status);
        Assert.Equal(120.0 / 340.0, result.EnvelopeAssessment.MachNumber, 12);
        Assert.True(result.Diagnostics.HasWarnings);
        Assert.Contains(
            result.Diagnostics.Warnings,
            diagnostic => diagnostic.Code == CaseDiagnosticCodes.MachLimitExceededWarning);
    }

    [Fact]
    public void SimulationCase_uses_exact_tunnel_state_speed_of_sound_when_present()
    {
        var mesh = CreateMesh();
        var medium = WorkingMediumDefinition
            .FromPreset(WorkingMediumPreset.Air)
            .WithThermodynamicState(
                new WorkingMediumThermodynamicState(
                    StaticPressurePascal: 98_700.0,
                    StaticTemperatureKelvin: 282.0,
                    DensityKilogramsPerCubicMeter: 1.19,
                    DynamicViscosityPascalSeconds: 1.76e-5,
                    SpeedOfSoundMetersPerSecond: 300.0,
                    ReynoldsNumber: 200_000.0,
                    MachNumber: 0.40,
                    Provenance: "Wind tunnel run sheet"),
                "Exact tunnel state");
        var freestream = new FreestreamDefinition(
            speedMetersPerSecond: 120.0,
            angleOfAttackDegrees: 5.0);

        var result = SimulationCase.TryCreate(mesh, medium, freestream);

        Assert.True(result.Accepted);
        Assert.NotNull(result.EnvelopeAssessment);
        Assert.Equal(0.4, result.EnvelopeAssessment!.MachNumber, 12);
        Assert.Equal("Exact tunnel state", medium.PropertyProvenance);
    }

    private static SolverMesh CreateMesh()
    {
        var recipe = MeshRecipeMetadata.ForAcceptedMesh(
            MeshGenerationPreset.SolverDefault,
            new MeshWallSpacingAssumption(
                AssumptionId: "unit-test",
                ReferenceReynoldsNumber: 1_000_000.0,
                TargetWallYPlus: 1.0,
                FirstLayerHeight: 1.0e-5,
                Notes: "Test mesh"),
            referenceChord: 1.0,
            warningsIssued: false,
            overrideSummary: "Preset only",
            referenceConventions: CreateReferenceConventions(referenceChord: 1.0));

        return new SolverMesh(
            Cells: [new SolverCell(0, [0, 1, 2], SolverCellType.Fluid)],
            Faces:
            [
                new SolverFace(0, new SolverPoint(0.0, 0.0), new SolverPoint(1.0, 0.0), 0, null, "farfield-bottom"),
                new SolverFace(1, new SolverPoint(1.0, 0.0), new SolverPoint(1.0, 1.0), 0, null, "farfield-right"),
                new SolverFace(2, new SolverPoint(1.0, 1.0), new SolverPoint(0.0, 0.0), 0, null, "farfield-top")
            ],
            Boundaries:
            [
                new SolverBoundarySegment("farfield-bottom", SolverBoundaryType.Farfield, null, [0]),
                new SolverBoundarySegment("farfield-right", SolverBoundaryType.Farfield, null, [1]),
                new SolverBoundarySegment("farfield-top", SolverBoundaryType.Farfield, null, [2])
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
