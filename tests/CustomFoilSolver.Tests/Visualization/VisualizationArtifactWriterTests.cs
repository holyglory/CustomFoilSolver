using CustomFoilSolver.Contracts;
using CustomFoilSolver.Numerics.Export;
using CustomFoilSolver.Visualization;

namespace CustomFoilSolver.Tests.Visualization;

public sealed class VisualizationArtifactWriterTests
{
    [Fact]
    public void VisualizationArtifactWriter_writes_field_and_surface_review_bundle_from_shared_visualization_payload()
    {
        var writer = new VisualizationArtifactWriter();
        var visualization = CreateVisualization();
        var outputRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.VisualizationArtifactWriterTests", Guid.NewGuid().ToString("N"));

        var artifacts = writer.Write(visualization, outputRoot, "review-fixture");

        Assert.True(File.Exists(artifacts.JsonSummaryPath));
        Assert.True(File.Exists(artifacts.MarkdownReportPath));
        Assert.True(File.Exists(artifacts.GridCsvPath));
        Assert.True(File.Exists(artifacts.SurfaceCsvPath));
        Assert.True(File.Exists(artifacts.PressureContourPath));
        Assert.True(File.Exists(artifacts.SpeedContourPath));
        Assert.True(File.Exists(artifacts.CpPlotPath));
        Assert.True(File.Exists(artifacts.WallShearPlotPath));

        var json = File.ReadAllText(artifacts.JsonSummaryPath);
        var markdown = File.ReadAllText(artifacts.MarkdownReportPath);
        var gridCsv = File.ReadAllText(artifacts.GridCsvPath);
        var surfaceCsv = File.ReadAllText(artifacts.SurfaceCsvPath);
        var pressureSvg = File.ReadAllText(artifacts.PressureContourPath);
        var cpSvg = File.ReadAllText(artifacts.CpPlotPath);

        Assert.Contains("\"ChannelId\": \"pressure\"", json, StringComparison.Ordinal);
        Assert.Contains("\"BodyId\": \"main\"", json, StringComparison.Ordinal);
        Assert.Contains("Visualization Review", markdown, StringComparison.Ordinal);
        Assert.Contains("pressure-contour", markdown, StringComparison.Ordinal);
        Assert.Contains("sampleIndex,columnIndex,rowIndex,x,y,covered", gridCsv, StringComparison.Ordinal);
        Assert.Contains("bodyId,displayName,inputOrder,sampleIndex,x,y,cp,approximateWallShearStressMagnitudePascal", surfaceCsv, StringComparison.Ordinal);
        Assert.Contains("Pressure Contour", pressureSvg, StringComparison.Ordinal);
        Assert.Contains("Surface Cp Review", cpSvg, StringComparison.Ordinal);
    }

    [Fact]
    public void VisualizationArtifactWriter_is_deterministic_for_repeated_writes()
    {
        var writer = new VisualizationArtifactWriter();
        var visualization = CreateVisualization();
        var firstRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.VisualizationArtifactWriterTests", Guid.NewGuid().ToString("N"));
        var secondRoot = Path.Combine(Path.GetTempPath(), "CustomFoilSolver.VisualizationArtifactWriterTests", Guid.NewGuid().ToString("N"));

        var first = writer.Write(visualization, firstRoot, "repeatable");
        var second = writer.Write(visualization, secondRoot, "repeatable");

        Assert.Equal(File.ReadAllText(first.JsonSummaryPath), File.ReadAllText(second.JsonSummaryPath));
        Assert.Equal(File.ReadAllText(first.MarkdownReportPath), File.ReadAllText(second.MarkdownReportPath));
        Assert.Equal(File.ReadAllText(first.GridCsvPath), File.ReadAllText(second.GridCsvPath));
        Assert.Equal(File.ReadAllText(first.SurfaceCsvPath), File.ReadAllText(second.SurfaceCsvPath));
        Assert.Equal(File.ReadAllText(first.PressureContourPath), File.ReadAllText(second.PressureContourPath));
        Assert.Equal(File.ReadAllText(first.SpeedContourPath), File.ReadAllText(second.SpeedContourPath));
        Assert.Equal(File.ReadAllText(first.CpPlotPath), File.ReadAllText(second.CpPlotPath));
        Assert.Equal(File.ReadAllText(first.WallShearPlotPath), File.ReadAllText(second.WallShearPlotPath));
    }

    private static FieldVisualizationData CreateVisualization()
    {
        var snapshot = new FieldExportSnapshot(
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

        return new FieldGridSampler().Sample(snapshot, columnCount: 6, rowCount: 4);
    }
}
