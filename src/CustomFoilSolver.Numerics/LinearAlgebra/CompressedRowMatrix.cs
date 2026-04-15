namespace CustomFoilSolver.Numerics.LinearAlgebra;

public sealed class CompressedRowMatrix
{
    public CompressedRowMatrix(
        int rowCount,
        int columnCount,
        int[] rowOffsets,
        int[] columnIndices,
        double[] values)
    {
        if (rowCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rowCount), "Row count must be positive.");
        }

        if (columnCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(columnCount), "Column count must be positive.");
        }

        RowOffsets = rowOffsets ?? throw new ArgumentNullException(nameof(rowOffsets));
        ColumnIndices = columnIndices ?? throw new ArgumentNullException(nameof(columnIndices));
        Values = values ?? throw new ArgumentNullException(nameof(values));

        if (RowOffsets.Length != rowCount + 1)
        {
            throw new ArgumentException("Row offsets must contain rowCount + 1 entries.", nameof(rowOffsets));
        }

        if (ColumnIndices.Length != Values.Length)
        {
            throw new ArgumentException("Column indices and values must have the same length.");
        }

        if (RowOffsets[0] != 0 || RowOffsets[^1] != Values.Length)
        {
            throw new ArgumentException("Row offsets must start at zero and end at the non-zero count.", nameof(rowOffsets));
        }

        for (var row = 0; row < rowCount; row++)
        {
            if (RowOffsets[row] > RowOffsets[row + 1])
            {
                throw new ArgumentException("Row offsets must be monotonically non-decreasing.", nameof(rowOffsets));
            }

            var previousColumn = -1;
            for (var index = RowOffsets[row]; index < RowOffsets[row + 1]; index++)
            {
                var column = ColumnIndices[index];
                if (column < 0 || column >= columnCount)
                {
                    throw new ArgumentOutOfRangeException(nameof(columnIndices), $"Column index {column} is out of range.");
                }

                if (column <= previousColumn)
                {
                    throw new ArgumentException("Column indices must be strictly increasing within each row.", nameof(columnIndices));
                }

                previousColumn = column;
            }
        }

        RowCount = rowCount;
        ColumnCount = columnCount;
    }

    public int RowCount { get; }

    public int ColumnCount { get; }

    public int[] RowOffsets { get; }

    public int[] ColumnIndices { get; }

    public double[] Values { get; }

    public void Multiply(ReadOnlySpan<double> input, Span<double> output)
    {
        if (input.Length != ColumnCount)
        {
            throw new ArgumentException("Input vector length must match the matrix column count.", nameof(input));
        }

        if (output.Length != RowCount)
        {
            throw new ArgumentException("Output vector length must match the matrix row count.", nameof(output));
        }

        output.Clear();
        for (var row = 0; row < RowCount; row++)
        {
            var sum = 0.0;
            for (var index = RowOffsets[row]; index < RowOffsets[row + 1]; index++)
            {
                sum += Values[index] * input[ColumnIndices[index]];
            }

            output[row] = sum;
        }
    }

    public double[] ExtractDiagonal()
    {
        var diagonal = new double[RowCount];
        for (var row = 0; row < RowCount; row++)
        {
            var diagonalIndex = FindIndex(row, row);
            diagonal[row] = diagonalIndex >= 0 ? Values[diagonalIndex] : 0.0;
        }

        return diagonal;
    }

    public int FindIndex(int row, int column)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, RowCount);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, ColumnCount);

        var start = RowOffsets[row];
        var end = RowOffsets[row + 1] - 1;
        while (start <= end)
        {
            var middle = start + ((end - start) / 2);
            var candidate = ColumnIndices[middle];
            if (candidate == column)
            {
                return middle;
            }

            if (candidate < column)
            {
                start = middle + 1;
            }
            else
            {
                end = middle - 1;
            }
        }

        return -1;
    }
}
