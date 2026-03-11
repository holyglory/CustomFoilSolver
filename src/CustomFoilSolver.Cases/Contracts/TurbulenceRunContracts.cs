namespace CustomFoilSolver.Cases.Contracts;

public enum TurbulenceModelKind
{
    StandardKOmega,
    SstKOmega,
}

public sealed record TurbulenceInitializationPolicy(
    double TurbulenceIntensity,
    double LengthScaleMeters)
{
    public const double DocumentedDefaultIntensity = 0.01;
    public const double DocumentedDefaultLengthScaleFractionOfChord = 0.07;

    public double TurbulenceIntensity { get; } = TurbulenceIntensity > 0.0
        && TurbulenceIntensity < 1.0
        && double.IsFinite(TurbulenceIntensity)
        ? TurbulenceIntensity
        : throw new ArgumentOutOfRangeException(nameof(TurbulenceIntensity), "Turbulence intensity must be finite and in (0, 1).");

    public double LengthScaleMeters { get; } = LengthScaleMeters > 0.0
        && double.IsFinite(LengthScaleMeters)
        ? LengthScaleMeters
        : throw new ArgumentOutOfRangeException(nameof(LengthScaleMeters), "Turbulence length scale must be finite and positive.");

    public static TurbulenceInitializationPolicy Explicit(
        double turbulenceIntensity,
        double lengthScaleMeters)
    {
        return new TurbulenceInitializationPolicy(turbulenceIntensity, lengthScaleMeters);
    }

    public static TurbulenceInitializationPolicy CreateDocumentedDefault(double referenceChord)
    {
        if (!double.IsFinite(referenceChord) || referenceChord <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(referenceChord), "Reference chord must be finite and positive.");
        }

        return new TurbulenceInitializationPolicy(
            DocumentedDefaultIntensity,
            referenceChord * DocumentedDefaultLengthScaleFractionOfChord);
    }
}

public sealed record TurbulentRunRequest(
    SimulationCase Case,
    TurbulenceModelKind ModelKind,
    TurbulenceInitializationPolicy Initialization,
    bool UsesDocumentedDefaultInitialization)
{
    public SimulationCase Case { get; } = Case ?? throw new ArgumentNullException(nameof(Case));

    public TurbulenceModelKind ModelKind { get; } = Enum.IsDefined(ModelKind)
        ? ModelKind
        : throw new ArgumentOutOfRangeException(nameof(ModelKind), "Turbulence model kind must be a known enum value.");

    public TurbulenceInitializationPolicy Initialization { get; } = Initialization ?? throw new ArgumentNullException(nameof(Initialization));

    public bool UsesDocumentedDefaultInitialization { get; } = UsesDocumentedDefaultInitialization;

    public static TurbulentRunRequest Create(
        SimulationCase simulationCase,
        TurbulenceModelKind modelKind,
        TurbulenceInitializationPolicy? initialization = null)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);

        var resolvedInitialization = initialization ?? TurbulenceInitializationPolicy.CreateDocumentedDefault(
            simulationCase.Mesh.Recipe.ReferenceChord);

        return new TurbulentRunRequest(
            simulationCase,
            modelKind,
            resolvedInitialization,
            UsesDocumentedDefaultInitialization: initialization is null);
    }
}
