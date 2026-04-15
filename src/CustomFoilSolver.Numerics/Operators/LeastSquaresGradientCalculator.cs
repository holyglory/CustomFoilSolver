namespace CustomFoilSolver.Numerics.Operators;

internal static class LeastSquaresGradientCalculator
{
    public static void ComputeScalarGradient(
        FiniteVolumeTopology topology,
        ReadOnlySpan<double> cellValues,
        Func<int, FiniteVolumeTopology.BoundaryFace, double> boundaryValueSelector,
        Span<double> gradientX,
        Span<double> gradientY)
    {
        ArgumentNullException.ThrowIfNull(topology);
        ArgumentNullException.ThrowIfNull(boundaryValueSelector);

        if (cellValues.Length != topology.Mesh.CellCount)
        {
            throw new ArgumentException("Cell value array length must match the mesh cell count.", nameof(cellValues));
        }

        if (gradientX.Length != topology.Mesh.CellCount || gradientY.Length != topology.Mesh.CellCount)
        {
            throw new ArgumentException("Gradient buffers must match the mesh cell count.");
        }

        for (var cellIndex = 0; cellIndex < topology.Mesh.CellCount; cellIndex++)
        {
            var a11 = 0.0;
            var a12 = 0.0;
            var a22 = 0.0;
            var b1 = 0.0;
            var b2 = 0.0;
            var cellValue = cellValues[cellIndex];

            foreach (var neighbor in topology.Neighbors[cellIndex])
            {
                var distanceSquared = Math.Max(
                    (neighbor.DeltaX * neighbor.DeltaX) + (neighbor.DeltaY * neighbor.DeltaY),
                    1.0e-18);
                var weight = 1.0 / distanceSquared;
                var deltaValue = cellValues[neighbor.CellIndex] - cellValue;
                a11 += weight * neighbor.DeltaX * neighbor.DeltaX;
                a12 += weight * neighbor.DeltaX * neighbor.DeltaY;
                a22 += weight * neighbor.DeltaY * neighbor.DeltaY;
                b1 += weight * deltaValue * neighbor.DeltaX;
                b2 += weight * deltaValue * neighbor.DeltaY;
            }

            foreach (var boundaryFace in topology.BoundaryFaces[cellIndex])
            {
                var boundaryValue = boundaryValueSelector(cellIndex, boundaryFace);
                if (!double.IsFinite(boundaryValue))
                {
                    continue;
                }

                var distanceSquared = Math.Max(
                    (boundaryFace.DeltaX * boundaryFace.DeltaX) + (boundaryFace.DeltaY * boundaryFace.DeltaY),
                    1.0e-18);
                var weight = 1.0 / distanceSquared;
                var deltaValue = boundaryValue - cellValue;
                a11 += weight * boundaryFace.DeltaX * boundaryFace.DeltaX;
                a12 += weight * boundaryFace.DeltaX * boundaryFace.DeltaY;
                a22 += weight * boundaryFace.DeltaY * boundaryFace.DeltaY;
                b1 += weight * deltaValue * boundaryFace.DeltaX;
                b2 += weight * deltaValue * boundaryFace.DeltaY;
            }

            var determinant = (a11 * a22) - (a12 * a12);
            if (Math.Abs(determinant) <= 1.0e-20)
            {
                gradientX[cellIndex] = 0.0;
                gradientY[cellIndex] = 0.0;
                continue;
            }

            gradientX[cellIndex] = ((b1 * a22) - (b2 * a12)) / determinant;
            gradientY[cellIndex] = ((a11 * b2) - (a12 * b1)) / determinant;
        }
    }
}
