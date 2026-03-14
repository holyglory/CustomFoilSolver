using CustomFoilSolver.Numerics.Export;
using CustomFoilSolver.Visualization;

namespace CustomFoilSolver.Contracts;

public sealed record FieldVisualizationData(
    FieldExportMetadata Metadata,
    SampledFieldGrid Grid,
    IReadOnlyList<FieldExportSurfaceSeries> Surfaces)
{
    public FieldExportMetadata Metadata { get; } = Metadata ?? throw new ArgumentNullException(nameof(Metadata));

    public SampledFieldGrid Grid { get; } = Grid ?? throw new ArgumentNullException(nameof(Grid));

    public IReadOnlyList<FieldExportSurfaceSeries> Surfaces { get; } = Surfaces is { Count: > 0 }
        ? Surfaces
        : throw new ArgumentException("Visualization payloads must keep grouped surface data.", nameof(Surfaces));
}
