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
    string Notes)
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

    public BenchmarkResolvedConditions Resolve(WorkingMediumDefinition medium)
    {
        ArgumentNullException.ThrowIfNull(medium);

        var speed = SpeedPolicy switch
        {
            BenchmarkSpeedPolicy.MatchMach => PublishedMachNumber * medium.ReferenceSpeedOfSoundMetersPerSecond,
            BenchmarkSpeedPolicy.MatchReynolds => PublishedReynoldsNumber
                * medium.DynamicViscosityPascalSeconds
                / (medium.DensityKilogramsPerCubicMeter * RuntimeReferenceChordMeters),
            BenchmarkSpeedPolicy.ExplicitSpeed => ExplicitSpeedMetersPerSecond
                ?? throw new InvalidOperationException("Explicit speed policy requires an explicit speed."),
            _ => throw new NotSupportedException($"Unsupported benchmark speed policy '{SpeedPolicy}'."),
        };

        var achievedMach = speed / medium.ReferenceSpeedOfSoundMetersPerSecond;
        var achievedReynolds = medium.DensityKilogramsPerCubicMeter
            * speed
            * RuntimeReferenceChordMeters
            / medium.DynamicViscosityPascalSeconds;

        return new BenchmarkResolvedConditions(
            speed,
            achievedMach,
            achievedReynolds,
            RuntimeReferenceChordMeters,
            PublishedMachNumber,
            PublishedReynoldsNumber,
            SpeedPolicy);
    }
}

public sealed record BenchmarkResolvedConditions(
    double SpeedMetersPerSecond,
    double AchievedMachNumber,
    double AchievedReynoldsNumber,
    double ReferenceChordMeters,
    double PublishedMachNumber,
    double PublishedReynoldsNumber,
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
