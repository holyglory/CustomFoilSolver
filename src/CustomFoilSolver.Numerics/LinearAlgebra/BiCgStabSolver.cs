namespace CustomFoilSolver.Numerics.LinearAlgebra;

public sealed record LinearSolveResult(
    bool Converged,
    int Iterations,
    double ResidualNorm)
{
    public bool Converged { get; } = Converged;

    public int Iterations { get; } = Iterations >= 0
        ? Iterations
        : throw new ArgumentOutOfRangeException(nameof(Iterations), "Iteration count must be zero or greater.");

    public double ResidualNorm { get; } = ResidualNorm >= 0.0 && double.IsFinite(ResidualNorm)
        ? ResidualNorm
        : throw new ArgumentOutOfRangeException(nameof(ResidualNorm), "Residual norm must be finite and zero or greater.");
}

public sealed class BiCgStabSolver
{
    private const double BreakdownMagnitudeFloor = 1.0e-300;

    public LinearSolveResult Solve(
        CompressedRowMatrix matrix,
        ReadOnlySpan<double> rightHandSide,
        Span<double> solution,
        double tolerance,
        int maximumIterations,
        Ilu0Preconditioner? preconditioner = null)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        if (rightHandSide.Length != matrix.RowCount)
        {
            throw new ArgumentException("Right-hand-side length must match the matrix row count.", nameof(rightHandSide));
        }

        if (solution.Length != matrix.ColumnCount)
        {
            throw new ArgumentException("Solution length must match the matrix column count.", nameof(solution));
        }

        if (!double.IsFinite(tolerance) || tolerance <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance), "Tolerance must be finite and positive.");
        }

        if (maximumIterations <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumIterations), "Maximum iterations must be positive.");
        }

        var residual = new double[matrix.RowCount];
        var residualHat = new double[matrix.RowCount];
        var searchDirection = new double[matrix.RowCount];
        var auxiliary = new double[matrix.RowCount];
        var matrixSearchDirection = new double[matrix.RowCount];
        var matrixAuxiliary = new double[matrix.RowCount];
        var preconditionedSearch = new double[matrix.RowCount];
        var preconditionedAuxiliary = new double[matrix.RowCount];

        matrix.Multiply(solution, residual);
        for (var index = 0; index < residual.Length; index++)
        {
            residual[index] = rightHandSide[index] - residual[index];
            residualHat[index] = residual[index];
        }

        var residualNorm = Norm(residual);
        if (!double.IsFinite(residualNorm))
        {
            return CreateFailureResult(iterations: 0, residualNorm);
        }

        if (residualNorm <= 0.0)
        {
            return new LinearSolveResult(true, 0, residualNorm);
        }

        var rhoPrevious = 1.0;
        var alpha = 1.0;
        var omega = 1.0;

        for (var iteration = 1; iteration <= maximumIterations; iteration++)
        {
            var rho = Dot(residualHat, residual);
            if (!double.IsFinite(rho) || Math.Abs(rho) <= BreakdownMagnitudeFloor)
            {
                return CreateFailureResult(iteration - 1, residualNorm);
            }

            if (iteration == 1)
            {
                residual.AsSpan().CopyTo(searchDirection);
            }
            else
            {
                var beta = (rho / rhoPrevious) * (alpha / omega);
                for (var index = 0; index < searchDirection.Length; index++)
                {
                    searchDirection[index] = residual[index]
                        + (beta * (searchDirection[index] - (omega * auxiliary[index])));
                }
            }

            ApplyPreconditioner(preconditioner, searchDirection, preconditionedSearch);
            matrix.Multiply(preconditionedSearch, matrixSearchDirection);
            var denominator = Dot(residualHat, matrixSearchDirection);
            if (!double.IsFinite(denominator) || Math.Abs(denominator) <= BreakdownMagnitudeFloor)
            {
                return CreateFailureResult(iteration - 1, residualNorm);
            }

            alpha = rho / denominator;
            if (!double.IsFinite(alpha))
            {
                return CreateFailureResult(iteration - 1, residualNorm);
            }

            for (var index = 0; index < auxiliary.Length; index++)
            {
                auxiliary[index] = residual[index] - (alpha * matrixSearchDirection[index]);
            }

            var auxiliaryNorm = Norm(auxiliary);
            if (!double.IsFinite(auxiliaryNorm))
            {
                return CreateFailureResult(iteration, auxiliaryNorm);
            }

            if (auxiliaryNorm <= tolerance)
            {
                for (var index = 0; index < solution.Length; index++)
                {
                    solution[index] += alpha * preconditionedSearch[index];
                }

                return new LinearSolveResult(true, iteration, auxiliaryNorm);
            }

            ApplyPreconditioner(preconditioner, auxiliary, preconditionedAuxiliary);
            matrix.Multiply(preconditionedAuxiliary, matrixAuxiliary);
            var omegaDenominator = Dot(matrixAuxiliary, matrixAuxiliary);
            if (!double.IsFinite(omegaDenominator) || Math.Abs(omegaDenominator) <= BreakdownMagnitudeFloor)
            {
                return CreateFailureResult(iteration - 1, residualNorm);
            }

            omega = Dot(matrixAuxiliary, auxiliary) / omegaDenominator;
            if (!double.IsFinite(omega) || Math.Abs(omega) <= BreakdownMagnitudeFloor)
            {
                return CreateFailureResult(iteration - 1, residualNorm);
            }

            for (var index = 0; index < solution.Length; index++)
            {
                solution[index] += (alpha * preconditionedSearch[index]) + (omega * preconditionedAuxiliary[index]);
            }

            for (var index = 0; index < residual.Length; index++)
            {
                residual[index] = auxiliary[index] - (omega * matrixAuxiliary[index]);
            }

            residualNorm = Norm(residual);
            if (!double.IsFinite(residualNorm))
            {
                return CreateFailureResult(iteration, residualNorm);
            }

            if (residualNorm <= tolerance)
            {
                return new LinearSolveResult(true, iteration, residualNorm);
            }

            rhoPrevious = rho;
        }

        return CreateFailureResult(maximumIterations, residualNorm);
    }

    private static void ApplyPreconditioner(
        Ilu0Preconditioner? preconditioner,
        ReadOnlySpan<double> rightHandSide,
        Span<double> result)
    {
        if (preconditioner is null)
        {
            rightHandSide.CopyTo(result);
            return;
        }

        preconditioner.Apply(rightHandSide, result);
    }

    private static double Dot(ReadOnlySpan<double> left, ReadOnlySpan<double> right)
    {
        var sum = 0.0;
        for (var index = 0; index < left.Length; index++)
        {
            sum += left[index] * right[index];
        }

        return sum;
    }

    private static double Norm(ReadOnlySpan<double> values)
    {
        var sum = 0.0;
        for (var index = 0; index < values.Length; index++)
        {
            sum += values[index] * values[index];
        }

        return Math.Sqrt(sum);
    }

    private static LinearSolveResult CreateFailureResult(int iterations, double residualNorm)
    {
        return new LinearSolveResult(false, Math.Max(iterations, 0), SanitizeResidualNorm(residualNorm));
    }

    private static double SanitizeResidualNorm(double residualNorm)
    {
        if (double.IsNaN(residualNorm))
        {
            return double.MaxValue;
        }

        if (double.IsPositiveInfinity(residualNorm) || double.IsNegativeInfinity(residualNorm))
        {
            return double.MaxValue;
        }

        return Math.Max(residualNorm, 0.0);
    }
}
