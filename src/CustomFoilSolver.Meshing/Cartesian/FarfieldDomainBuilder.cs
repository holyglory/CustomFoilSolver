using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Cartesian;

public sealed record FarfieldDomain(
    double MinX,
    double MaxX,
    double MinY,
    double MaxY,
    double UpstreamExtent,
    double DownstreamExtent,
    double LateralExtent)
{
    public double Width => MaxX - MinX;

    public double Height => MaxY - MinY;
}

public sealed class FarfieldDomainBuilder
{
    public FarfieldDomain Build(SectionSurfaceDiscretization surfaces, MeshSizingField sizingField)
    {
        ArgumentNullException.ThrowIfNull(surfaces);
        ArgumentNullException.ThrowIfNull(sizingField);

        var points = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .SelectMany(chain => chain.Loop)
            .ToArray();

        var minX = points.Min(point => point.X);
        var maxX = points.Max(point => point.X);
        var minY = points.Min(point => point.Y);
        var maxY = points.Max(point => point.Y);
        var centerY = 0.5 * (minY + maxY);

        return new FarfieldDomain(
            MinX: minX - sizingField.Farfield.UpstreamExtent,
            MaxX: maxX + sizingField.Farfield.DownstreamExtent,
            MinY: centerY - sizingField.Farfield.LateralExtent,
            MaxY: centerY + sizingField.Farfield.LateralExtent,
            UpstreamExtent: sizingField.Farfield.UpstreamExtent,
            DownstreamExtent: sizingField.Farfield.DownstreamExtent,
            LateralExtent: sizingField.Farfield.LateralExtent);
    }
}
