using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;

namespace CustomFoilSolver.Numerics.Physics;

public sealed record LowMachPrimitiveState(
    double Density,
    double VelocityX,
    double VelocityY,
    double StaticPressure,
    double MachNumber)
{
    public double Density { get; } = Density > 0.0 && double.IsFinite(Density)
        ? Density
        : throw new ArgumentOutOfRangeException(nameof(Density), "Density must be finite and positive.");

    public double VelocityX { get; } = double.IsFinite(VelocityX)
        ? VelocityX
        : throw new ArgumentOutOfRangeException(nameof(VelocityX), "Velocity X must be finite.");

    public double VelocityY { get; } = double.IsFinite(VelocityY)
        ? VelocityY
        : throw new ArgumentOutOfRangeException(nameof(VelocityY), "Velocity Y must be finite.");

    public double StaticPressure { get; } = StaticPressure > 0.0 && double.IsFinite(StaticPressure)
        ? StaticPressure
        : throw new ArgumentOutOfRangeException(nameof(StaticPressure), "Static pressure must be finite and positive.");

    public double MachNumber { get; } = MachNumber >= 0.0 && double.IsFinite(MachNumber)
        ? MachNumber
        : throw new ArgumentOutOfRangeException(nameof(MachNumber), "Mach number must be finite and zero or greater.");

    public double MomentumX => Density * VelocityX;

    public double MomentumY => Density * VelocityY;

    public double TotalEnergy(double heatCapacityRatio)
    {
        return (StaticPressure / (heatCapacityRatio - 1.0))
            + (0.5 * Density * ((VelocityX * VelocityX) + (VelocityY * VelocityY)));
    }
}

public sealed class LowMachFlowModel
{
    public const double Phase3MachLimit = 0.30;
    public const double Phase3HeatCapacityRatio = 1.4;

    public static LowMachFlowModel Phase3Baseline { get; } = new(
        modelId: "phase3-low-mach-baseline",
        heatCapacityRatio: Phase3HeatCapacityRatio,
        envelopeMachLimit: Phase3MachLimit,
        initializationPerturbationFraction: 0.02,
        defaultRelaxationFactor: 0.45);

    public LowMachFlowModel(
        string modelId,
        double heatCapacityRatio,
        double envelopeMachLimit,
        double initializationPerturbationFraction,
        double defaultRelaxationFactor)
    {
        ModelId = string.IsNullOrWhiteSpace(modelId)
            ? throw new ArgumentException("Model id is required.", nameof(modelId))
            : modelId;
        HeatCapacityRatio = heatCapacityRatio > 1.0 && double.IsFinite(heatCapacityRatio)
            ? heatCapacityRatio
            : throw new ArgumentOutOfRangeException(nameof(heatCapacityRatio), "Heat-capacity ratio must be finite and greater than 1.0.");
        EnvelopeMachLimit = envelopeMachLimit > 0.0 && double.IsFinite(envelopeMachLimit)
            ? envelopeMachLimit
            : throw new ArgumentOutOfRangeException(nameof(envelopeMachLimit), "Envelope Mach limit must be finite and positive.");
        InitializationPerturbationFraction = initializationPerturbationFraction >= 0.0
            && initializationPerturbationFraction < 1.0
            && double.IsFinite(initializationPerturbationFraction)
            ? initializationPerturbationFraction
            : throw new ArgumentOutOfRangeException(nameof(initializationPerturbationFraction), "Initialization perturbation fraction must be finite and in [0, 1).");
        DefaultRelaxationFactor = defaultRelaxationFactor > 0.0
            && defaultRelaxationFactor <= 1.0
            && double.IsFinite(defaultRelaxationFactor)
            ? defaultRelaxationFactor
            : throw new ArgumentOutOfRangeException(nameof(defaultRelaxationFactor), "Default relaxation factor must be finite and in (0, 1].");
    }

    public string ModelId { get; }

    public double HeatCapacityRatio { get; }

    public double EnvelopeMachLimit { get; }

    public double InitializationPerturbationFraction { get; }

    public double DefaultRelaxationFactor { get; }

    public LowMachPrimitiveState CreateFreestreamPrimitiveState(
        WorkingMediumDefinition medium,
        FreestreamDefinition freestream)
    {
        ArgumentNullException.ThrowIfNull(medium);
        ArgumentNullException.ThrowIfNull(freestream);

        var direction = freestream.Direction;
        var velocityX = freestream.SpeedMetersPerSecond * direction.X;
        var velocityY = freestream.SpeedMetersPerSecond * direction.Y;
        var density = medium.DensityKilogramsPerCubicMeter;
        var staticPressure = density
            * medium.ReferenceSpeedOfSoundMetersPerSecond
            * medium.ReferenceSpeedOfSoundMetersPerSecond
            / HeatCapacityRatio;
        var machNumber = freestream.SpeedMetersPerSecond / medium.ReferenceSpeedOfSoundMetersPerSecond;

        return new LowMachPrimitiveState(
            density,
            velocityX,
            velocityY,
            staticPressure,
            machNumber);
    }

    public IReadOnlyList<CaseValidationDiagnostic> CreateSolveWarnings(SimulationCase simulationCase)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);

        if (simulationCase.EnvelopeAssessment.Status != OperatingEnvelopeStatus.Warning)
        {
            return [];
        }

        return
        [
            new CaseValidationDiagnostic(
                CaseDiagnosticCodes.MachLimitExceededWarning,
                CaseDiagnosticSeverity.Warning,
                "Freestream Mach number exceeds the Phase 3 low-Mach guidance limit.",
                simulationCase.EnvelopeAssessment.MachNumber,
                EnvelopeMachLimit),
        ];
    }
}
