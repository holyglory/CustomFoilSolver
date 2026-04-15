namespace CustomFoilSolver.Numerics.Solvers;

public sealed record RansNumericalControls(
    double PressureRelaxation = 0.35,
    double MomentumRelaxation = 0.55,
    double TurbulenceRelaxation = 0.45,
    double FlowPseudoTimeScale = 1.0,
    double TurbulencePseudoTimeScale = 1.0,
    double LinearSolverTolerance = 1.0e-9,
    int LinearSolverMaximumIterations = 1200,
    double PressureCorrectionTolerance = 5.0e-5,
    int MaximumPressureCorrectionIterations = 4,
    int StartupFirstOrderIterations = 8,
    bool EnableSecondOrderAfterStartup = true)
{
    public static RansNumericalControls Default { get; } = new();

    public double PressureRelaxation { get; } = PressureRelaxation > 0.0
        && PressureRelaxation <= 1.0
        && double.IsFinite(PressureRelaxation)
        ? PressureRelaxation
        : throw new ArgumentOutOfRangeException(nameof(PressureRelaxation), "Pressure relaxation must be finite and in (0, 1].");

    public double MomentumRelaxation { get; } = MomentumRelaxation > 0.0
        && MomentumRelaxation <= 1.0
        && double.IsFinite(MomentumRelaxation)
        ? MomentumRelaxation
        : throw new ArgumentOutOfRangeException(nameof(MomentumRelaxation), "Momentum relaxation must be finite and in (0, 1].");

    public double TurbulenceRelaxation { get; } = TurbulenceRelaxation > 0.0
        && TurbulenceRelaxation <= 1.0
        && double.IsFinite(TurbulenceRelaxation)
        ? TurbulenceRelaxation
        : throw new ArgumentOutOfRangeException(nameof(TurbulenceRelaxation), "Turbulence relaxation must be finite and in (0, 1].");

    public double FlowPseudoTimeScale { get; } = FlowPseudoTimeScale >= 0.0
        && double.IsFinite(FlowPseudoTimeScale)
        ? FlowPseudoTimeScale
        : throw new ArgumentOutOfRangeException(nameof(FlowPseudoTimeScale), "Flow pseudo-time scale must be finite and zero or greater.");

    public double TurbulencePseudoTimeScale { get; } = TurbulencePseudoTimeScale >= 0.0
        && double.IsFinite(TurbulencePseudoTimeScale)
        ? TurbulencePseudoTimeScale
        : throw new ArgumentOutOfRangeException(nameof(TurbulencePseudoTimeScale), "Turbulence pseudo-time scale must be finite and zero or greater.");

    public double LinearSolverTolerance { get; } = LinearSolverTolerance > 0.0
        && double.IsFinite(LinearSolverTolerance)
        ? LinearSolverTolerance
        : throw new ArgumentOutOfRangeException(nameof(LinearSolverTolerance), "Linear solver tolerance must be finite and positive.");

    public int LinearSolverMaximumIterations { get; } = LinearSolverMaximumIterations > 0
        ? LinearSolverMaximumIterations
        : throw new ArgumentOutOfRangeException(nameof(LinearSolverMaximumIterations), "Linear solver maximum iterations must be positive.");

    public double PressureCorrectionTolerance { get; } = PressureCorrectionTolerance > 0.0
        && double.IsFinite(PressureCorrectionTolerance)
        ? PressureCorrectionTolerance
        : throw new ArgumentOutOfRangeException(nameof(PressureCorrectionTolerance), "Pressure correction tolerance must be finite and positive.");

    public int MaximumPressureCorrectionIterations { get; } = MaximumPressureCorrectionIterations > 0
        ? MaximumPressureCorrectionIterations
        : throw new ArgumentOutOfRangeException(nameof(MaximumPressureCorrectionIterations), "Pressure correction iterations must be positive.");

    public int StartupFirstOrderIterations { get; } = StartupFirstOrderIterations >= 0
        ? StartupFirstOrderIterations
        : throw new ArgumentOutOfRangeException(nameof(StartupFirstOrderIterations), "Startup first-order iterations must be zero or greater.");

    public bool EnableSecondOrderAfterStartup { get; } = EnableSecondOrderAfterStartup;
}
