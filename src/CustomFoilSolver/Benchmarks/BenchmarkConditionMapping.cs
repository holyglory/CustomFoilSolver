using CustomFoilSolver.Cases.Contracts;

namespace CustomFoilSolver.Benchmarks;

public enum BenchmarkSpeedPolicy
{
    MatchMach,
    MatchReynolds,
    ExplicitSpeed,
}

public sealed record BenchmarkConditionMapping(
    double PublishedMachNumber,
    double PublishedReynoldsNumber,
    double RuntimeReferenceChordMeters,
    BenchmarkSpeedPolicy SpeedPolicy,
    double? ExplicitSpeedMetersPerSecond,
    string MeshPresetRationale,
    string Notes,
    double? StaticPressurePascal = null,
    double? StaticTemperatureKelvin = null,
    double? DensityKilogramsPerCubicMeter = null,
    double? DynamicViscosityPascalSeconds = null,
    double? SpeedOfSoundMetersPerSecond = null,
    string? RuntimeMediumProvenance = null)
{
    public double PublishedMachNumber { get; } = PublishedMachNumber > 0.0 && double.IsFinite(PublishedMachNumber)
        ? PublishedMachNumber
        : throw new ArgumentOutOfRangeException(nameof(PublishedMachNumber), "Published Mach number must be finite and positive.");

    public double PublishedReynoldsNumber { get; } = PublishedReynoldsNumber > 0.0 && double.IsFinite(PublishedReynoldsNumber)
        ? PublishedReynoldsNumber
        : throw new ArgumentOutOfRangeException(nameof(PublishedReynoldsNumber), "Published Reynolds number must be finite and positive.");

    public double RuntimeReferenceChordMeters { get; } = RuntimeReferenceChordMeters > 0.0 && double.IsFinite(RuntimeReferenceChordMeters)
        ? RuntimeReferenceChordMeters
        : throw new ArgumentOutOfRangeException(nameof(RuntimeReferenceChordMeters), "Runtime reference chord must be finite and positive.");

    public BenchmarkSpeedPolicy SpeedPolicy { get; } = Enum.IsDefined(SpeedPolicy)
        ? SpeedPolicy
        : throw new ArgumentOutOfRangeException(nameof(SpeedPolicy), "Benchmark speed policy must be a known enum value.");

    public double? ExplicitSpeedMetersPerSecond { get; } = ExplicitSpeedMetersPerSecond is null || (ExplicitSpeedMetersPerSecond.Value > 0.0 && double.IsFinite(ExplicitSpeedMetersPerSecond.Value))
        ? ExplicitSpeedMetersPerSecond
        : throw new ArgumentOutOfRangeException(nameof(ExplicitSpeedMetersPerSecond), "Explicit speed must be finite and positive when present.");

    public string MeshPresetRationale { get; } = string.IsNullOrWhiteSpace(MeshPresetRationale)
        ? throw new ArgumentException("Mesh preset rationale is required.", nameof(MeshPresetRationale))
        : MeshPresetRationale;

    public string Notes { get; } = string.IsNullOrWhiteSpace(Notes)
        ? throw new ArgumentException("Condition mapping notes are required.", nameof(Notes))
        : Notes;

    public double? StaticPressurePascal { get; } = ValidateOptionalPositive(StaticPressurePascal, nameof(StaticPressurePascal));

    public double? StaticTemperatureKelvin { get; } = ValidateOptionalPositive(StaticTemperatureKelvin, nameof(StaticTemperatureKelvin));

    public double? DensityKilogramsPerCubicMeter { get; } = ValidateOptionalPositive(DensityKilogramsPerCubicMeter, nameof(DensityKilogramsPerCubicMeter));

    public double? DynamicViscosityPascalSeconds { get; } = ValidateOptionalPositive(DynamicViscosityPascalSeconds, nameof(DynamicViscosityPascalSeconds));

    public double? SpeedOfSoundMetersPerSecond { get; } = ValidateOptionalPositive(SpeedOfSoundMetersPerSecond, nameof(SpeedOfSoundMetersPerSecond));

    public string? RuntimeMediumProvenance { get; } = string.IsNullOrWhiteSpace(RuntimeMediumProvenance)
        ? null
        : RuntimeMediumProvenance;

    public BenchmarkResolvedConditions Resolve(WorkingMediumDefinition medium)
    {
        return ResolveRuntimeState(medium).Conditions;
    }

    public BenchmarkResolvedRuntimeState ResolveRuntimeState(WorkingMediumDefinition medium)
    {
        ArgumentNullException.ThrowIfNull(medium);

        var density = DensityKilogramsPerCubicMeter
            ?? medium.ThermodynamicState?.DensityKilogramsPerCubicMeter
            ?? medium.DensityKilogramsPerCubicMeter;
        var dynamicViscosity = DynamicViscosityPascalSeconds
            ?? medium.ThermodynamicState?.DynamicViscosityPascalSeconds
            ?? medium.DynamicViscosityPascalSeconds;
        var speedOfSound = SpeedOfSoundMetersPerSecond
            ?? medium.ThermodynamicState?.SpeedOfSoundMetersPerSecond
            ?? medium.ReferenceSpeedOfSoundMetersPerSecond;
        var provenance = RuntimeMediumProvenance
            ?? medium.ThermodynamicState?.Provenance
            ?? medium.PropertyProvenance;
        var resolvedState = new WorkingMediumThermodynamicState(
            StaticPressurePascal,
            StaticTemperatureKelvin,
            density,
            dynamicViscosity,
            speedOfSound,
            PublishedReynoldsNumber,
            PublishedMachNumber,
            provenance);
        var resolvedMedium = medium.ResolveReferenceState(
            density,
            dynamicViscosity,
            speedOfSound,
            resolvedState,
            provenance);
        var speed = SpeedPolicy switch
        {
            BenchmarkSpeedPolicy.MatchMach => PublishedMachNumber * speedOfSound,
            BenchmarkSpeedPolicy.MatchReynolds => PublishedReynoldsNumber
                * dynamicViscosity
                / (density * RuntimeReferenceChordMeters),
            BenchmarkSpeedPolicy.ExplicitSpeed => ExplicitSpeedMetersPerSecond
                ?? throw new InvalidOperationException("Explicit speed policy requires an explicit speed."),
            _ => throw new NotSupportedException($"Unsupported benchmark speed policy '{SpeedPolicy}'."),
        };
        var achievedMach = speed / speedOfSound;
        var achievedReynolds = density
            * speed
            * RuntimeReferenceChordMeters
            / dynamicViscosity;

        return new BenchmarkResolvedRuntimeState(
            resolvedMedium,
            new BenchmarkResolvedConditions(
                speed,
                achievedMach,
                achievedReynolds,
                RuntimeReferenceChordMeters,
                PublishedMachNumber,
                PublishedReynoldsNumber,
                density,
                dynamicViscosity,
                speedOfSound,
                StaticPressurePascal,
                StaticTemperatureKelvin,
                provenance,
                SpeedPolicy));
    }

    private static double? ValidateOptionalPositive(double? value, string paramName)
    {
        return value is null || (value.Value > 0.0 && double.IsFinite(value.Value))
            ? value
            : throw new ArgumentOutOfRangeException(paramName, "Optional tunnel-state properties must be finite and positive when present.");
    }
}

public sealed record BenchmarkResolvedRuntimeState(
    WorkingMediumDefinition Medium,
    BenchmarkResolvedConditions Conditions)
{
    public WorkingMediumDefinition Medium { get; } = Medium ?? throw new ArgumentNullException(nameof(Medium));

    public BenchmarkResolvedConditions Conditions { get; } = Conditions ?? throw new ArgumentNullException(nameof(Conditions));
}

public sealed record BenchmarkResolvedConditions(
    double SpeedMetersPerSecond,
    double AchievedMachNumber,
    double AchievedReynoldsNumber,
    double ReferenceChordMeters,
    double PublishedMachNumber,
    double PublishedReynoldsNumber,
    double DensityKilogramsPerCubicMeter,
    double DynamicViscosityPascalSeconds,
    double SpeedOfSoundMetersPerSecond,
    double? StaticPressurePascal,
    double? StaticTemperatureKelvin,
    string MediumPropertyProvenance,
    BenchmarkSpeedPolicy SpeedPolicy)
{
    public double SpeedMetersPerSecond { get; } = SpeedMetersPerSecond > 0.0 && double.IsFinite(SpeedMetersPerSecond)
        ? SpeedMetersPerSecond
        : throw new ArgumentOutOfRangeException(nameof(SpeedMetersPerSecond), "Resolved speed must be finite and positive.");

    public double AchievedMachNumber { get; } = AchievedMachNumber >= 0.0 && double.IsFinite(AchievedMachNumber)
        ? AchievedMachNumber
        : throw new ArgumentOutOfRangeException(nameof(AchievedMachNumber), "Achieved Mach number must be finite and zero or greater.");

    public double AchievedReynoldsNumber { get; } = AchievedReynoldsNumber > 0.0 && double.IsFinite(AchievedReynoldsNumber)
        ? AchievedReynoldsNumber
        : throw new ArgumentOutOfRangeException(nameof(AchievedReynoldsNumber), "Achieved Reynolds number must be finite and positive.");

    public double ReferenceChordMeters { get; } = ReferenceChordMeters > 0.0 && double.IsFinite(ReferenceChordMeters)
        ? ReferenceChordMeters
        : throw new ArgumentOutOfRangeException(nameof(ReferenceChordMeters), "Reference chord must be finite and positive.");

    public double PublishedMachNumber { get; } = PublishedMachNumber > 0.0 && double.IsFinite(PublishedMachNumber)
        ? PublishedMachNumber
        : throw new ArgumentOutOfRangeException(nameof(PublishedMachNumber), "Published Mach number must be finite and positive.");

    public double PublishedReynoldsNumber { get; } = PublishedReynoldsNumber > 0.0 && double.IsFinite(PublishedReynoldsNumber)
        ? PublishedReynoldsNumber
        : throw new ArgumentOutOfRangeException(nameof(PublishedReynoldsNumber), "Published Reynolds number must be finite and positive.");

    public double DensityKilogramsPerCubicMeter { get; } = DensityKilogramsPerCubicMeter > 0.0 && double.IsFinite(DensityKilogramsPerCubicMeter)
        ? DensityKilogramsPerCubicMeter
        : throw new ArgumentOutOfRangeException(nameof(DensityKilogramsPerCubicMeter), "Resolved density must be finite and positive.");

    public double DynamicViscosityPascalSeconds { get; } = DynamicViscosityPascalSeconds > 0.0 && double.IsFinite(DynamicViscosityPascalSeconds)
        ? DynamicViscosityPascalSeconds
        : throw new ArgumentOutOfRangeException(nameof(DynamicViscosityPascalSeconds), "Resolved viscosity must be finite and positive.");

    public double SpeedOfSoundMetersPerSecond { get; } = SpeedOfSoundMetersPerSecond > 0.0 && double.IsFinite(SpeedOfSoundMetersPerSecond)
        ? SpeedOfSoundMetersPerSecond
        : throw new ArgumentOutOfRangeException(nameof(SpeedOfSoundMetersPerSecond), "Resolved speed of sound must be finite and positive.");

    public double? StaticPressurePascal { get; } = StaticPressurePascal is null || (StaticPressurePascal.Value > 0.0 && double.IsFinite(StaticPressurePascal.Value))
        ? StaticPressurePascal
        : throw new ArgumentOutOfRangeException(nameof(StaticPressurePascal), "Resolved static pressure must be finite and positive when present.");

    public double? StaticTemperatureKelvin { get; } = StaticTemperatureKelvin is null || (StaticTemperatureKelvin.Value > 0.0 && double.IsFinite(StaticTemperatureKelvin.Value))
        ? StaticTemperatureKelvin
        : throw new ArgumentOutOfRangeException(nameof(StaticTemperatureKelvin), "Resolved static temperature must be finite and positive when present.");

    public string MediumPropertyProvenance { get; } = string.IsNullOrWhiteSpace(MediumPropertyProvenance)
        ? throw new ArgumentException("Medium property provenance is required.", nameof(MediumPropertyProvenance))
        : MediumPropertyProvenance;

    public BenchmarkSpeedPolicy SpeedPolicy { get; } = Enum.IsDefined(SpeedPolicy)
        ? SpeedPolicy
        : throw new ArgumentOutOfRangeException(nameof(SpeedPolicy), "Benchmark speed policy must be a known enum value.");
}

public sealed record BenchmarkMetricTolerances(
    double LiftAbs,
    double DragAbs,
    double CxAbs,
    double CyAbs)
{
    public double LiftAbs { get; } = LiftAbs >= 0.0 && double.IsFinite(LiftAbs)
        ? LiftAbs
        : throw new ArgumentOutOfRangeException(nameof(LiftAbs), "Lift tolerance must be finite and zero or greater.");

    public double DragAbs { get; } = DragAbs >= 0.0 && double.IsFinite(DragAbs)
        ? DragAbs
        : throw new ArgumentOutOfRangeException(nameof(DragAbs), "Drag tolerance must be finite and zero or greater.");

    public double CxAbs { get; } = CxAbs >= 0.0 && double.IsFinite(CxAbs)
        ? CxAbs
        : throw new ArgumentOutOfRangeException(nameof(CxAbs), "Cx tolerance must be finite and zero or greater.");

    public double CyAbs { get; } = CyAbs >= 0.0 && double.IsFinite(CyAbs)
        ? CyAbs
        : throw new ArgumentOutOfRangeException(nameof(CyAbs), "Cy tolerance must be finite and zero or greater.");
}
