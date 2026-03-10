using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Refinement;

public sealed record WakeStripRule(
    string BodyId,
    int InputOrder,
    SectionPoint Origin,
    double Length,
    double HalfWidth,
    double StreamwiseCellSize,
    double CrossStreamCellSize,
    double TrailingEdgeThickness)
{
    public string BodyId { get; } = string.IsNullOrWhiteSpace(BodyId)
        ? throw new ArgumentException("Body id is required.", nameof(BodyId))
        : BodyId;

    public int InputOrder { get; } = InputOrder >= 0
        ? InputOrder
        : throw new ArgumentOutOfRangeException(nameof(InputOrder), "Input order must be zero or greater.");

    public double Length { get; } = Length > 0.0
        ? Length
        : throw new ArgumentOutOfRangeException(nameof(Length), "Wake length must be positive.");

    public double HalfWidth { get; } = HalfWidth > 0.0
        ? HalfWidth
        : throw new ArgumentOutOfRangeException(nameof(HalfWidth), "Wake half-width must be positive.");

    public double StreamwiseCellSize { get; } = StreamwiseCellSize > 0.0
        ? StreamwiseCellSize
        : throw new ArgumentOutOfRangeException(nameof(StreamwiseCellSize), "Wake streamwise cell size must be positive.");

    public double CrossStreamCellSize { get; } = CrossStreamCellSize > 0.0
        ? CrossStreamCellSize
        : throw new ArgumentOutOfRangeException(nameof(CrossStreamCellSize), "Wake cross-stream cell size must be positive.");

    public double TrailingEdgeThickness { get; } = TrailingEdgeThickness >= 0.0
        ? TrailingEdgeThickness
        : throw new ArgumentOutOfRangeException(nameof(TrailingEdgeThickness), "Trailing-edge thickness cannot be negative.");
}

public sealed record WakeStripPlan(
    MeshGenerationPreset Preset,
    IReadOnlyList<WakeStripRule> Strips,
    string DeterministicSignature)
{
    public MeshGenerationPreset Preset { get; } = Enum.IsDefined(Preset)
        ? Preset
        : throw new ArgumentOutOfRangeException(nameof(Preset), "Mesh preset must be known.");

    public IReadOnlyList<WakeStripRule> Strips { get; } = Strips ?? throw new ArgumentNullException(nameof(Strips));

    public string DeterministicSignature { get; } = string.IsNullOrWhiteSpace(DeterministicSignature)
        ? throw new ArgumentException("Deterministic signature is required.", nameof(DeterministicSignature))
        : DeterministicSignature;
}

public sealed class WakeStripPlanner
{
    public static MeshWakeRecipeEntry ToRecipeEntry(WakeStripRule strip)
    {
        ArgumentNullException.ThrowIfNull(strip);

        return new MeshWakeRecipeEntry(
            strip.BodyId,
            strip.InputOrder,
            strip.Origin.X,
            strip.Origin.Y,
            strip.Length,
            strip.HalfWidth,
            strip.StreamwiseCellSize,
            strip.CrossStreamCellSize);
    }

    public WakeStripPlan Plan(SectionSurfaceDiscretization surfaces, MeshSizingField sizingField)
    {
        ArgumentNullException.ThrowIfNull(surfaces);
        ArgumentNullException.ThrowIfNull(sizingField);

        var strips = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .Select(chain =>
            {
                var trailingEdgeThickness = MeasureTrailingEdgeThickness(chain);
                return new WakeStripRule(
                    chain.BodyId,
                    chain.InputOrder,
                    chain.TrailingEdgeMidpoint,
                    sizingField.Wake.Length,
                    Math.Max(sizingField.Wake.HalfWidth, trailingEdgeThickness * 6.0 + sizingField.BaseCellSize),
                    sizingField.Wake.StreamwiseCellSize,
                    Math.Min(sizingField.Wake.CrossStreamCellSize, sizingField.BaseCellSize),
                    trailingEdgeThickness);
            })
            .ToArray();

        return new WakeStripPlan(
            sizingField.Preset,
            strips,
            CreateSignature(strips.Select(Format)));
    }

    private static double MeasureTrailingEdgeThickness(SectionSurfaceChain chain)
    {
        var uniqueLoop = chain.Loop[^1].Equals(chain.Loop[0])
            ? chain.Loop.Take(chain.Loop.Count - 1).ToArray()
            : chain.Loop.ToArray();
        var upper = uniqueLoop[0];
        var lower = uniqueLoop[^1];
        var dx = upper.X - lower.X;
        var dy = upper.Y - lower.Y;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    private static string Format(WakeStripRule strip)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{strip.BodyId}:{strip.InputOrder}:{strip.Origin.X:G17},{strip.Origin.Y:G17}:{strip.Length:G17}:{strip.HalfWidth:G17}:{strip.StreamwiseCellSize:G17}:{strip.CrossStreamCellSize:G17}:{strip.TrailingEdgeThickness:G17}");
    }

    private static string CreateSignature(IEnumerable<string> parts)
    {
        var payload = string.Join("||", parts);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes);
    }
}
