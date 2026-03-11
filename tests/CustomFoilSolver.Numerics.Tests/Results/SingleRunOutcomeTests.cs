using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Surface;
using CustomFoilSolver.Numerics.Tests.TestSupport;

namespace CustomFoilSolver.Numerics.Tests.Results;

public sealed class SingleRunOutcomeTests
{
    [Fact]
    public void CreateProvenance_echoes_operating_conditions_mesh_assumptions_and_reference_conventions()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out _);

        var provenance = SingleRunProvenance.FromSimulationCase(
            simulationCase,
            TurbulenceModelKind.StandardKOmega,
            "wilcox-2006-standard-k-omega",
            iterationCap: 12);

        Assert.Equal("Air", provenance.Medium.Name);
        Assert.Equal(WorkingMediumPreset.Air, provenance.Medium.Preset);
        Assert.Equal(simulationCase.Medium.DensityKilogramsPerCubicMeter, provenance.Medium.DensityKilogramsPerCubicMeter, 12);
        Assert.Equal(simulationCase.Medium.DynamicViscosityPascalSeconds, provenance.Medium.DynamicViscosityPascalSeconds, 12);
        Assert.Equal(simulationCase.Freestream.SpeedMetersPerSecond, provenance.OperatingConditions.SpeedMetersPerSecond, 12);
        Assert.Equal(simulationCase.Freestream.AngleOfAttackDegrees, provenance.OperatingConditions.AngleOfAttackDegrees, 12);
        Assert.Equal(simulationCase.EnvelopeAssessment.MachNumber, provenance.OperatingConditions.MachNumber, 12);
        Assert.Equal(
            simulationCase.Medium.DensityKilogramsPerCubicMeter
            * simulationCase.Freestream.SpeedMetersPerSecond
            * simulationCase.Mesh.Recipe.ReferenceChord
            / simulationCase.Medium.DynamicViscosityPascalSeconds,
            provenance.OperatingConditions.ChordReynoldsNumber,
            6);
        Assert.Equal(simulationCase.Mesh.Recipe.WallSpacing.AssumptionId, provenance.Mesh.WallSpacing.AssumptionId);
        Assert.Equal("ReferenceChordTimesUnitSpan", provenance.ReferenceConventions.AreaConvention);
        Assert.Equal("CanonicalFreestreamPositiveX", provenance.ReferenceConventions.AxisConvention);
        Assert.Equal(simulationCase.Mesh.Recipe.ReferenceConventions.ChordSource, provenance.ReferenceConventions.ChordSource);
        Assert.Equal(12, provenance.IterationCap);
        Assert.Equal(TurbulenceModelKind.StandardKOmega, provenance.Turbulence.ModelKind);
        Assert.Equal("wilcox-2006-standard-k-omega", provenance.Turbulence.ModelId);
    }

    [Fact]
    public void Outcome_can_represent_non_successful_runs_without_fabricating_outputs()
    {
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out _);
        var warning = new CaseValidationDiagnostic(
            CaseDiagnosticCodes.WallResolutionWarning,
            CaseDiagnosticSeverity.Warning,
            "warning");
        var evidence = new SingleRunEvidence(
            ResidualHistory:
            [
                new SingleRunResidualSample(1, 1.0, 0.5, 0.1, 0.2, 0.3, 1.1, 0.9, 1.2),
            ],
            ForceHistory: [],
            Termination: new SingleRunTerminationEvidence(
                SolveTerminalStatus.Diverged,
                "InvalidState",
                ResidualWindow: 0,
                ForceWindow: 0,
                MinimumIterationsSatisfied: false,
                ResidualImprovementRatio: null,
                MaximumRecentForceDelta: null,
                RunawayGrowthRatio: 24.0,
                TriggerIteration: 1));

        var outcome = new SingleRunOutcome(
            SolveTerminalStatus.Diverged,
            null,
            evidence,
            SingleRunProvenance.FromSimulationCase(
                simulationCase,
                TurbulenceModelKind.StandardKOmega,
                "wilcox-2006-standard-k-omega",
                iterationCap: 5),
            [warning]);

        Assert.Equal(SolveTerminalStatus.Diverged, outcome.Status);
        Assert.Null(outcome.Outputs);
        Assert.Single(outcome.Warnings);
        Assert.Equal("InvalidState", outcome.Evidence.Termination.ReasonCode);
    }

    [Fact]
    public void Outcome_preserves_the_finite_single_run_leaf_for_successful_runs()
    {
        var outputs = new SingleRunResult(
            Lift: 1.0,
            Drag: 0.2,
            Cx: 0.02,
            Cy: 0.1,
            ReferenceArea: 1.0,
            CpByBody:
            [
                new SurfacePressureSeries(
                    "main",
                    "Main element",
                    0,
                    [
                        new SurfacePressurePoint(0.0, 0.0, -0.5),
                    ]),
            ],
            Warnings: [],
            Metadata: new SingleRunMetadata(TurbulenceModelKind.SstKOmega, "menter-2003-sst-k-omega"));
        var simulationCase = NumericsTestCaseFactory.CreateMinimalWallCase(out _);

        var outcome = new SingleRunOutcome(
            SolveTerminalStatus.Converged,
            outputs,
            new SingleRunEvidence(
                [new SingleRunResidualSample(1, 1.0, 0.5, 0.0, 0.2, 0.3, 1.1, 0.9, 1.2)],
                [new SingleRunForceSample(1, 0.1, 0.2, 0.3, 0.4, 0.01, 0.02)],
                new SingleRunTerminationEvidence(
                    SolveTerminalStatus.Converged,
                    "ResidualAndForceWindowSatisfied",
                    ResidualWindow: 1,
                    ForceWindow: 1,
                    MinimumIterationsSatisfied: true,
                    ResidualImprovementRatio: 0.1,
                    MaximumRecentForceDelta: 1.0e-4,
                    RunawayGrowthRatio: null,
                    TriggerIteration: 1)),
            SingleRunProvenance.FromSimulationCase(
                simulationCase,
                TurbulenceModelKind.SstKOmega,
                "menter-2003-sst-k-omega",
                iterationCap: 5),
            []);

        Assert.Same(outputs, outcome.Outputs);
        Assert.Equal(TurbulenceModelKind.SstKOmega, outcome.Outputs!.ModelKind);
    }
}
