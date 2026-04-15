using CustomFoilSolver.Numerics.Mesh;

namespace CustomFoilSolver.Numerics.Operators;

internal static class FaceInterpolation
{
    public static double InterpolateCentralReconstructedValue(
        FiniteVolumeTopology topology,
        int faceIndex,
        ReadOnlySpan<double> cellValues,
        ReadOnlySpan<double> gradientX,
        ReadOnlySpan<double> gradientY)
    {
        ArgumentNullException.ThrowIfNull(topology);

        var mesh = topology.Mesh;
        var leftCellIndex = mesh.FaceLeftCellIndices[faceIndex];
        var rightCellIndex = mesh.FaceRightCellIndices[faceIndex];
        if (rightCellIndex < 0)
        {
            return cellValues[leftCellIndex];
        }

        var minimum = Math.Min(cellValues[leftCellIndex], cellValues[rightCellIndex]);
        var maximum = Math.Max(cellValues[leftCellIndex], cellValues[rightCellIndex]);
        var leftReconstructed = ReconstructFromCell(
            mesh,
            faceIndex,
            leftCellIndex,
            cellValues,
            gradientX,
            gradientY,
            minimum,
            maximum);
        var rightReconstructed = ReconstructFromCell(
            mesh,
            faceIndex,
            rightCellIndex,
            cellValues,
            gradientX,
            gradientY,
            minimum,
            maximum);
        var leftDistance = ComputeFaceNormalDistance(mesh, faceIndex, leftCellIndex);
        var rightDistance = ComputeFaceNormalDistance(mesh, faceIndex, rightCellIndex);
        var weightSum = leftDistance + rightDistance;
        if (!double.IsFinite(weightSum) || weightSum <= 1.0e-12)
        {
            return 0.5 * (leftReconstructed + rightReconstructed);
        }

        return ((rightDistance * leftReconstructed) + (leftDistance * rightReconstructed)) / weightSum;
    }

    private static double ReconstructFromCell(
        ControlVolumeMesh mesh,
        int faceIndex,
        int cellIndex,
        ReadOnlySpan<double> cellValues,
        ReadOnlySpan<double> gradientX,
        ReadOnlySpan<double> gradientY,
        double minimum,
        double maximum)
    {
        var deltaX = mesh.FaceCenterX[faceIndex] - mesh.CellCenterX[cellIndex];
        var deltaY = mesh.FaceCenterY[faceIndex] - mesh.CellCenterY[cellIndex];
        var reconstructed = cellValues[cellIndex]
            + (gradientX[cellIndex] * deltaX)
            + (gradientY[cellIndex] * deltaY);
        return Math.Clamp(reconstructed, minimum, maximum);
    }

    private static double ComputeFaceNormalDistance(ControlVolumeMesh mesh, int faceIndex, int cellIndex)
    {
        var deltaX = mesh.FaceCenterX[faceIndex] - mesh.CellCenterX[cellIndex];
        var deltaY = mesh.FaceCenterY[faceIndex] - mesh.CellCenterY[cellIndex];
        return Math.Max(
            Math.Abs((deltaX * mesh.FaceNormalX[faceIndex]) + (deltaY * mesh.FaceNormalY[faceIndex])),
            1.0e-12);
    }
}
