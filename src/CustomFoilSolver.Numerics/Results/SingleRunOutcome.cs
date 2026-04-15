using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Meshing.Contracts;

namespace CustomFoilSolver.Numerics.Results;

public enum SolveTerminalStatus
{
    Converged,
    Stalled,
    Diverged,
    IterationLimitReached,
}

public sealed record SingleRunResidualSample(
    int Iteration,
    double MaximumMassResidual,
    double L2MassResidual,
    double BoundaryMassImbalance,
    double MaximumKResidual,
    double MaximumOmegaResidual,
    double MaximumEddyViscosity,
    double MinimumDensity,
    double MaximumDensity,
    double MaximumMomentumXResidual = 0.0,
    double MaximumMomentumYResidual = 0.0,
    double MaximumPressureCorrection = 0.0,
    LinearSolveEvidence? MomentumXLinearSolve = null,
    LinearSolveEvidence? MomentumYLinearSolve = null,
    LinearSolveEvidence? PressureCorrectionLinearSolve = null,
    LinearSolveEvidence? KLinearSolve = null,
    LinearSolveEvidence? OmegaLinearSolve = null,
    int PressureCorrectionSweepCount = 0,
    double IterationSolveMilliseconds = 0.0,
    TransportDiscretizationKind TransportScheme = TransportDiscretizationKind.FirstOrderUpwind,
    double MinimumGaugePressure = 0.0,
    double MaximumGaugePressure = 0.0,
    int PressureFloorHitCount = 0,
    int PressureFloorActiveCellCount = 0,
    double MinimumAppliedPressureCorrection = 0.0,
    double MaximumAppliedPressureCorrection = 0.0)
{
    public int Iteration { get; } = Iteration > 0
        ? Iteration
        : throw new ArgumentOutOfRangeException(nameof(Iteration), "Iteration must be positive.");

    public double MaximumMassResidual { get; } = MaximumMassResidual >= 0.0 && double.IsFinite(MaximumMassResidual)
        ? MaximumMassResidual
        : throw new ArgumentOutOfRangeException(nameof(MaximumMassResidual), "Maximum mass residual must be finite and zero or greater.");

    public double L2MassResidual { get; } = L2MassResidual >= 0.0 && double.IsFinite(L2MassResidual)
        ? L2MassResidual
        : throw new ArgumentOutOfRangeException(nameof(L2MassResidual), "L2 mass residual must be finite and zero or greater.");

    public double BoundaryMassImbalance { get; } = double.IsFinite(BoundaryMassImbalance)
        ? BoundaryMassImbalance
        : throw new ArgumentOutOfRangeException(nameof(BoundaryMassImbalance), "Boundary mass imbalance must be finite.");

    public double MaximumKResidual { get; } = MaximumKResidual >= 0.0 && double.IsFinite(MaximumKResidual)
        ? MaximumKResidual
        : throw new ArgumentOutOfRangeException(nameof(MaximumKResidual), "Maximum k residual must be finite and zero or greater.");

    public double MaximumOmegaResidual { get; } = MaximumOmegaResidual >= 0.0 && double.IsFinite(MaximumOmegaResidual)
        ? MaximumOmegaResidual
        : throw new ArgumentOutOfRangeException(nameof(MaximumOmegaResidual), "Maximum omega residual must be finite and zero or greater.");

    public double MaximumEddyViscosity { get; } = MaximumEddyViscosity >= 0.0 && double.IsFinite(MaximumEddyViscosity)
        ? MaximumEddyViscosity
        : throw new ArgumentOutOfRangeException(nameof(MaximumEddyViscosity), "Maximum eddy viscosity must be finite and zero or greater.");

    public double MinimumDensity { get; } = MinimumDensity > 0.0 && double.IsFinite(MinimumDensity)
        ? MinimumDensity
        : throw new ArgumentOutOfRangeException(nameof(MinimumDensity), "Minimum density must be finite and positive.");

    public double MaximumDensity { get; } = MaximumDensity >= MinimumDensity && double.IsFinite(MaximumDensity)
        ? MaximumDensity
        : throw new ArgumentOutOfRangeException(nameof(MaximumDensity), "Maximum density must be finite and greater than or equal to minimum density.");

    public double MaximumMomentumXResidual { get; } = MaximumMomentumXResidual >= 0.0 && double.IsFinite(MaximumMomentumXResidual)
        ? MaximumMomentumXResidual
        : throw new ArgumentOutOfRangeException(nameof(MaximumMomentumXResidual), "Maximum x-momentum residual must be finite and zero or greater.");

    public double MaximumMomentumYResidual { get; } = MaximumMomentumYResidual >= 0.0 && double.IsFinite(MaximumMomentumYResidual)
        ? MaximumMomentumYResidual
        : throw new ArgumentOutOfRangeException(nameof(MaximumMomentumYResidual), "Maximum y-momentum residual must be finite and zero or greater.");

    public double MaximumPressureCorrection { get; } = MaximumPressureCorrection >= 0.0 && double.IsFinite(MaximumPressureCorrection)
        ? MaximumPressureCorrection
        : throw new ArgumentOutOfRangeException(nameof(MaximumPressureCorrection), "Maximum pressure correction must be finite and zero or greater.");

    public LinearSolveEvidence? MomentumXLinearSolve { get; } = MomentumXLinearSolve;

    public LinearSolveEvidence? MomentumYLinearSolve { get; } = MomentumYLinearSolve;

    public LinearSolveEvidence? PressureCorrectionLinearSolve { get; } = PressureCorrectionLinearSolve;

    public LinearSolveEvidence? KLinearSolve { get; } = KLinearSolve;

    public LinearSolveEvidence? OmegaLinearSolve { get; } = OmegaLinearSolve;

    public int PressureCorrectionSweepCount { get; } = PressureCorrectionSweepCount >= 0
        ? PressureCorrectionSweepCount
        : throw new ArgumentOutOfRangeException(nameof(PressureCorrectionSweepCount), "Pressure correction sweep count must be zero or greater.");

    public double IterationSolveMilliseconds { get; } = IterationSolveMilliseconds >= 0.0 && double.IsFinite(IterationSolveMilliseconds)
        ? IterationSolveMilliseconds
        : throw new ArgumentOutOfRangeException(nameof(IterationSolveMilliseconds), "Iteration solve time must be finite and zero or greater.");

    public TransportDiscretizationKind TransportScheme { get; } = Enum.IsDefined(TransportScheme)
        ? TransportScheme
        : throw new ArgumentOutOfRangeException(nameof(TransportScheme), "Transport scheme must be a known enum value.");

    public double MinimumGaugePressure { get; } = double.IsFinite(MinimumGaugePressure)
        ? MinimumGaugePressure
        : throw new ArgumentOutOfRangeException(nameof(MinimumGaugePressure), "Minimum gauge pressure must be finite.");

    public double MaximumGaugePressure { get; } = double.IsFinite(MaximumGaugePressure) && MaximumGaugePressure >= MinimumGaugePressure
        ? MaximumGaugePressure
        : throw new ArgumentOutOfRangeException(nameof(MaximumGaugePressure), "Maximum gauge pressure must be finite and greater than or equal to minimum gauge pressure.");

    public int PressureFloorHitCount { get; } = PressureFloorHitCount >= 0
        ? PressureFloorHitCount
        : throw new ArgumentOutOfRangeException(nameof(PressureFloorHitCount), "Pressure-floor hit count must be zero or greater.");

    public int PressureFloorActiveCellCount { get; } = PressureFloorActiveCellCount >= 0
        ? PressureFloorActiveCellCount
        : throw new ArgumentOutOfRangeException(nameof(PressureFloorActiveCellCount), "Pressure-floor active cell count must be zero or greater.");

    public double MinimumAppliedPressureCorrection { get; } = double.IsFinite(MinimumAppliedPressureCorrection)
        ? MinimumAppliedPressureCorrection
        : throw new ArgumentOutOfRangeException(nameof(MinimumAppliedPressureCorrection), "Minimum applied pressure correction must be finite.");

    public double MaximumAppliedPressureCorrection { get; } = double.IsFinite(MaximumAppliedPressureCorrection)
        && MaximumAppliedPressureCorrection >= MinimumAppliedPressureCorrection
        ? MaximumAppliedPressureCorrection
        : throw new ArgumentOutOfRangeException(nameof(MaximumAppliedPressureCorrection), "Maximum applied pressure correction must be finite and greater than or equal to minimum applied pressure correction.");
}

public sealed record SingleRunForceSample(
    int Iteration,
    double ForceX,
    double ForceY,
    double Lift,
    double Drag,
    double Cx,
    double Cy)
{
    public int Iteration { get; } = Iteration > 0
        ? Iteration
        : throw new ArgumentOutOfRangeException(nameof(Iteration), "Iteration must be positive.");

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
}

public sealed record SingleRunTerminationEvidence(
    SolveTerminalStatus Status,
    string ReasonCode,
    int ResidualWindow,
    int ForceWindow,
    bool MinimumIterationsSatisfied,
    double? ResidualImprovementRatio,
    double? MaximumRecentForceDelta,
    double? RunawayGrowthRatio,
    int TriggerIteration)
{
    public SolveTerminalStatus Status { get; } = Enum.IsDefined(Status)
        ? Status
        : throw new ArgumentOutOfRangeException(nameof(Status), "Terminal status must be a known enum value.");

    public string ReasonCode { get; } = string.IsNullOrWhiteSpace(ReasonCode)
        ? throw new ArgumentException("Reason code is required.", nameof(ReasonCode))
        : ReasonCode;

    public int ResidualWindow { get; } = ResidualWindow >= 0
        ? ResidualWindow
        : throw new ArgumentOutOfRangeException(nameof(ResidualWindow), "Residual window must be zero or greater.");

    public int ForceWindow { get; } = ForceWindow >= 0
        ? ForceWindow
        : throw new ArgumentOutOfRangeException(nameof(ForceWindow), "Force window must be zero or greater.");

    public double? ResidualImprovementRatio { get; } = ResidualImprovementRatio is null || (ResidualImprovementRatio.Value >= 0.0 && double.IsFinite(ResidualImprovementRatio.Value))
        ? ResidualImprovementRatio
        : throw new ArgumentOutOfRangeException(nameof(ResidualImprovementRatio), "Residual improvement ratio must be finite and zero or greater when present.");

    public double? MaximumRecentForceDelta { get; } = MaximumRecentForceDelta is null || (MaximumRecentForceDelta.Value >= 0.0 && double.IsFinite(MaximumRecentForceDelta.Value))
        ? MaximumRecentForceDelta
        : throw new ArgumentOutOfRangeException(nameof(MaximumRecentForceDelta), "Maximum recent force delta must be finite and zero or greater when present.");

    public double? RunawayGrowthRatio { get; } = RunawayGrowthRatio is null || (RunawayGrowthRatio.Value >= 0.0 && double.IsFinite(RunawayGrowthRatio.Value))
        ? RunawayGrowthRatio
        : throw new ArgumentOutOfRangeException(nameof(RunawayGrowthRatio), "Runaway growth ratio must be finite and zero or greater when present.");

    public int TriggerIteration { get; } = TriggerIteration > 0
        ? TriggerIteration
        : throw new ArgumentOutOfRangeException(nameof(TriggerIteration), "Trigger iteration must be positive.");
}

public sealed record SingleRunEvidence(
    IReadOnlyList<SingleRunResidualSample> ResidualHistory,
    IReadOnlyList<SingleRunForceSample> ForceHistory,
    SingleRunTerminationEvidence Termination)
{
    public IReadOnlyList<SingleRunResidualSample> ResidualHistory { get; } = ResidualHistory ?? throw new ArgumentNullException(nameof(ResidualHistory));

    public IReadOnlyList<SingleRunForceSample> ForceHistory { get; } = ForceHistory ?? throw new ArgumentNullException(nameof(ForceHistory));

    public SingleRunTerminationEvidence Termination { get; } = Termination ?? throw new ArgumentNullException(nameof(Termination));
}

public sealed record SingleRunMediumProvenance(
    string Name,
    WorkingMediumPreset? Preset,
    double DensityKilogramsPerCubicMeter,
    double DynamicViscosityPascalSeconds,
    double ReferenceSpeedOfSoundMetersPerSecond,
    string PropertyProvenance = "Unspecified medium property provenance.",
    WorkingMediumThermodynamicState? ThermodynamicState = null)
{
    public string Name { get; } = string.IsNullOrWhiteSpace(Name)
        ? throw new ArgumentException("Medium name is required.", nameof(Name))
        : Name;

    public double DensityKilogramsPerCubicMeter { get; } = DensityKilogramsPerCubicMeter > 0.0 && double.IsFinite(DensityKilogramsPerCubicMeter)
        ? DensityKilogramsPerCubicMeter
        : throw new ArgumentOutOfRangeException(nameof(DensityKilogramsPerCubicMeter), "Medium density must be finite and positive.");

    public double DynamicViscosityPascalSeconds { get; } = DynamicViscosityPascalSeconds > 0.0 && double.IsFinite(DynamicViscosityPascalSeconds)
        ? DynamicViscosityPascalSeconds
        : throw new ArgumentOutOfRangeException(nameof(DynamicViscosityPascalSeconds), "Dynamic viscosity must be finite and positive.");

    public double ReferenceSpeedOfSoundMetersPerSecond { get; } = ReferenceSpeedOfSoundMetersPerSecond > 0.0 && double.IsFinite(ReferenceSpeedOfSoundMetersPerSecond)
        ? ReferenceSpeedOfSoundMetersPerSecond
        : throw new ArgumentOutOfRangeException(nameof(ReferenceSpeedOfSoundMetersPerSecond), "Reference speed of sound must be finite and positive.");

    public string PropertyProvenance { get; } = string.IsNullOrWhiteSpace(PropertyProvenance)
        ? throw new ArgumentException("Medium property provenance is required.", nameof(PropertyProvenance))
        : PropertyProvenance;

    public WorkingMediumThermodynamicState? ThermodynamicState { get; } = ThermodynamicState;
}

public sealed record SingleRunOperatingConditionsProvenance(
    double SpeedMetersPerSecond,
    double AngleOfAttackDegrees,
    double MachNumber,
    double MachLimit,
    OperatingEnvelopeStatus EnvelopeStatus,
    double ChordReynoldsNumber)
{
    public double SpeedMetersPerSecond { get; } = SpeedMetersPerSecond > 0.0 && double.IsFinite(SpeedMetersPerSecond)
        ? SpeedMetersPerSecond
        : throw new ArgumentOutOfRangeException(nameof(SpeedMetersPerSecond), "Freestream speed must be finite and positive.");

    public double AngleOfAttackDegrees { get; } = double.IsFinite(AngleOfAttackDegrees)
        ? AngleOfAttackDegrees
        : throw new ArgumentOutOfRangeException(nameof(AngleOfAttackDegrees), "Angle of attack must be finite.");

    public double MachNumber { get; } = MachNumber >= 0.0 && double.IsFinite(MachNumber)
        ? MachNumber
        : throw new ArgumentOutOfRangeException(nameof(MachNumber), "Mach number must be finite and zero or greater.");

    public double MachLimit { get; } = MachLimit > 0.0 && double.IsFinite(MachLimit)
        ? MachLimit
        : throw new ArgumentOutOfRangeException(nameof(MachLimit), "Mach limit must be finite and positive.");

    public OperatingEnvelopeStatus EnvelopeStatus { get; } = Enum.IsDefined(EnvelopeStatus)
        ? EnvelopeStatus
        : throw new ArgumentOutOfRangeException(nameof(EnvelopeStatus), "Envelope status must be a known enum value.");

    public double ChordReynoldsNumber { get; } = ChordReynoldsNumber > 0.0 && double.IsFinite(ChordReynoldsNumber)
        ? ChordReynoldsNumber
        : throw new ArgumentOutOfRangeException(nameof(ChordReynoldsNumber), "Chord Reynolds number must be finite and positive.");
}

public sealed record SingleRunWallSpacingProvenance(
    string AssumptionId,
    double ReferenceReynoldsNumber,
    double TargetWallYPlus,
    double FirstLayerHeight,
    string Notes)
{
    public string AssumptionId { get; } = string.IsNullOrWhiteSpace(AssumptionId)
        ? throw new ArgumentException("Wall-spacing assumption id is required.", nameof(AssumptionId))
        : AssumptionId;

    public double ReferenceReynoldsNumber { get; } = ReferenceReynoldsNumber > 0.0 && double.IsFinite(ReferenceReynoldsNumber)
        ? ReferenceReynoldsNumber
        : throw new ArgumentOutOfRangeException(nameof(ReferenceReynoldsNumber), "Reference Reynolds number must be finite and positive.");

    public double TargetWallYPlus { get; } = TargetWallYPlus > 0.0 && double.IsFinite(TargetWallYPlus)
        ? TargetWallYPlus
        : throw new ArgumentOutOfRangeException(nameof(TargetWallYPlus), "Target wall y+ must be finite and positive.");

    public double FirstLayerHeight { get; } = FirstLayerHeight > 0.0 && double.IsFinite(FirstLayerHeight)
        ? FirstLayerHeight
        : throw new ArgumentOutOfRangeException(nameof(FirstLayerHeight), "First-layer height must be finite and positive.");

    public string Notes { get; } = string.IsNullOrWhiteSpace(Notes)
        ? throw new ArgumentException("Wall-spacing notes are required.", nameof(Notes))
        : Notes;
}

public sealed record SingleRunMeshProvenance(
    MeshGenerationPreset Preset,
    double ReferenceChord,
    bool WarningsIssued,
    string OverrideSummary,
    SingleRunWallSpacingProvenance WallSpacing)
{
    public MeshGenerationPreset Preset { get; } = Enum.IsDefined(Preset)
        ? Preset
        : throw new ArgumentOutOfRangeException(nameof(Preset), "Mesh preset must be a known enum value.");

    public double ReferenceChord { get; } = ReferenceChord > 0.0 && double.IsFinite(ReferenceChord)
        ? ReferenceChord
        : throw new ArgumentOutOfRangeException(nameof(ReferenceChord), "Reference chord must be finite and positive.");

    public string OverrideSummary { get; } = string.IsNullOrWhiteSpace(OverrideSummary)
        ? throw new ArgumentException("Override summary is required.", nameof(OverrideSummary))
        : OverrideSummary;

    public SingleRunWallSpacingProvenance WallSpacing { get; } = WallSpacing ?? throw new ArgumentNullException(nameof(WallSpacing));
}

public sealed record SingleRunReferenceConventions(
    double ReferenceArea,
    double UnitSpan,
    string ChordSource,
    string AreaConvention,
    string AxisConvention)
{
    public double ReferenceArea { get; } = ReferenceArea > 0.0 && double.IsFinite(ReferenceArea)
        ? ReferenceArea
        : throw new ArgumentOutOfRangeException(nameof(ReferenceArea), "Reference area must be finite and positive.");

    public double UnitSpan { get; } = UnitSpan > 0.0 && double.IsFinite(UnitSpan)
        ? UnitSpan
        : throw new ArgumentOutOfRangeException(nameof(UnitSpan), "Unit span must be finite and positive.");

    public string ChordSource { get; } = string.IsNullOrWhiteSpace(ChordSource)
        ? throw new ArgumentException("Chord source is required.", nameof(ChordSource))
        : ChordSource;

    public string AreaConvention { get; } = string.IsNullOrWhiteSpace(AreaConvention)
        ? throw new ArgumentException("Area convention is required.", nameof(AreaConvention))
        : AreaConvention;

    public string AxisConvention { get; } = string.IsNullOrWhiteSpace(AxisConvention)
        ? throw new ArgumentException("Axis convention is required.", nameof(AxisConvention))
        : AxisConvention;
}

public sealed record SingleRunTurbulenceProvenance(TurbulenceModelKind ModelKind, string ModelId)
{
    public TurbulenceModelKind ModelKind { get; } = Enum.IsDefined(ModelKind)
        ? ModelKind
        : throw new ArgumentOutOfRangeException(nameof(ModelKind), "Model kind must be a known enum value.");

    public string ModelId { get; } = string.IsNullOrWhiteSpace(ModelId)
        ? throw new ArgumentException("Model id is required.", nameof(ModelId))
        : ModelId;
}

public sealed record SingleRunProvenance(
    SingleRunMediumProvenance Medium,
    SingleRunOperatingConditionsProvenance OperatingConditions,
    SingleRunMeshProvenance Mesh,
    SingleRunReferenceConventions ReferenceConventions,
    SingleRunTurbulenceProvenance Turbulence,
    int IterationCap)
{
    public SingleRunMediumProvenance Medium { get; } = Medium ?? throw new ArgumentNullException(nameof(Medium));

    public SingleRunOperatingConditionsProvenance OperatingConditions { get; } = OperatingConditions ?? throw new ArgumentNullException(nameof(OperatingConditions));

    public SingleRunMeshProvenance Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));

    public SingleRunReferenceConventions ReferenceConventions { get; } = ReferenceConventions ?? throw new ArgumentNullException(nameof(ReferenceConventions));

    public SingleRunTurbulenceProvenance Turbulence { get; } = Turbulence ?? throw new ArgumentNullException(nameof(Turbulence));

    public int IterationCap { get; } = IterationCap > 0
        ? IterationCap
        : throw new ArgumentOutOfRangeException(nameof(IterationCap), "Iteration cap must be positive.");

    public static SingleRunProvenance FromSimulationCase(
        SimulationCase simulationCase,
        TurbulenceModelKind modelKind,
        string modelId,
        int iterationCap)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);

        var meshRecipe = simulationCase.Mesh.Recipe;
        var wallSpacing = meshRecipe.WallSpacing;
        var conventions = meshRecipe.ReferenceConventions;
        var chordReynoldsNumber =
            (simulationCase.Medium.DensityKilogramsPerCubicMeter
             * simulationCase.Freestream.SpeedMetersPerSecond
             * meshRecipe.ReferenceChord)
            / simulationCase.Medium.DynamicViscosityPascalSeconds;

        return new SingleRunProvenance(
            new SingleRunMediumProvenance(
                simulationCase.Medium.Name,
                simulationCase.Medium.Preset,
                simulationCase.Medium.DensityKilogramsPerCubicMeter,
                simulationCase.Medium.DynamicViscosityPascalSeconds,
                simulationCase.Medium.ReferenceSpeedOfSoundMetersPerSecond,
                simulationCase.Medium.PropertyProvenance,
                simulationCase.Medium.ThermodynamicState),
            new SingleRunOperatingConditionsProvenance(
                simulationCase.Freestream.SpeedMetersPerSecond,
                simulationCase.Freestream.AngleOfAttackDegrees,
                simulationCase.EnvelopeAssessment.MachNumber,
                simulationCase.EnvelopeAssessment.MachLimit,
                simulationCase.EnvelopeAssessment.Status,
                chordReynoldsNumber),
            new SingleRunMeshProvenance(
                meshRecipe.Preset,
                meshRecipe.ReferenceChord,
                meshRecipe.WarningsIssued,
                meshRecipe.OverrideSummary,
                new SingleRunWallSpacingProvenance(
                    wallSpacing.AssumptionId,
                    wallSpacing.ReferenceReynoldsNumber,
                    wallSpacing.TargetWallYPlus,
                    wallSpacing.FirstLayerHeight,
                    wallSpacing.Notes)),
            new SingleRunReferenceConventions(
                conventions.ReferenceArea,
                conventions.UnitSpan,
                conventions.ChordSource,
                conventions.AreaConvention,
                conventions.AxisConvention),
            new SingleRunTurbulenceProvenance(modelKind, modelId),
            iterationCap);
    }
}

public sealed record SingleRunOutcome(
    SolveTerminalStatus Status,
    SingleRunResult? Outputs,
    SingleRunEvidence Evidence,
    SingleRunProvenance Provenance,
    IReadOnlyList<CaseValidationDiagnostic> Warnings)
{
    public SolveTerminalStatus Status { get; } = Enum.IsDefined(Status)
        ? Status
        : throw new ArgumentOutOfRangeException(nameof(Status), "Terminal status must be a known enum value.");

    public SingleRunResult? Outputs { get; } = Status switch
    {
        SolveTerminalStatus.Converged when Outputs is null => throw new ArgumentException(
            "Outputs are required when status is Converged.",
            nameof(Outputs)),
        SolveTerminalStatus.Converged => Outputs,
        _ when Outputs is not null => throw new ArgumentException(
            "Outputs must be null unless status is Converged.",
            nameof(Outputs)),
        _ => null,
    };

    public SingleRunEvidence Evidence { get; } = Evidence ?? throw new ArgumentNullException(nameof(Evidence));

    public SingleRunProvenance Provenance { get; } = Provenance ?? throw new ArgumentNullException(nameof(Provenance));

    public IReadOnlyList<CaseValidationDiagnostic> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));
}
