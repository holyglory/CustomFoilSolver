using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;

namespace CustomFoilSolver.Numerics.Solvers;

public sealed record SteadySolveControl(int maxIterations)
{
    public int MaxIterations { get; } = maxIterations > 0
        ? maxIterations
        : throw new ArgumentOutOfRangeException(nameof(maxIterations), "Max iterations must be positive.");
}

public sealed record SteadyIterationSample(
    int Iteration,
    double MaxMassResidual,
    double L2MassResidual)
{
    public int Iteration { get; } = Iteration > 0
        ? Iteration
        : throw new ArgumentOutOfRangeException(nameof(Iteration), "Iteration must be positive.");

    public double MaxMassResidual { get; } = double.IsFinite(MaxMassResidual)
        ? MaxMassResidual
        : throw new ArgumentOutOfRangeException(nameof(MaxMassResidual), "Max mass residual must be finite.");

    public double L2MassResidual { get; } = double.IsFinite(L2MassResidual)
        ? L2MassResidual
        : throw new ArgumentOutOfRangeException(nameof(L2MassResidual), "L2 mass residual must be finite.");
}

public sealed class SteadyRestartHandle
{
    public SteadyRestartHandle(
        ControlVolumeMesh topology,
        FlowFieldState fieldState,
        IReadOnlyList<SteadyIterationSample> iterationHistory)
    {
        Topology = topology ?? throw new ArgumentNullException(nameof(topology));
        FieldState = fieldState ?? throw new ArgumentNullException(nameof(fieldState));
        IterationHistory = iterationHistory ?? throw new ArgumentNullException(nameof(iterationHistory));
    }

    public ControlVolumeMesh Topology { get; }

    public FlowFieldState FieldState { get; }

    public IReadOnlyList<SteadyIterationSample> IterationHistory { get; }
}

public sealed class SteadySolveState
{
    public SteadySolveState(
        ControlVolumeMesh topology,
        FlowFieldState fieldState,
        IReadOnlyList<SteadyIterationSample> iterationHistory,
        SteadyRestartHandle restartHandle,
        IReadOnlyList<string> warningCodes)
    {
        Topology = topology ?? throw new ArgumentNullException(nameof(topology));
        FieldState = fieldState ?? throw new ArgumentNullException(nameof(fieldState));
        IterationHistory = iterationHistory ?? throw new ArgumentNullException(nameof(iterationHistory));
        RestartHandle = restartHandle ?? throw new ArgumentNullException(nameof(restartHandle));
        WarningCodes = warningCodes ?? throw new ArgumentNullException(nameof(warningCodes));
    }

    public ControlVolumeMesh Topology { get; }

    public FlowFieldState FieldState { get; }

    public IReadOnlyList<SteadyIterationSample> IterationHistory { get; }

    public SteadyRestartHandle RestartHandle { get; }

    public IReadOnlyList<string> WarningCodes { get; }

    public int CompletedIterations => IterationHistory.Count;
}
