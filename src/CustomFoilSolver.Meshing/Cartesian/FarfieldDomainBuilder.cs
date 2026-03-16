using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Refinement;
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
    public FarfieldDomain Build(
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizingField,
        WakeStripPlan? wakePlan = null)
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
        var domainMinX = minX - sizingField.Farfield.UpstreamExtent;
        var domainMaxX = maxX + sizingField.Farfield.DownstreamExtent;
        var domainMinY = centerY - sizingField.Farfield.LateralExtent;
        var domainMaxY = centerY + sizingField.Farfield.LateralExtent;

        if (wakePlan is { Strips.Count: > 0 })
        {
            var downstreamPadding = Math.Max(
                sizingField.BaseCellSize * 12.0,
                wakePlan.Strips.Max(strip => strip.StreamwiseCellSize) * 48.0);
            var lateralPadding = Math.Max(
                sizingField.BaseCellSize * 4.0,
                wakePlan.Strips.Max(strip => strip.CrossStreamCellSize) * 10.0);
            domainMaxX = Math.Max(
                domainMaxX,
                wakePlan.Strips.Max(strip => strip.Origin.X + strip.Length + downstreamPadding));
            domainMinY = Math.Min(
                domainMinY,
                wakePlan.Strips.Min(strip => strip.Origin.Y - strip.HalfWidth - lateralPadding));
            domainMaxY = Math.Max(
                domainMaxY,
                wakePlan.Strips.Max(strip => strip.Origin.Y + strip.HalfWidth + lateralPadding));
        }

        return new FarfieldDomain(
            MinX: domainMinX,
            MaxX: domainMaxX,
            MinY: domainMinY,
            MaxY: domainMaxY,
            UpstreamExtent: sizingField.Farfield.UpstreamExtent,
            DownstreamExtent: sizingField.Farfield.DownstreamExtent,
            LateralExtent: sizingField.Farfield.LateralExtent);
    }
}
