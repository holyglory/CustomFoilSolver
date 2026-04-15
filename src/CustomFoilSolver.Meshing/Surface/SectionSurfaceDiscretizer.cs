using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.Contracts;
using NetTopologySuite.Geometries;
using NetTopologySuite.Operation.Valid;

namespace CustomFoilSolver.Meshing.Surface;

public enum SectionSurfaceTraversalRole
{
    TrailingEdgeUpper,
    UpperSurface,
    LeadingEdge,
    LowerSurface,
    TrailingEdgeLower,
}

public sealed record SectionSurfaceSegment(
    int SegmentIndex,
    SectionPoint Start,
    SectionPoint End,
    SectionSurfaceTraversalRole StartRole,
    SectionSurfaceTraversalRole EndRole,
    double Length)
{
    public int SegmentIndex { get; } = SegmentIndex >= 0
        ? SegmentIndex
        : throw new ArgumentOutOfRangeException(nameof(SegmentIndex), "Segment index must be zero or greater.");

    public double Length { get; } = Length > 0.0
        ? Length
        : throw new ArgumentOutOfRangeException(nameof(Length), "Segment length must be positive.");
}

public sealed record SectionSurfaceChain(
    string BodyId,
    string DisplayName,
    int InputOrder,
    double ReferenceChord,
    double Perimeter,
    SectionPoint LeadingEdge,
    SectionPoint TrailingEdgeMidpoint,
    IReadOnlyList<SectionPoint> Loop,
    IReadOnlyList<SectionSurfaceSegment> Segments,
    string DeterministicSignature)
{
    public string BodyId { get; } = string.IsNullOrWhiteSpace(BodyId)
        ? throw new ArgumentException("Body id is required.", nameof(BodyId))
        : BodyId;

    public string DisplayName { get; } = string.IsNullOrWhiteSpace(DisplayName)
        ? throw new ArgumentException("Display name is required.", nameof(DisplayName))
        : DisplayName;

    public int InputOrder { get; } = InputOrder >= 0
        ? InputOrder
        : throw new ArgumentOutOfRangeException(nameof(InputOrder), "Input order must be zero or greater.");

    public double ReferenceChord { get; } = ReferenceChord > 0.0
        ? ReferenceChord
        : throw new ArgumentOutOfRangeException(nameof(ReferenceChord), "Reference chord must be positive.");

    public double Perimeter { get; } = Perimeter > 0.0
        ? Perimeter
        : throw new ArgumentOutOfRangeException(nameof(Perimeter), "Perimeter must be positive.");

    public IReadOnlyList<SectionPoint> Loop { get; } = Loop is { Count: >= 4 }
        ? Loop
        : throw new ArgumentException("A closed surface loop requires at least four points.", nameof(Loop));

    public IReadOnlyList<SectionSurfaceSegment> Segments { get; } = Segments is { Count: > 0 }
        ? Segments
        : throw new ArgumentException("At least one surface segment is required.", nameof(Segments));

    public string DeterministicSignature { get; } = string.IsNullOrWhiteSpace(DeterministicSignature)
        ? throw new ArgumentException("Deterministic signature is required.", nameof(DeterministicSignature))
        : DeterministicSignature;
}

public sealed record SectionSurfaceDiscretization(
    MeshGenerationPreset Preset,
    double SectionReferenceChord,
    MeshReferenceConventions ReferenceConventions,
    string AxisConvention,
    IReadOnlyList<SectionSurfaceChain> Chains,
    string DeterministicSignature)
{
    public MeshGenerationPreset Preset { get; } = Enum.IsDefined(Preset)
        ? Preset
        : throw new ArgumentOutOfRangeException(nameof(Preset), "Mesh preset must be known.");

    public double SectionReferenceChord { get; } = SectionReferenceChord > 0.0
        ? SectionReferenceChord
        : throw new ArgumentOutOfRangeException(nameof(SectionReferenceChord), "Section reference chord must be positive.");

    public MeshReferenceConventions ReferenceConventions { get; } = ReferenceConventions ?? throw new ArgumentNullException(nameof(ReferenceConventions));

    public string AxisConvention { get; } = string.IsNullOrWhiteSpace(AxisConvention)
        ? throw new ArgumentException("Axis convention is required.", nameof(AxisConvention))
        : AxisConvention;

    public IReadOnlyList<SectionSurfaceChain> Chains { get; } = Chains is { Count: > 0 }
        ? Chains
        : throw new ArgumentException("At least one surface chain is required.", nameof(Chains));

    public string DeterministicSignature { get; } = string.IsNullOrWhiteSpace(DeterministicSignature)
        ? throw new ArgumentException("Deterministic signature is required.", nameof(DeterministicSignature))
        : DeterministicSignature;
}

public sealed class SectionSurfaceDiscretizer
{
    private const double EqualityTolerance = 1.0e-9;
    private static readonly GeometryFactory GeometryFactory = new();

    public SectionSurfaceDiscretization Discretize(
        SectionGeometry geometry,
        MeshGenerationPreset preset,
        MeshGenerationOverrides? overrides = null)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        _ = overrides;

        var referenceMetadata = geometry.ReferenceMetadata
            ?? throw new InvalidOperationException("Accepted geometry must include reference metadata.");

        var chains = geometry.Elements
            .OrderBy(element => element.InputOrder)
            .ThenBy(element => element.ElementId, StringComparer.Ordinal)
            .Select(CreateChain)
            .ToArray();

        return new SectionSurfaceDiscretization(
            preset,
            referenceMetadata.ReferenceChord,
            MeshReferenceConventions.FromGeometryReference(referenceMetadata),
            referenceMetadata.AxisConvention,
            chains,
            CreateSignature(chains.Select(chain => chain.DeterministicSignature)));
    }

    private static SectionSurfaceChain CreateChain(SectionElement element)
    {
        var loop = element.CanonicalLoop;
        if (loop.Count < 4)
        {
            throw new InvalidOperationException($"Element '{element.ElementId}' must contain a closed loop.");
        }

        var uniquePoints = GetUniqueLoop(loop);
        var leadingEdgeIndex = FindLeadingEdgeIndex(uniquePoints);
        var workingPoints = uniquePoints.ToArray();
        leadingEdgeIndex = FindLeadingEdgeIndex(workingPoints);
        var leadingEdge = workingPoints[leadingEdgeIndex];
        var trailingEdgeMidpoint = FindTrailingEdgeMidpoint(workingPoints);
        var referenceChord = trailingEdgeMidpoint.X - leadingEdge.X;
        if (referenceChord <= 0.0)
        {
            throw new InvalidOperationException($"Element '{element.ElementId}' must span a positive chord.");
        }

        var segments = BuildSegments(workingPoints, leadingEdgeIndex);
        var perimeter = segments.Sum(segment => segment.Length);

        return new SectionSurfaceChain(
            element.ElementId,
            element.SourceName ?? element.ElementId,
            element.InputOrder,
            referenceChord,
            perimeter,
            leadingEdge,
            trailingEdgeMidpoint,
            workingPoints,
            segments,
            CreateSignature(new[]
            {
                element.ElementId,
                element.InputOrder.ToString(CultureInfo.InvariantCulture),
                referenceChord.ToString("G17", CultureInfo.InvariantCulture),
                leadingEdge.X.ToString("G17", CultureInfo.InvariantCulture),
                leadingEdge.Y.ToString("G17", CultureInfo.InvariantCulture),
                trailingEdgeMidpoint.X.ToString("G17", CultureInfo.InvariantCulture),
                trailingEdgeMidpoint.Y.ToString("G17", CultureInfo.InvariantCulture),
                string.Join("|", segments.Select(FormatSegment)),
            }));
    }

    private static IReadOnlyList<SectionPoint> GetUniqueLoop(IReadOnlyList<SectionPoint> loop)
    {
        if (PointsEqual(loop[0], loop[^1]))
        {
            return loop.Take(loop.Count - 1).ToArray();
        }

        return loop.ToArray();
    }

    private static int FindLeadingEdgeIndex(IReadOnlyList<SectionPoint> points)
    {
        var minX = points.Min(point => point.X);
        return Enumerable.Range(0, points.Count)
            .Where(index => Math.Abs(points[index].X - minX) <= EqualityTolerance)
            .OrderBy(index => Math.Abs(points[index].Y))
            .ThenBy(index => index)
            .First();
    }

    private static SectionPoint FindTrailingEdgeMidpoint(IReadOnlyList<SectionPoint> points)
    {
        var maxX = points.Max(point => point.X);
        var trailingPoints = points
            .Where(point => Math.Abs(point.X - maxX) <= EqualityTolerance)
            .ToArray();

        return new SectionPoint(
            maxX,
            trailingPoints.Average(point => point.Y));
    }

    private static IReadOnlyList<SectionSurfaceSegment> BuildSegments(IReadOnlyList<SectionPoint> points, int leadingEdgeIndex)
    {
        var segments = new List<SectionSurfaceSegment>(points.Count);
        for (var index = 0; index < points.Count; index++)
        {
            var nextIndex = (index + 1) % points.Count;
            var start = points[index];
            var end = points[nextIndex];
            var length = Distance(start, end);
            if (length <= 0.0)
            {
                throw new InvalidOperationException("Surface loop contains a zero-length segment.");
            }

            segments.Add(new SectionSurfaceSegment(
                index,
                start,
                end,
                ResolveRole(index, leadingEdgeIndex, points.Count),
                ResolveRole(nextIndex, leadingEdgeIndex, points.Count),
                length));
        }

        return segments;
    }

    private static SectionSurfaceTraversalRole ResolveRole(int pointIndex, int leadingEdgeIndex, int pointCount)
    {
        if (pointIndex == 0)
        {
            return SectionSurfaceTraversalRole.TrailingEdgeUpper;
        }

        if (pointIndex < leadingEdgeIndex)
        {
            return SectionSurfaceTraversalRole.UpperSurface;
        }

        if (pointIndex == leadingEdgeIndex)
        {
            return SectionSurfaceTraversalRole.LeadingEdge;
        }

        if (pointIndex == pointCount - 1)
        {
            return SectionSurfaceTraversalRole.TrailingEdgeLower;
        }

        return SectionSurfaceTraversalRole.LowerSurface;
    }

    private static double Distance(SectionPoint start, SectionPoint end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    private static double Lerp(double start, double end, double interpolation)
    {
        return start + ((end - start) * interpolation);
    }

    private static bool PointsEqual(SectionPoint left, SectionPoint right)
    {
        return Math.Abs(left.X - right.X) <= EqualityTolerance
            && Math.Abs(left.Y - right.Y) <= EqualityTolerance;
    }

    private static bool CreatesValidPolygon(IReadOnlyList<SectionPoint> loop)
    {
        if (loop.Count < 4)
        {
            return false;
        }

        var coordinates = loop
            .Select(point => new Coordinate(point.X, point.Y))
            .Append(new Coordinate(loop[0].X, loop[0].Y))
            .ToArray();
        var polygon = GeometryFactory.CreatePolygon(coordinates);
        return new IsValidOp(polygon).ValidationError is null;
    }

    private static string FormatSegment(SectionSurfaceSegment segment)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{segment.SegmentIndex}:{segment.Start.X:G17},{segment.Start.Y:G17}>{segment.End.X:G17},{segment.End.Y:G17}:{segment.StartRole}:{segment.EndRole}:{segment.Length:G17}");
    }

    private static string CreateSignature(IEnumerable<string> parts)
    {
        var payload = string.Join("||", parts);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes);
    }
}
