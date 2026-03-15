using CustomFoilSolver.Contracts;
using CustomFoilSolver.Numerics.Export;
using CustomFoilSolver.Visualization;

namespace CustomFoilSolver.Tests.Visualization;

public sealed class FieldGridSamplerTests
{
    [Fact]
    public void Sample_creates_deterministic_regular_grid_with_expected_channels()
    {
        var sampler = new FieldGridSampler();
        var snapshot = CreateSnapshot();

        var visualization = sampler.Sample(snapshot, columnCount: 5, rowCount: 4);

        Assert.Equal(snapshot.Metadata, visualization.Metadata);
        Assert.Equal(5, visualization.Grid.ColumnCount);
        Assert.Equal(4, visualization.Grid.RowCount);
        Assert.Equal(20, visualization.Grid.SampleCount);
        Assert.Equal(0.0, visualization.Grid.Bounds.MinX, 12);
        Assert.Equal(1.0, visualization.Grid.Bounds.MaxX, 12);
        Assert.Equal(0.0, visualization.Grid.Bounds.MinY, 12);
        Assert.Equal(0.3, visualization.Grid.Bounds.MaxY, 12);
        Assert.Equal(0.25, visualization.Grid.ColumnSpacing, 12);
        Assert.Equal(0.1, visualization.Grid.RowSpacing, 12);
        Assert.Equal(
            [
                "velocityX",
                "velocityY",
                "speedMagnitude",
                "pressure",
                "turbulentKineticEnergy",
                "turbulenceIntensityPercent",
                "specificDissipationRate",
            ],
            visualization.Grid.Channels.Select(channel => channel.ChannelId).ToArray());
    }

    [Fact]
    public void Sample_marks_uncovered_points_explicitly_and_leaves_channel_values_null()
    {
        var sampler = new FieldGridSampler();
        var sparseSnapshot = new FieldExportSnapshot(
            Cells:
            [
                new FieldExportCell(
                    CellIndex: 0,
                    OriginalCellId: 0,
                    CenterX: 0.0,
                    CenterY: 0.0,
                    Area: 0.01,
                    VelocityX: 12.0,
                    VelocityY: 1.0,
                    SpeedMagnitude: 12.041594578792296,
                    Pressure: 101325.0,
                    TurbulentKineticEnergy: 0.2,
                    TurbulenceIntensityPercent: 1.5,
                    SpecificDissipationRate: 1.1,
                    Vertices:
                    [
                        new FieldExportPoint(0.0, 0.0),
                        new FieldExportPoint(1.0, 0.0),
                        new FieldExportPoint(0.0, 1.0),
                    ]),
            ],
            Surfaces:
            [
                new FieldExportSurfaceSeries(
                    "main",
                    "Main element",
                    0,
                    [
                        new FieldExportSurfacePoint(0.0, 0.0, -0.4, 1.0),
                    ]),
            ],
            Metadata: CreateMetadata());

        var visualization = sampler.Sample(sparseSnapshot, columnCount: 3, rowCount: 3);
        var topRightIndex = visualization.Grid.GetSampleIndex(columnIndex: 2, rowIndex: 2);

        Assert.False(visualization.Grid.CoverageMask[topRightIndex]);
        Assert.All(
            visualization.Grid.Channels,
            channel => Assert.Null(channel.Samples[topRightIndex]));
    }

    [Fact]
    public void Sample_preserves_grouped_surface_review_data_alongside_sampled_grid()
    {
        var sampler = new FieldGridSampler();
        var snapshot = CreateSnapshot();

        var first = sampler.Sample(snapshot, columnCount: 5, rowCount: 4);
        var second = sampler.Sample(snapshot, columnCount: 5, rowCount: 4);

        Assert.Equal(snapshot.Surfaces.Count, first.Surfaces.Count);
        Assert.Equal("main", first.Surfaces[0].BodyId);
        Assert.Equal("Main element", first.Surfaces[0].DisplayName);
        Assert.Equal(2, first.Surfaces[0].Samples.Count);
        Assert.Equal(
            first.Grid.Channels.Select(channel => channel.Samples.ToArray()).ToArray(),
            second.Grid.Channels.Select(channel => channel.Samples.ToArray()).ToArray());
        Assert.Equal(first.Grid.CoverageMask.ToArray(), second.Grid.CoverageMask.ToArray());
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
            Metadata: CreateMetadata());
    }

    private static FieldExportMetadata CreateMetadata()
    {
        return new FieldExportMetadata(
            CustomFoilSolver.Cases.Contracts.TurbulenceModelKind.StandardKOmega,
            "standard-k-omega",
            1.0,
            "ApproximateWallShearStressMagnitudePascal",
            "Approximate wall shear stress magnitude derived from local tangent speed, effective viscosity, and cell-to-wall distance.",
            new FieldExportMeshMetadata(CellCount: 2, FaceCount: 6, BoundaryZoneCount: 3));
    }
}
