using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;

namespace CustomFoilSolver.Numerics.Operators;

public static class FiniteVolumeOperators
{
    public static void ComputeFaceMassFluxes(ControlVolumeMesh mesh, FlowFieldState fields)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(fields);
        EnsureCompatible(mesh, fields);

        for (var faceIndex = 0; faceIndex < mesh.FaceCount; faceIndex++)
        {
            var leftCellIndex = mesh.FaceLeftCellIndices[faceIndex];
            var rightCellIndex = mesh.FaceRightCellIndices[faceIndex];

            var density = fields.Density[leftCellIndex];
            var velocityX = fields.GetVelocityX(leftCellIndex);
            var velocityY = fields.GetVelocityY(leftCellIndex);

            if (rightCellIndex >= 0)
            {
                density = 0.5 * (density + fields.Density[rightCellIndex]);
                velocityX = 0.5 * (velocityX + fields.GetVelocityX(rightCellIndex));
                velocityY = 0.5 * (velocityY + fields.GetVelocityY(rightCellIndex));
            }

            var normalVelocity = (velocityX * mesh.FaceNormalX[faceIndex]) + (velocityY * mesh.FaceNormalY[faceIndex]);
            fields.FaceMassFlux[faceIndex] = density * normalVelocity * mesh.FaceLength[faceIndex];
        }
    }

    public static void ComputeCellMassResiduals(
        ControlVolumeMesh mesh,
        FlowFieldState fields,
        double[] boundaryZoneMassFluxes)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(boundaryZoneMassFluxes);
        EnsureCompatible(mesh, fields);

        if (boundaryZoneMassFluxes.Length != mesh.BoundaryZoneCount)
        {
            throw new ArgumentException("Boundary-zone mass flux array length must match the mesh boundary-zone count.", nameof(boundaryZoneMassFluxes));
        }

        Array.Clear(fields.MassResidual);
        Array.Clear(boundaryZoneMassFluxes);

        for (var faceIndex = 0; faceIndex < mesh.FaceCount; faceIndex++)
        {
            var faceFlux = fields.FaceMassFlux[faceIndex];
            var leftCellIndex = mesh.FaceLeftCellIndices[faceIndex];
            var rightCellIndex = mesh.FaceRightCellIndices[faceIndex];

            fields.MassResidual[leftCellIndex] += faceFlux;
            if (rightCellIndex >= 0)
            {
                fields.MassResidual[rightCellIndex] -= faceFlux;
            }

            var zoneIndex = mesh.FaceBoundaryZoneIndices[faceIndex];
            if (zoneIndex >= 0)
            {
                boundaryZoneMassFluxes[zoneIndex] += faceFlux;
            }
        }
    }

    private static void EnsureCompatible(ControlVolumeMesh mesh, FlowFieldState fields)
    {
        if (fields.CellCount != mesh.CellCount)
        {
            throw new ArgumentException("Flow field cell buffers must match the control-volume mesh cell count.", nameof(fields));
        }

        if (fields.FaceCount != mesh.FaceCount)
        {
            throw new ArgumentException("Flow field face buffers must match the control-volume mesh face count.", nameof(fields));
        }
    }
}
