namespace CustomFoilSolver.Numerics.LinearAlgebra;

public sealed class Ilu0Preconditioner
{
    private readonly CompressedRowMatrix factor;
    private readonly int[] diagonalIndices;
    private readonly Dictionary<int, int>[] rowLookups;

    public Ilu0Preconditioner(CompressedRowMatrix matrix)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        if (matrix.RowCount != matrix.ColumnCount)
        {
            throw new ArgumentException("ILU0 requires a square matrix.", nameof(matrix));
        }

        factor = new CompressedRowMatrix(
            matrix.RowCount,
            matrix.ColumnCount,
            (int[])matrix.RowOffsets.Clone(),
            (int[])matrix.ColumnIndices.Clone(),
            (double[])matrix.Values.Clone());
        diagonalIndices = new int[matrix.RowCount];
        rowLookups = new Dictionary<int, int>[matrix.RowCount];

        for (var row = 0; row < factor.RowCount; row++)
        {
            var lookup = new Dictionary<int, int>();
            for (var index = factor.RowOffsets[row]; index < factor.RowOffsets[row + 1]; index++)
            {
                lookup[factor.ColumnIndices[index]] = index;
            }

            rowLookups[row] = lookup;
            diagonalIndices[row] = lookup.TryGetValue(row, out var diagonalIndex)
                ? diagonalIndex
                : throw new InvalidOperationException($"Matrix row {row} does not contain a diagonal entry, which is required for ILU0.");
        }

        FactorizeInPlace();
    }

    public void Apply(ReadOnlySpan<double> rightHandSide, Span<double> solution)
    {
        if (rightHandSide.Length != factor.RowCount)
        {
            throw new ArgumentException("Right-hand-side length must match the matrix dimension.", nameof(rightHandSide));
        }

        if (solution.Length != factor.RowCount)
        {
            throw new ArgumentException("Solution length must match the matrix dimension.", nameof(solution));
        }

        rightHandSide.CopyTo(solution);

        for (var row = 0; row < factor.RowCount; row++)
        {
            for (var index = factor.RowOffsets[row]; index < diagonalIndices[row]; index++)
            {
                solution[row] -= factor.Values[index] * solution[factor.ColumnIndices[index]];
            }
        }

        for (var row = factor.RowCount - 1; row >= 0; row--)
        {
            var diagonal = factor.Values[diagonalIndices[row]];
            var value = solution[row];
            for (var index = diagonalIndices[row] + 1; index < factor.RowOffsets[row + 1]; index++)
            {
                value -= factor.Values[index] * solution[factor.ColumnIndices[index]];
            }

            solution[row] = value / diagonal;
        }
    }

    private void FactorizeInPlace()
    {
        for (var row = 0; row < factor.RowCount; row++)
        {
            for (var index = factor.RowOffsets[row]; index < diagonalIndices[row]; index++)
            {
                var column = factor.ColumnIndices[index];
                var diagonalIndex = diagonalIndices[column];
                var diagonal = factor.Values[diagonalIndex];
                if (Math.Abs(diagonal) <= 1.0e-20)
                {
                    diagonal = diagonal >= 0.0 ? 1.0e-20 : -1.0e-20;
                    factor.Values[diagonalIndex] = diagonal;
                }

                factor.Values[index] /= diagonal;
                var lowerValue = factor.Values[index];

                for (var upperIndex = diagonalIndices[column] + 1; upperIndex < factor.RowOffsets[column + 1]; upperIndex++)
                {
                    var upperColumn = factor.ColumnIndices[upperIndex];
                    if (rowLookups[row].TryGetValue(upperColumn, out var targetIndex))
                    {
                        factor.Values[targetIndex] -= lowerValue * factor.Values[upperIndex];
                    }
                }
            }

            var rowDiagonal = factor.Values[diagonalIndices[row]];
            if (Math.Abs(rowDiagonal) <= 1.0e-20)
            {
                factor.Values[diagonalIndices[row]] = rowDiagonal >= 0.0 ? 1.0e-20 : -1.0e-20;
            }
        }
    }
}
