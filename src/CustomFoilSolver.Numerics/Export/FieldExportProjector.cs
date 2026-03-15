using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Surface;

namespace CustomFoilSolver.Numerics.Export;

public sealed class FieldExportProjector
{
    public FieldExportSnapshot Project(TurbulentSolveState solveState)
    {
        ArgumentNullException.ThrowIfNull(solveState);

        var dynamicPressure = SurfaceForceIntegrator.ComputeDynamicPressure(solveState);
        var staticPressureInfinity = solveState.FreestreamBoundary.StaticPressure;
        var freestreamSpeed = Math.Max(solveState.FreestreamBoundary.SpeedMetersPerSecond, 1.0e-9);
        var cells = new FieldExportCell[solveState.Mesh.CellCount];

        for (var cellIndex = 0; cellIndex < solveState.Mesh.CellCount; cellIndex++)
        {
            var velocityX = solveState.Fields.GetVelocityX(cellIndex);
            var velocityY = solveState.Fields.GetVelocityY(cellIndex);
            var speedMagnitude = Math.Sqrt((velocityX * velocityX) + (velocityY * velocityY));
            var pressure = SurfaceFieldSampling.ComputeStaticPressure(
                solveState.Fields,
                cellIndex,
                solveState.FlowModel.HeatCapacityRatio);
            var turbulentKineticEnergy = solveState.TurbulenceFields.TurbulentKineticEnergy[cellIndex];
            var turbulenceIntensityPercent = 100.0
                * Math.Sqrt((2.0 * turbulentKineticEnergy) / 3.0)
                / freestreamSpeed;

            cells[cellIndex] = new FieldExportCell(
                cellIndex,
                solveState.Mesh.OriginalCellIds[cellIndex],
                solveState.Mesh.CellCenterX[cellIndex],
                solveState.Mesh.CellCenterY[cellIndex],
                solveState.Mesh.CellArea[cellIndex],
                velocityX,
                velocityY,
                speedMagnitude,
                pressure,
                turbulentKineticEnergy,
                turbulenceIntensityPercent,
                solveState.TurbulenceFields.SpecificDissipationRate[cellIndex],
                BuildCellVertices(solveState.Mesh, cellIndex));
        }

        var surfaces = solveState.Mesh.GetWallSurfaces()
            .Select(surface => new FieldExportSurfaceSeries(
                surface.BodyId,
                surface.DisplayName,
                surface.InputOrder,
                surface.OrderedFaceIndices
                    .Select(faceIndex => CreateSurfacePoint(
                        solveState,
                        faceIndex,
                        dynamicPressure,
                        staticPressureInfinity))
                    .ToArray()))
            .ToArray();

        return new FieldExportSnapshot(
            cells,
            surfaces,
            new FieldExportMetadata(
                solveState.ModelKind,
                solveState.ModelId,
                SurfaceForceIntegrator.ComputeReferenceArea(solveState),
                "ApproximateWallShearStressMagnitudePascal",
                "Approximate wall shear stress magnitude derived from local tangent speed, effective viscosity, and cell-to-wall distance.",
                new FieldExportMeshMetadata(
                    solveState.Mesh.CellCount,
                    solveState.Mesh.FaceCount,
                    solveState.Mesh.BoundaryZoneCount)));
    }

    private static IReadOnlyList<FieldExportPoint> BuildCellVertices(ControlVolumeMesh mesh, int cellIndex)
    {
        var faceIndices = mesh.GetCellFaces(cellIndex);
        var vertices = new FieldExportPoint[faceIndices.Length];

        for (var index = 0; index < faceIndices.Length; index++)
        {
            var faceIndex = faceIndices[index];
            var leftCellIndex = mesh.FaceLeftCellIndices[faceIndex];
            var x = leftCellIndex == cellIndex
                ? mesh.FaceStartX[faceIndex]
                : mesh.FaceEndX[faceIndex];
            var y = leftCellIndex == cellIndex
                ? mesh.FaceStartY[faceIndex]
                : mesh.FaceEndY[faceIndex];
            vertices[index] = new FieldExportPoint(x, y);
        }

        return vertices;
    }

    private static FieldExportSurfacePoint CreateSurfacePoint(
        TurbulentSolveState solveState,
        int faceIndex,
        double dynamicPressure,
        double staticPressureInfinity)
    {
        var cellIndex = solveState.Mesh.FaceLeftCellIndices[faceIndex];
        var staticPressure = SurfaceFieldSampling.ComputeStaticPressure(
            solveState.Fields,
            cellIndex,
            solveState.FlowModel.HeatCapacityRatio);
        var velocityX = solveState.Fields.GetVelocityX(cellIndex);
        var velocityY = solveState.Fields.GetVelocityY(cellIndex);
        var normalVelocity = (velocityX * solveState.Mesh.FaceNormalX[faceIndex])
            + (velocityY * solveState.Mesh.FaceNormalY[faceIndex]);
        var tangentVelocityX = velocityX - (normalVelocity * solveState.Mesh.FaceNormalX[faceIndex]);
        var tangentVelocityY = velocityY - (normalVelocity * solveState.Mesh.FaceNormalY[faceIndex]);
        var tangentSpeed = Math.Sqrt((tangentVelocityX * tangentVelocityX) + (tangentVelocityY * tangentVelocityY));
        var effectiveViscosity = solveState.Case.Medium.DynamicViscosityPascalSeconds
            + solveState.TurbulenceFields.EddyViscosity[cellIndex];
        var distanceToWall = Math.Max(solveState.WallDistance.DistanceToWall[cellIndex], 1.0e-6);
        var approximateWallShearStress = tangentSpeed <= 1.0e-12
            ? 0.0
            : effectiveViscosity * tangentSpeed / distanceToWall;

        return new FieldExportSurfacePoint(
            solveState.Mesh.FaceCenterX[faceIndex],
            solveState.Mesh.FaceCenterY[faceIndex],
            (staticPressure - staticPressureInfinity) / dynamicPressure,
            approximateWallShearStress);
    }
}
