using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Meshing.Domain;

namespace CustomFoilSolver.Cases.Contracts;

public enum WorkingMediumPreset
{
    Air,
    Water,
}

public enum OperatingEnvelopeStatus
{
    Accepted,
    Warning,
}

public sealed record WorkingMediumDefinition
{
    private WorkingMediumDefinition(
        string name,
        WorkingMediumPreset? preset,
        double densityKilogramsPerCubicMeter,
        double dynamicViscosityPascalSeconds,
        double referenceSpeedOfSoundMetersPerSecond)
    {
        Name = name;
        Preset = preset;
        DensityKilogramsPerCubicMeter = densityKilogramsPerCubicMeter;
        DynamicViscosityPascalSeconds = dynamicViscosityPascalSeconds;
        ReferenceSpeedOfSoundMetersPerSecond = referenceSpeedOfSoundMetersPerSecond;
    }

    public string Name { get; }

    public WorkingMediumPreset? Preset { get; }

    public double DensityKilogramsPerCubicMeter { get; }

    public double DynamicViscosityPascalSeconds { get; }

    public double ReferenceSpeedOfSoundMetersPerSecond { get; }

    public bool IsPreset => Preset is not null;

    public static WorkingMediumDefinition FromPreset(WorkingMediumPreset preset)
    {
        return preset switch
        {
            WorkingMediumPreset.Air => new WorkingMediumDefinition(
                name: "Air",
                preset: preset,
                densityKilogramsPerCubicMeter: 1.225,
                dynamicViscosityPascalSeconds: 1.7894e-5,
                referenceSpeedOfSoundMetersPerSecond: 340.0),
            WorkingMediumPreset.Water => new WorkingMediumDefinition(
                name: "Water",
                preset: preset,
                densityKilogramsPerCubicMeter: 997.0,
                dynamicViscosityPascalSeconds: 8.9e-4,
                referenceSpeedOfSoundMetersPerSecond: 1_480.0),
            _ => throw new ArgumentOutOfRangeException(nameof(preset), "Working medium preset must be a known enum value."),
        };
    }

    public static WorkingMediumDefinition Custom(
        string name,
        double densityKilogramsPerCubicMeter,
        double dynamicViscosityPascalSeconds,
        double referenceSpeedOfSoundMetersPerSecond)
    {
        return new WorkingMediumDefinition(
            name,
            preset: null,
            densityKilogramsPerCubicMeter,
            dynamicViscosityPascalSeconds,
            referenceSpeedOfSoundMetersPerSecond);
    }
}

public sealed record FreestreamDefinition
{
    public FreestreamDefinition(
        double speedMetersPerSecond,
        double angleOfAttackDegrees)
    {
        SpeedMetersPerSecond = speedMetersPerSecond;
        AngleOfAttackDegrees = angleOfAttackDegrees;
    }

    public double SpeedMetersPerSecond { get; }

    public double AngleOfAttackDegrees { get; }

    public SolverPoint Direction
    {
        get
        {
            var angleRadians = AngleOfAttackDegrees * Math.PI / 180.0;
            return new SolverPoint(Math.Cos(angleRadians), Math.Sin(angleRadians));
        }
    }
}

public sealed record OperatingEnvelopeAssessment(
    OperatingEnvelopeStatus Status,
    double MachNumber,
    double MachLimit)
{
    public OperatingEnvelopeStatus Status { get; } = Enum.IsDefined(Status)
        ? Status
        : throw new ArgumentOutOfRangeException(nameof(Status), "Operating envelope status must be a known enum value.");

    public double MachNumber { get; } = MachNumber >= 0.0
        ? MachNumber
        : throw new ArgumentOutOfRangeException(nameof(MachNumber), "Mach number must be zero or greater.");

    public double MachLimit { get; } = MachLimit > 0.0
        ? MachLimit
        : throw new ArgumentOutOfRangeException(nameof(MachLimit), "Mach limit must be positive.");
}

public sealed record SimulationCase(
    SolverMesh Mesh,
    WorkingMediumDefinition Medium,
    FreestreamDefinition Freestream,
    OperatingEnvelopeAssessment EnvelopeAssessment)
{
    public SolverMesh Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));

    public WorkingMediumDefinition Medium { get; } = Medium ?? throw new ArgumentNullException(nameof(Medium));

    public FreestreamDefinition Freestream { get; } = Freestream ?? throw new ArgumentNullException(nameof(Freestream));

    public OperatingEnvelopeAssessment EnvelopeAssessment { get; } = EnvelopeAssessment ?? throw new ArgumentNullException(nameof(EnvelopeAssessment));

    public static SimulationCasePreflightResult TryCreate(
        SolverMesh mesh,
        WorkingMediumDefinition medium,
        FreestreamDefinition freestream)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(medium);
        ArgumentNullException.ThrowIfNull(freestream);

        var errors = new List<CaseValidationDiagnostic>();
        var warnings = new List<CaseValidationDiagnostic>();

        if (string.IsNullOrWhiteSpace(medium.Name))
        {
            errors.Add(new CaseValidationDiagnostic(
                CaseDiagnosticCodes.MediumNameMissing,
                CaseDiagnosticSeverity.Error,
                "Working medium name is required."));
        }

        if (!double.IsFinite(medium.DensityKilogramsPerCubicMeter) || medium.DensityKilogramsPerCubicMeter <= 0.0)
        {
            errors.Add(new CaseValidationDiagnostic(
                CaseDiagnosticCodes.MediumDensityInvalid,
                CaseDiagnosticSeverity.Error,
                "Working medium density must be positive.",
                MeasuredValue: medium.DensityKilogramsPerCubicMeter,
                Threshold: 0.0));
        }

        if (!double.IsFinite(medium.DynamicViscosityPascalSeconds) || medium.DynamicViscosityPascalSeconds <= 0.0)
        {
            errors.Add(new CaseValidationDiagnostic(
                CaseDiagnosticCodes.MediumViscosityInvalid,
                CaseDiagnosticSeverity.Error,
                "Working medium dynamic viscosity must be positive.",
                MeasuredValue: medium.DynamicViscosityPascalSeconds,
                Threshold: 0.0));
        }

        if (!double.IsFinite(medium.ReferenceSpeedOfSoundMetersPerSecond) || medium.ReferenceSpeedOfSoundMetersPerSecond <= 0.0)
        {
            errors.Add(new CaseValidationDiagnostic(
                CaseDiagnosticCodes.MediumReferenceSpeedOfSoundInvalid,
                CaseDiagnosticSeverity.Error,
                "Working medium reference speed of sound must be positive.",
                MeasuredValue: medium.ReferenceSpeedOfSoundMetersPerSecond,
                Threshold: 0.0));
        }

        if (!double.IsFinite(freestream.SpeedMetersPerSecond) || freestream.SpeedMetersPerSecond <= 0.0)
        {
            errors.Add(new CaseValidationDiagnostic(
                CaseDiagnosticCodes.FreestreamSpeedInvalid,
                CaseDiagnosticSeverity.Error,
                "Freestream speed must be a positive scalar in meters per second.",
                MeasuredValue: freestream.SpeedMetersPerSecond,
                Threshold: 0.0));
        }

        if (!double.IsFinite(freestream.AngleOfAttackDegrees))
        {
            errors.Add(new CaseValidationDiagnostic(
                CaseDiagnosticCodes.AngleOfAttackInvalid,
                CaseDiagnosticSeverity.Error,
                "Angle of attack must be finite.",
                MeasuredValue: freestream.AngleOfAttackDegrees));
        }

        if (errors.Count > 0)
        {
            return SimulationCasePreflightResult.Rejected(new CaseValidationDiagnostics(warnings, errors));
        }

        const double machLimit = 0.30;
        var machNumber = freestream.SpeedMetersPerSecond / medium.ReferenceSpeedOfSoundMetersPerSecond;
        var status = machNumber > machLimit
            ? OperatingEnvelopeStatus.Warning
            : OperatingEnvelopeStatus.Accepted;

        if (status == OperatingEnvelopeStatus.Warning)
        {
            warnings.Add(new CaseValidationDiagnostic(
                CaseDiagnosticCodes.MachLimitExceededWarning,
                CaseDiagnosticSeverity.Warning,
                "Freestream Mach number exceeds the Phase 3 low-Mach guidance limit.",
                MeasuredValue: machNumber,
                Threshold: machLimit));
        }

        var envelopeAssessment = new OperatingEnvelopeAssessment(status, machNumber, machLimit);
        var simulationCase = new SimulationCase(mesh, medium, freestream, envelopeAssessment);

        return SimulationCasePreflightResult.CreateAccepted(simulationCase, envelopeAssessment, new CaseValidationDiagnostics(warnings, errors));
    }
}

public sealed record SimulationCasePreflightResult(
    bool Accepted,
    SimulationCase? Case,
    OperatingEnvelopeAssessment? EnvelopeAssessment,
    CaseValidationDiagnostics Diagnostics)
{
    public bool Accepted { get; } = Accepted;

    public SimulationCase? Case { get; } = Case;

    public OperatingEnvelopeAssessment? EnvelopeAssessment { get; } = EnvelopeAssessment;

    public CaseValidationDiagnostics Diagnostics { get; } = Diagnostics ?? throw new ArgumentNullException(nameof(Diagnostics));

    public static SimulationCasePreflightResult Rejected(CaseValidationDiagnostics diagnostics)
    {
        return new SimulationCasePreflightResult(false, null, null, diagnostics);
    }

    public static SimulationCasePreflightResult CreateAccepted(
        SimulationCase simulationCase,
        OperatingEnvelopeAssessment envelopeAssessment,
        CaseValidationDiagnostics diagnostics)
    {
        return new SimulationCasePreflightResult(true, simulationCase, envelopeAssessment, diagnostics);
    }
}
