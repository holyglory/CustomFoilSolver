using System.Runtime.InteropServices;

namespace CustomFoilSolver.Numerics.LinearAlgebra;

public sealed class SparseMatrixBuilder
{
    private readonly Dictionary<int, double>[] rows;

    public SparseMatrixBuilder(int rowCount, int columnCount)
    {
        if (rowCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rowCount), "Row count must be positive.");
        }

        if (columnCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(columnCount), "Column count must be positive.");
        }

        RowCount = rowCount;
        ColumnCount = columnCount;
        rows = Enumerable.Range(0, rowCount)
            .Select(_ => new Dictionary<int, double>())
            .ToArray();
    }

    public int RowCount { get; }

    public int ColumnCount { get; }

    public void Add(int row, int column, double value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, RowCount);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, ColumnCount);

        if (!double.IsFinite(value) || Math.Abs(value) <= 0.0)
        {
            return;
        }

        ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(rows[row], column, out _);
        slot += value;
    }

    public void AddDiagonal(int row, double value)
    {
        Add(row, row, value);
    }

    public CompressedRowMatrix Build()
    {
        var rowOffsets = new int[RowCount + 1];
        var columnIndices = new List<int>();
        var values = new List<double>();

        for (var row = 0; row < RowCount; row++)
        {
            rowOffsets[row] = columnIndices.Count;
            foreach (var entry in rows[row].OrderBy(entry => entry.Key))
            {
                if (Math.Abs(entry.Value) <= 1.0e-24)
                {
                    continue;
                }

                columnIndices.Add(entry.Key);
                values.Add(entry.Value);
            }
        }

        rowOffsets[^1] = columnIndices.Count;
        return new CompressedRowMatrix(
            RowCount,
            ColumnCount,
            rowOffsets,
            columnIndices.ToArray(),
            values.ToArray());
    }
}
