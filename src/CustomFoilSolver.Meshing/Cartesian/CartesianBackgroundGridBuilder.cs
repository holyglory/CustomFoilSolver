using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CustomFoilSolver.Geometry.Sections;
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

public sealed record CartesianSquareAddress(
    int Level,
    int XIndex,
    int YIndex)
{
    public int Level { get; } = Level >= 0
        ? Level
        : throw new ArgumentOutOfRangeException(nameof(Level), "Square-address refinement level must be zero or greater.");

    public int XIndex { get; } = XIndex >= 0
        ? XIndex
        : throw new ArgumentOutOfRangeException(nameof(XIndex), "Square-address x-index must be zero or greater.");

    public int YIndex { get; } = YIndex >= 0
        ? YIndex
        : throw new ArgumentOutOfRangeException(nameof(YIndex), "Square-address y-index must be zero or greater.");
}

public sealed record CartesianBackgroundCell(
    int Id,
    double MinX,
    double MaxX,
    double MinY,
    double MaxY,
    IReadOnlyList<CartesianBoundaryLabel> BoundaryLabels,
    CartesianSquareAddress? SquareAddress = null)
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

    public CartesianSquareAddress? SquareAddress { get; } = SquareAddress;
}

public readonly record struct CartesianCellBounds(
    double MinX,
    double MaxX,
    double MinY,
    double MaxY)
{
    public double MinX { get; } = MinX;

    public double MaxX { get; } = MaxX > MinX
        ? MaxX
        : throw new ArgumentOutOfRangeException(nameof(MaxX), "Cell max-x must be greater than min-x.");

    public double MinY { get; } = MinY;

    public double MaxY { get; } = MaxY > MinY
        ? MaxY
        : throw new ArgumentOutOfRangeException(nameof(MaxY), "Cell max-y must be greater than min-y.");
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

    public CartesianDenseLeafGridStorage DenseStorage => denseStorage ??= CartesianDenseLeafGridStorage.Create(this);

    private CartesianDenseLeafGridStorage? denseStorage;

    public double ResolveCellSize(CartesianBackgroundCell cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        if (cell.SquareAddress is null)
        {
            return Math.Min(cell.MaxX - cell.MinX, cell.MaxY - cell.MinY);
        }

        return CellSize / Math.Pow(2.0, cell.SquareAddress.Level);
    }

    public CartesianCellBounds ResolveBounds(CartesianBackgroundCell cell)
    {
        ArgumentNullException.ThrowIfNull(cell);

        if (cell.SquareAddress is null)
        {
            return new CartesianCellBounds(cell.MinX, cell.MaxX, cell.MinY, cell.MaxY);
        }

        var resolvedCellSize = ResolveCellSize(cell);
        var minX = Domain.MinX + (cell.SquareAddress.XIndex * resolvedCellSize);
        var minY = Domain.MinY + (cell.SquareAddress.YIndex * resolvedCellSize);
        return new CartesianCellBounds(minX, minX + resolvedCellSize, minY, minY + resolvedCellSize);
    }
}

public sealed class CartesianDenseLeafGridStorage
{
    private CartesianDenseLeafGridStorage(
        double originX,
        double originY,
        double rootCellSize,
        int[] ids,
        int[] levels,
        int[] xIndices,
        int[] yIndices,
        byte[] boundaryMasks)
    {
        OriginX = originX;
        OriginY = originY;
        RootCellSize = rootCellSize;
        Ids = ids;
        Levels = levels;
        XIndices = xIndices;
        YIndices = yIndices;
        BoundaryMasks = boundaryMasks;
    }

    public double OriginX { get; }

    public double OriginY { get; }

    public double RootCellSize { get; }

    public int Count => Ids.Length;

    public int[] Ids { get; }

    public int[] Levels { get; }

    public int[] XIndices { get; }

    public int[] YIndices { get; }

    public byte[] BoundaryMasks { get; }

    public static CartesianDenseLeafGridStorage Create(CartesianBackgroundGrid grid)
    {
        ArgumentNullException.ThrowIfNull(grid);

        var count = grid.Cells.Count;
        var ids = new int[count];
        var levels = new int[count];
        var xIndices = new int[count];
        var yIndices = new int[count];
        var boundaryMasks = new byte[count];

        for (var index = 0; index < count; index++)
        {
            var cell = grid.Cells[index];
            ids[index] = cell.Id;
            levels[index] = cell.SquareAddress?.Level ?? 0;
            xIndices[index] = cell.SquareAddress?.XIndex ?? 0;
            yIndices[index] = cell.SquareAddress?.YIndex ?? 0;
            boundaryMasks[index] = EncodeBoundaryMask(cell.BoundaryLabels);
        }

        return new CartesianDenseLeafGridStorage(
            grid.Domain.MinX,
            grid.Domain.MinY,
            grid.CellSize,
            ids,
            levels,
            xIndices,
            yIndices,
            boundaryMasks);
    }

    private static byte EncodeBoundaryMask(IReadOnlyList<CartesianBoundaryLabel> labels)
    {
        var mask = 0;
        foreach (var label in labels)
        {
            mask |= label switch
            {
                CartesianBoundaryLabel.LeftFarfield => 1 << 0,
                CartesianBoundaryLabel.RightFarfield => 1 << 1,
                CartesianBoundaryLabel.BottomFarfield => 1 << 2,
                CartesianBoundaryLabel.TopFarfield => 1 << 3,
                _ => 0,
            };
        }

        return (byte)mask;
    }
}

public sealed class CartesianBackgroundGridBuilder
{
    private const double CoordinateTolerance = 1.0e-9;

    public CartesianBackgroundGrid Build(
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizingField,
        FarfieldDomain domain)
    {
        ArgumentNullException.ThrowIfNull(surfaces);
        ArgumentNullException.ThrowIfNull(sizingField);
        ArgumentNullException.ThrowIfNull(domain);

        var nominalCellSize = sizingField.IntentOverrides?.GlobalTargetCellSizeInReferenceChords is double
            ? sizingField.Adaptive.GlobalTargetCellSize
            : Math.Max(
                sizingField.Adaptive.GlobalTargetCellSize,
                Math.Max(domain.Width, domain.Height) / sizingField.BackgroundIntervalsPerAxis);
        var effectiveCellSize = Math.Max(nominalCellSize, CoordinateTolerance);
        var protectedXCoordinates = CollectProtectedCoordinates(
            surfaces,
            point => point.X);
        var protectedYCoordinates = CollectProtectedCoordinates(
            surfaces,
            point => point.Y);
        var xPhase = ResolveUniformPhase(effectiveCellSize, protectedXCoordinates);
        var yPhase = TryResolveHorizontalSymmetryAxis(surfaces, out var symmetryAxisY)
            && Math.Abs((domain.MaxY - symmetryAxisY) - (symmetryAxisY - domain.MinY)) <= effectiveCellSize * 0.25
            ? ResolveSymmetricUniformPhase(symmetryAxisY, effectiveCellSize, protectedYCoordinates)
            : ResolveUniformPhase(effectiveCellSize, protectedYCoordinates);
        var xCoordinates = BuildUniformCoordinates(domain.MinX, domain.MaxX, effectiveCellSize, xPhase);
        var yCoordinates = BuildUniformCoordinates(domain.MinY, domain.MaxY, effectiveCellSize, yPhase);
        var actualDomain = BuildActualDomain(surfaces, domain, xCoordinates, yCoordinates);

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
                    labels,
                    new CartesianSquareAddress(Level: 0, XIndex: xIndex, YIndex: yIndex)));
                cellId++;
            }
        }

        return new CartesianBackgroundGrid(
            actualDomain,
            effectiveCellSize,
            cells,
            boundarySegments,
            CreateSignature(cells, boundarySegments));
    }

    private static IReadOnlyList<double> BuildUniformCoordinates(
        double minimum,
        double maximum,
        double targetCellSize,
        double phase)
    {
        var span = maximum - minimum;
        var step = Math.Max(targetCellSize, CoordinateTolerance);
        if (span <= step + CoordinateTolerance)
        {
            var first = AlignBelow(minimum, step, phase);
            return [first, first + step];
        }

        var firstCoordinate = AlignBelow(minimum, step, phase);
        var lastCoordinate = AlignAbove(maximum, step, phase);
        var cellCount = (int)Math.Round((lastCoordinate - firstCoordinate) / step, MidpointRounding.AwayFromZero);
        var coordinates = new List<double>(cellCount + 1);
        for (var index = 0; index <= cellCount; index++)
        {
            coordinates.Add(firstCoordinate + (index * step));
        }

        return coordinates
            .DistinctBy(value => Math.Round(value, 12))
            .OrderBy(value => value)
            .ToArray();
    }

    private static FarfieldDomain BuildActualDomain(
        SectionSurfaceDiscretization surfaces,
        FarfieldDomain requestedDomain,
        IReadOnlyList<double> xCoordinates,
        IReadOnlyList<double> yCoordinates)
    {
        var surfacePoints = surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .SelectMany(chain => chain.Loop)
            .ToArray();
        var surfaceMinX = surfacePoints.Min(point => point.X);
        var surfaceMaxX = surfacePoints.Max(point => point.X);
        var surfaceMinY = surfacePoints.Min(point => point.Y);
        var surfaceMaxY = surfacePoints.Max(point => point.Y);
        var centerY = 0.5 * (surfaceMinY + surfaceMaxY);
        var actualMinX = xCoordinates[0];
        var actualMaxX = xCoordinates[^1];
        var actualMinY = yCoordinates[0];
        var actualMaxY = yCoordinates[^1];

        return new FarfieldDomain(
            actualMinX,
            actualMaxX,
            actualMinY,
            actualMaxY,
            UpstreamExtent: Math.Max(requestedDomain.UpstreamExtent, surfaceMinX - actualMinX),
            DownstreamExtent: Math.Max(requestedDomain.DownstreamExtent, actualMaxX - surfaceMaxX),
            LateralExtent: Math.Max(requestedDomain.LateralExtent, Math.Max(actualMaxY - centerY, centerY - actualMinY)));
    }

    private static IReadOnlyList<double> CollectProtectedCoordinates(
        SectionSurfaceDiscretization surfaces,
        Func<SectionPoint, double> selector)
    {
        return surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .SelectMany(chain =>
            {
                var minimum = chain.Loop.Min(selector);
                var maximum = chain.Loop.Max(selector);
                return new[]
                {
                    minimum,
                    maximum,
                    selector(chain.LeadingEdge),
                    selector(chain.TrailingEdgeMidpoint),
                };
            })
            .DistinctBy(value => Math.Round(value, 12))
            .ToArray();
    }

    private static double ResolveUniformPhase(
        double step,
        IReadOnlyList<double> protectedCoordinates)
    {
        var candidateFractions = new[] { 0.07, 0.17, 0.25, 0.33, 0.50, 0.67, 0.75, 0.83, 0.93 };
        var bestPhase = PositiveModulo(step * 0.5, step);
        var bestClearance = double.NegativeInfinity;

        foreach (var candidateFraction in candidateFractions)
        {
            var phase = PositiveModulo(step * candidateFraction, step);
            var clearance = protectedCoordinates.Count == 0
                ? step * 0.5
                : protectedCoordinates
                    .Select(coordinate => ClearanceToUniformGridLine(coordinate, step, phase))
                    .DefaultIfEmpty(step * 0.5)
                    .Min();

            if (clearance > bestClearance)
            {
                bestClearance = clearance;
                bestPhase = phase;
            }
        }

        return bestPhase;
    }

    private static double ResolveSymmetricUniformPhase(
        double symmetryAxis,
        double step,
        IReadOnlyList<double> protectedCoordinates)
    {
        var lineCenteredPhase = PositiveModulo(symmetryAxis, step);
        var cellCenteredPhase = PositiveModulo(symmetryAxis - (0.5 * step), step);
        var lineCenteredClearance = protectedCoordinates.Count == 0
            ? step * 0.5
            : protectedCoordinates.Min(coordinate => ClearanceToUniformGridLine(coordinate, step, lineCenteredPhase));
        var cellCenteredClearance = protectedCoordinates.Count == 0
            ? step * 0.5
            : protectedCoordinates.Min(coordinate => ClearanceToUniformGridLine(coordinate, step, cellCenteredPhase));

        return cellCenteredClearance > lineCenteredClearance
            ? cellCenteredPhase
            : lineCenteredPhase;
    }

    private static double ClearanceToUniformGridLine(
        double coordinate,
        double step,
        double phase)
    {
        var normalized = (coordinate - phase) / step;
        var nearest = Math.Round(normalized);
        var nearestLine = phase + (nearest * step);
        return Math.Abs(coordinate - nearestLine);
    }

    private static double AlignBelow(double value, double step, double phase)
    {
        var factor = Math.Floor((value - phase) / step);
        return phase + (factor * step);
    }

    private static double AlignAbove(double value, double step, double phase)
    {
        var factor = Math.Ceiling((value - phase) / step);
        return phase + (factor * step);
    }

    private static double PositiveModulo(double value, double modulus)
    {
        var remainder = value % modulus;
        return remainder < 0.0
            ? remainder + modulus
            : remainder;
    }

    private static bool TryResolveHorizontalSymmetryAxis(
        SectionSurfaceDiscretization surfaces,
        out double axisY)
    {
        var allYCoordinates = surfaces.Chains
            .SelectMany(chain => chain.Loop.Select(point => point.Y))
            .ToArray();
        if (allYCoordinates.Length == 0)
        {
            axisY = 0.0;
            return false;
        }

        var minimumY = allYCoordinates.Min();
        var maximumY = allYCoordinates.Max();
        var candidateAxis = 0.5 * (minimumY + maximumY);
        if (Math.Abs(candidateAxis) > 1.0e-6)
        {
            axisY = candidateAxis;
            return false;
        }

        axisY = candidateAxis;
        return true;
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
            cells.Select(cell => cell.SquareAddress is null
                ? $"cell:{cell.Id}:{cell.MinX:G17}:{cell.MaxX:G17}:{cell.MinY:G17}:{cell.MaxY:G17}:{string.Join(',', cell.BoundaryLabels)}"
                : $"cell:{cell.Id}:{cell.SquareAddress.Level}:{cell.SquareAddress.XIndex}:{cell.SquareAddress.YIndex}:{string.Join(',', cell.BoundaryLabels)}")
                .Concat(boundarySegments.Select(segment => string.Create(
                    CultureInfo.InvariantCulture,
                    $"boundary:{segment.SegmentId}:{segment.Label}:{segment.CellId}:{segment.Start.X:G17}:{segment.Start.Y:G17}:{segment.End.X:G17}:{segment.End.Y:G17}"))));

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes);
    }
}
