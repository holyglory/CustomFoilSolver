using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Cartesian;

public enum CartesianBoundaryLabel
{
    LeftFarfield,
    RightFarfield,
    BottomFarfield,
    TopFarfield,
}

public sealed record CartesianBackgroundCell(
    int Id,
    double MinX,
    double MaxX,
    double MinY,
    double MaxY,
    IReadOnlyList<CartesianBoundaryLabel> BoundaryLabels)
{
    public int Id { get; } = Id >= 0
        ? Id
        : throw new ArgumentOutOfRangeException(nameof(Id), "Cell id must be zero or greater.");

    public double MinX { get; } = MinX;

    public double MaxX { get; } = MaxX > MinX
        ? MaxX
        : throw new ArgumentOutOfRangeException(nameof(MaxX), "Cell max-x must be greater than min-x.");

    public double MinY { get; } = MinY;

    public double MaxY { get; } = MaxY > MinY
        ? MaxY
        : throw new ArgumentOutOfRangeException(nameof(MaxY), "Cell max-y must be greater than min-y.");

    public IReadOnlyList<CartesianBoundaryLabel> BoundaryLabels { get; } = BoundaryLabels ?? throw new ArgumentNullException(nameof(BoundaryLabels));
}

public sealed record CartesianBoundarySegment(
    string SegmentId,
    CartesianBoundaryLabel Label,
    int CellId,
    SolverPoint Start,
    SolverPoint End)
{
    public string SegmentId { get; } = string.IsNullOrWhiteSpace(SegmentId)
        ? throw new ArgumentException("Boundary segment id is required.", nameof(SegmentId))
        : SegmentId;

    public CartesianBoundaryLabel Label { get; } = Enum.IsDefined(Label)
        ? Label
        : throw new ArgumentOutOfRangeException(nameof(Label), "Boundary label must be known.");

    public int CellId { get; } = CellId >= 0
        ? CellId
        : throw new ArgumentOutOfRangeException(nameof(CellId), "Cell id must be zero or greater.");
}

public sealed record CartesianBackgroundGrid(
    FarfieldDomain Domain,
    double CellSize,
    IReadOnlyList<CartesianBackgroundCell> Cells,
    IReadOnlyList<CartesianBoundarySegment> BoundarySegments,
    string DeterministicSignature)
{
    public FarfieldDomain Domain { get; } = Domain ?? throw new ArgumentNullException(nameof(Domain));

    public double CellSize { get; } = CellSize > 0.0
        ? CellSize
        : throw new ArgumentOutOfRangeException(nameof(CellSize), "Cell size must be positive.");

    public IReadOnlyList<CartesianBackgroundCell> Cells { get; } = Cells ?? throw new ArgumentNullException(nameof(Cells));

    public IReadOnlyList<CartesianBoundarySegment> BoundarySegments { get; } = BoundarySegments ?? throw new ArgumentNullException(nameof(BoundarySegments));

    public string DeterministicSignature { get; } = string.IsNullOrWhiteSpace(DeterministicSignature)
        ? throw new ArgumentException("Deterministic signature is required.", nameof(DeterministicSignature))
        : DeterministicSignature;
}

public sealed class CartesianBackgroundGridBuilder
{
    private const int MaximumIntervalsPerAxis = 160;

    public CartesianBackgroundGrid Build(
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizingField,
        FarfieldDomain domain)
    {
        ArgumentNullException.ThrowIfNull(surfaces);
        ArgumentNullException.ThrowIfNull(sizingField);
        ArgumentNullException.ThrowIfNull(domain);

        var effectiveCellSize = Math.Max(
            sizingField.BaseCellSize,
            Math.Max(domain.Width, domain.Height) / MaximumIntervalsPerAxis);
        var xCoordinates = BuildCoordinates(domain.MinX, domain.MaxX, effectiveCellSize);
        var yCoordinates = BuildCoordinates(domain.MinY, domain.MaxY, effectiveCellSize);

        var cells = new List<CartesianBackgroundCell>((xCoordinates.Count - 1) * (yCoordinates.Count - 1));
        var boundarySegments = new List<CartesianBoundarySegment>();
        var cellId = 0;

        for (var yIndex = 0; yIndex < yCoordinates.Count - 1; yIndex++)
        {
            for (var xIndex = 0; xIndex < xCoordinates.Count - 1; xIndex++)
            {
                var minX = xCoordinates[xIndex];
                var maxX = xCoordinates[xIndex + 1];
                var minY = yCoordinates[yIndex];
                var maxY = yCoordinates[yIndex + 1];

                var labels = new List<CartesianBoundaryLabel>(4);
                if (xIndex == 0)
                {
                    labels.Add(CartesianBoundaryLabel.LeftFarfield);
                    boundarySegments.Add(CreateBoundarySegment(cellId, CartesianBoundaryLabel.LeftFarfield, minX, minY, minX, maxY));
                }

                if (xIndex == xCoordinates.Count - 2)
                {
                    labels.Add(CartesianBoundaryLabel.RightFarfield);
                    boundarySegments.Add(CreateBoundarySegment(cellId, CartesianBoundaryLabel.RightFarfield, maxX, minY, maxX, maxY));
                }

                if (yIndex == 0)
                {
                    labels.Add(CartesianBoundaryLabel.BottomFarfield);
                    boundarySegments.Add(CreateBoundarySegment(cellId, CartesianBoundaryLabel.BottomFarfield, minX, minY, maxX, minY));
                }

                if (yIndex == yCoordinates.Count - 2)
                {
                    labels.Add(CartesianBoundaryLabel.TopFarfield);
                    boundarySegments.Add(CreateBoundarySegment(cellId, CartesianBoundaryLabel.TopFarfield, minX, maxY, maxX, maxY));
                }

                cells.Add(new CartesianBackgroundCell(
                    cellId,
                    minX,
                    maxX,
                    minY,
                    maxY,
                    labels));
                cellId++;
            }
        }

        return new CartesianBackgroundGrid(
            domain,
            effectiveCellSize,
            cells,
            boundarySegments,
            CreateSignature(cells, boundarySegments));
    }

    private static IReadOnlyList<double> BuildCoordinates(double minimum, double maximum, double targetCellSize)
    {
        var span = maximum - minimum;
        var intervalCount = Math.Max(1, (int)Math.Ceiling(span / targetCellSize));
        var step = span / intervalCount;
        var coordinates = new double[intervalCount + 1];
        for (var index = 0; index <= intervalCount; index++)
        {
            coordinates[index] = index == intervalCount
                ? maximum
                : minimum + (index * step);
        }

        return coordinates;
    }

    private static CartesianBoundarySegment CreateBoundarySegment(
        int cellId,
        CartesianBoundaryLabel label,
        double startX,
        double startY,
        double endX,
        double endY)
    {
        return new CartesianBoundarySegment(
            SegmentId: string.Create(CultureInfo.InvariantCulture, $"{label}:{cellId}"),
            Label: label,
            CellId: cellId,
            Start: new SolverPoint(startX, startY),
            End: new SolverPoint(endX, endY));
    }

    private static string CreateSignature(
        IEnumerable<CartesianBackgroundCell> cells,
        IEnumerable<CartesianBoundarySegment> boundarySegments)
    {
        var payload = string.Join(
            "||",
            cells.Select(cell => string.Create(
                    CultureInfo.InvariantCulture,
                    $"cell:{cell.Id}:{cell.MinX:G17}:{cell.MaxX:G17}:{cell.MinY:G17}:{cell.MaxY:G17}:{string.Join(',', cell.BoundaryLabels)}"))
                .Concat(boundarySegments.Select(segment => string.Create(
                    CultureInfo.InvariantCulture,
                    $"boundary:{segment.SegmentId}:{segment.Label}:{segment.CellId}:{segment.Start.X:G17}:{segment.Start.Y:G17}:{segment.End.X:G17}:{segment.End.Y:G17}"))));

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes);
    }
}
