using CustomFoilSolver.Numerics.LinearAlgebra;

namespace CustomFoilSolver.Numerics.Tests.Operators;

public sealed class BiCgStabSolverTests
{
    [Fact]
    public void Solve_recovers_known_solution_for_sparse_system()
    {
        var builder = new SparseMatrixBuilder(3, 3);
        builder.Add(0, 0, 4.0);
        builder.Add(0, 1, -1.0);
        builder.Add(1, 0, -1.0);
        builder.Add(1, 1, 4.0);
        builder.Add(1, 2, -1.0);
        builder.Add(2, 1, -1.0);
        builder.Add(2, 2, 3.0);
        var matrix = builder.Build();
        var expected = new[] { 1.0, 2.0, 3.0 };
        var rightHandSide = new double[3];
        matrix.Multiply(expected, rightHandSide);
        var solution = new double[3];

        var result = new BiCgStabSolver().Solve(
            matrix,
            rightHandSide,
            solution,
            tolerance: 1.0e-12,
            maximumIterations: 200,
            preconditioner: new Ilu0Preconditioner(matrix));

        Assert.True(result.Converged);
        Assert.Equal(expected[0], solution[0], 10);
        Assert.Equal(expected[1], solution[1], 10);
        Assert.Equal(expected[2], solution[2], 10);
        Assert.InRange(result.ResidualNorm, 0.0, 1.0e-9);
    }

    [Fact]
    public void Solve_returns_failed_result_when_initial_residual_norm_is_non_finite()
    {
        var builder = new SparseMatrixBuilder(1, 1);
        builder.AddDiagonal(0, 1.0);
        var matrix = builder.Build();
        var rightHandSide = new[] { double.MaxValue };
        var solution = new double[1];

        var result = new BiCgStabSolver().Solve(
            matrix,
            rightHandSide,
            solution,
            tolerance: 1.0e-12,
            maximumIterations: 10);

        Assert.False(result.Converged);
        Assert.Equal(0, result.Iterations);
        Assert.Equal(double.MaxValue, result.ResidualNorm);
    }

    [Fact]
    public void Solve_does_not_short_circuit_weakly_scaled_systems_on_absolute_rhs_size_alone()
    {
        var builder = new SparseMatrixBuilder(1, 1);
        builder.AddDiagonal(0, 1.0e-12);
        var matrix = builder.Build();
        var rightHandSide = new[] { 1.0e-10 };
        var solution = new double[1];

        var result = new BiCgStabSolver().Solve(
            matrix,
            rightHandSide,
            solution,
            tolerance: 1.0e-9,
            maximumIterations: 10);

        Assert.True(result.Converged);
        Assert.True(result.Iterations > 0);
        Assert.Equal(100.0, solution[0], 8);
        Assert.InRange(result.ResidualNorm, 0.0, 1.0e-18);
    }

    [Fact]
    public void Solve_returns_immediate_success_for_exact_zero_residual()
    {
        var builder = new SparseMatrixBuilder(1, 1);
        builder.AddDiagonal(0, 2.0);
        var matrix = builder.Build();
        var solution = new[] { 3.0 };
        var rightHandSide = new[] { 6.0 };

        var result = new BiCgStabSolver().Solve(
            matrix,
            rightHandSide,
            solution,
            tolerance: 1.0e-9,
            maximumIterations: 10);

        Assert.True(result.Converged);
        Assert.Equal(0, result.Iterations);
        Assert.Equal(0.0, result.ResidualNorm, 12);
        Assert.Equal(3.0, solution[0], 12);
    }
}
