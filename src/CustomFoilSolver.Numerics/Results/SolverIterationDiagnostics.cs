using CustomFoilSolver.Numerics.LinearAlgebra;

namespace CustomFoilSolver.Numerics.Results;

public enum TransportDiscretizationKind
{
    FirstOrderUpwind,
    BoundedSecondOrderUpwind,
}

public sealed record LinearSolveEvidence(
    bool Converged,
    int Iterations,
    double ResidualNorm)
{
    public bool Converged { get; } = Converged;

    public int Iterations { get; } = Iterations >= 0
        ? Iterations
        : throw new ArgumentOutOfRangeException(nameof(Iterations), "Linear solve iterations must be zero or greater.");

    public double ResidualNorm { get; } = ResidualNorm >= 0.0 && double.IsFinite(ResidualNorm)
        ? ResidualNorm
        : throw new ArgumentOutOfRangeException(nameof(ResidualNorm), "Linear solve residual norm must be finite and zero or greater.");

    public static LinearSolveEvidence From(LinearSolveResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new LinearSolveEvidence(result.Converged, result.Iterations, result.ResidualNorm);
    }
}
