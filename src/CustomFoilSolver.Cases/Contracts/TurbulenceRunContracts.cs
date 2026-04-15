namespace CustomFoilSolver.Cases.Contracts;

public enum TurbulenceModelKind
{
    StandardKOmega,
    SstKOmega,
}

public enum FlowRegimeKind
{
    SteadyRans,
    DualTimeUrans,
}

public enum TransitionModelKind
{
    None,
    LangtryMenter2009,
}

public sealed record TurbulenceInitializationPolicy(
    double TurbulenceIntensity,
    double LengthScaleMeters)
{
    public const double DocumentedDefaultIntensity = 0.002;
    public const double DocumentedDefaultLengthScaleFractionOfChord = 0.001;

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
    bool UsesDocumentedDefaultInitialization,
    FlowRegimeKind FlowRegime,
    TransitionModelKind TransitionModel)
{
    public SimulationCase Case { get; } = Case ?? throw new ArgumentNullException(nameof(Case));

    public TurbulenceModelKind ModelKind { get; } = Enum.IsDefined(ModelKind)
        ? ModelKind
        : throw new ArgumentOutOfRangeException(nameof(ModelKind), "Turbulence model kind must be a known enum value.");

    public TurbulenceInitializationPolicy Initialization { get; } = Initialization ?? throw new ArgumentNullException(nameof(Initialization));

    public bool UsesDocumentedDefaultInitialization { get; } = UsesDocumentedDefaultInitialization;

    public FlowRegimeKind FlowRegime { get; } = Enum.IsDefined(FlowRegime)
        ? FlowRegime
        : throw new ArgumentOutOfRangeException(nameof(FlowRegime), "Flow regime kind must be a known enum value.");

    public TransitionModelKind TransitionModel { get; } = Enum.IsDefined(TransitionModel)
        ? TransitionModel
        : throw new ArgumentOutOfRangeException(nameof(TransitionModel), "Transition model kind must be a known enum value.");

    public static TurbulentRunRequest Create(
        SimulationCase simulationCase,
        TurbulenceModelKind modelKind,
        TurbulenceInitializationPolicy? initialization = null,
        FlowRegimeKind flowRegime = FlowRegimeKind.SteadyRans,
        TransitionModelKind transitionModel = TransitionModelKind.None)
    {
        ArgumentNullException.ThrowIfNull(simulationCase);

        if (transitionModel != TransitionModelKind.None && modelKind != TurbulenceModelKind.SstKOmega)
        {
            throw new ArgumentException("Transition modeling currently requires the SST k-omega turbulence model.", nameof(transitionModel));
        }

        var resolvedInitialization = initialization ?? TurbulenceInitializationPolicy.CreateDocumentedDefault(
            simulationCase.Mesh.Recipe.ReferenceChord);

        return new TurbulentRunRequest(
            simulationCase,
            modelKind,
            resolvedInitialization,
            UsesDocumentedDefaultInitialization: initialization is null,
            flowRegime,
            transitionModel);
    }
}
