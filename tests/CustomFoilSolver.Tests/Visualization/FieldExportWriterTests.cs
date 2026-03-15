using CustomFoilSolver.Numerics.Export;
using CustomFoilSolver.Visualization;

namespace CustomFoilSolver.Tests.Visualization;

public sealed class FieldExportWriterTests
{
    [Fact]
    public void FieldExportWriter_writes_vtk_and_csv_artifacts_from_one_snapshot()
    {
        var writer = new FieldExportWriter();
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.FieldExportWriterTests", Guid.NewGuid().ToString("N"));
        var snapshot = CreateSnapshot();

        var artifacts = writer.Write(snapshot, outputRoot, "writer-fixture");

        Assert.True(File.Exists(artifacts.VtkPath));
        Assert.True(File.Exists(artifacts.CellCsvPath));
        Assert.True(File.Exists(artifacts.SurfaceCsvPath));

        var vtk = File.ReadAllText(artifacts.VtkPath);
        var cellCsv = File.ReadAllText(artifacts.CellCsvPath);
        var surfaceCsv = File.ReadAllText(artifacts.SurfaceCsvPath);

        Assert.Contains("DATASET POLYDATA", vtk, StringComparison.Ordinal);
        Assert.Contains("SCALARS pressure double 1", vtk, StringComparison.Ordinal);
        Assert.Contains("VECTORS velocity double", vtk, StringComparison.Ordinal);
        Assert.Contains("speedMagnitude", vtk, StringComparison.Ordinal);
        Assert.Contains("turbulenceIntensityPercent", vtk, StringComparison.Ordinal);
        Assert.Contains("specificDissipationRate", vtk, StringComparison.Ordinal);
        Assert.Contains("cellIndex,originalCellId,centerX,centerY,area,velocityX,velocityY,speedMagnitude,pressure,turbulentKineticEnergy,turbulenceIntensityPercent,specificDissipationRate,vertices", cellCsv, StringComparison.Ordinal);
        Assert.Contains("bodyId,displayName,inputOrder,sampleIndex,x,y,cp,approximateWallShearStressMagnitudePascal", surfaceCsv, StringComparison.Ordinal);
        Assert.Contains("\"main\"", surfaceCsv, StringComparison.Ordinal);
    }

    [Fact]
    public void FieldExportWriter_is_deterministic_for_repeated_writes()
    {
        var writer = new FieldExportWriter();
        var firstRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.FieldExportWriterTests", Guid.NewGuid().ToString("N"));
        var secondRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.FieldExportWriterTests", Guid.NewGuid().ToString("N"));
        var snapshot = CreateSnapshot();

        var first = writer.Write(snapshot, firstRoot, "repeatable");
        var second = writer.Write(snapshot, secondRoot, "repeatable");

        Assert.Equal(File.ReadAllText(first.VtkPath), File.ReadAllText(second.VtkPath));
        Assert.Equal(File.ReadAllText(first.CellCsvPath), File.ReadAllText(second.CellCsvPath));
        Assert.Equal(File.ReadAllText(first.SurfaceCsvPath), File.ReadAllText(second.SurfaceCsvPath));
    }

    private static FieldExportSnapshot CreateSnapshot()
    {
        return new FieldExportSnapshot(
            Cells:
            [
                new FieldExportCell(
                    CellIndex: 0,
                    OriginalCellId: 0,
                    CenterX: 0.25,
                    CenterY: 0.10,
                    Area: 0.05,
                    VelocityX: 30.0,
                    VelocityY: 2.0,
                    SpeedMagnitude: 30.066592756745816,
                    Pressure: 101325.0,
                    TurbulentKineticEnergy: 0.4,
                    TurbulenceIntensityPercent: 2.1,
                    SpecificDissipationRate: 1.8,
                    Vertices:
                    [
                        new FieldExportPoint(0.0, 0.0),
                        new FieldExportPoint(0.5, 0.0),
                        new FieldExportPoint(0.25, 0.3),
                    ]),
                new FieldExportCell(
                    CellIndex: 1,
                    OriginalCellId: 1,
                    CenterX: 0.75,
                    CenterY: 0.08,
                    Area: 0.04,
                    VelocityX: 29.5,
                    VelocityY: 1.5,
                    SpeedMagnitude: 29.53811097548386,
                    Pressure: 101100.0,
                    TurbulentKineticEnergy: 0.35,
                    TurbulenceIntensityPercent: 1.9,
                    SpecificDissipationRate: 1.6,
                    Vertices:
                    [
                        new FieldExportPoint(0.5, 0.0),
                        new FieldExportPoint(1.0, 0.0),
                        new FieldExportPoint(0.75, 0.25),
                    ]),
            ],
            Surfaces:
            [
                new FieldExportSurfaceSeries(
                    "main",
                    "Main element",
                    0,
                    [
                        new FieldExportSurfacePoint(0.25, 0.0, -0.8, 12.0),
                        new FieldExportSurfacePoint(0.75, 0.0, -0.3, 9.5),
                    ]),
            ],
            Metadata: new FieldExportMetadata(
                CustomFoilSolver.Cases.Contracts.TurbulenceModelKind.StandardKOmega,
                "standard-k-omega",
                1.0,
                "ApproximateWallShearStressMagnitudePascal",
                "Approximate wall shear stress magnitude derived from local tangent speed, effective viscosity, and cell-to-wall distance.",
                new FieldExportMeshMetadata(CellCount: 2, FaceCount: 6, BoundaryZoneCount: 3)));
    }
}
