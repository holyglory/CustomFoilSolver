namespace CustomFoilSolver.Polar;

public sealed class ShapePreservingSpline
{
    private readonly double[] x;
    private readonly double[] y;
    private readonly double[] tangents;

    public ShapePreservingSpline(
        IReadOnlyList<double> x,
        IReadOnlyList<double> y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);

        if (x.Count != y.Count)
        {
            throw new ArgumentException("Spline x and y inputs must have the same length.");
        }

        if (x.Count < 3)
        {
            throw new ArgumentException("Shape-preserving spline interpolation requires at least three anchor points.");
        }

        this.x = x.ToArray();
        this.y = y.ToArray();

        for (var index = 1; index < this.x.Length; index++)
        {
            if (!double.IsFinite(this.x[index - 1]) || !double.IsFinite(this.x[index]))
            {
                throw new ArgumentOutOfRangeException(nameof(x), "Spline x values must be finite.");
            }

            if (!double.IsFinite(this.y[index - 1]) || !double.IsFinite(this.y[index]))
            {
                throw new ArgumentOutOfRangeException(nameof(y), "Spline y values must be finite.");
            }

            if (this.x[index] <= this.x[index - 1])
            {
                throw new ArgumentException("Spline x values must be strictly increasing.", nameof(x));
            }
        }

        tangents = BuildTangents(this.x, this.y);
    }

    public bool TryInterpolate(double queryX, out double value)
    {
        if (!double.IsFinite(queryX))
        {
            throw new ArgumentOutOfRangeException(nameof(queryX), "Interpolation queries must be finite.");
        }

        if (queryX < x[0] || queryX > x[^1])
        {
            value = default;
            return false;
        }

        if (queryX == x[^1])
        {
            value = y[^1];
            return true;
        }

        var intervalIndex = Array.BinarySearch(x, queryX);
        if (intervalIndex >= 0)
        {
            value = y[intervalIndex];
            return true;
        }

        intervalIndex = ~intervalIndex - 1;
        var intervalWidth = x[intervalIndex + 1] - x[intervalIndex];
        var t = (queryX - x[intervalIndex]) / intervalWidth;
        var t2 = t * t;
        var t3 = t2 * t;

        var h00 = (2.0 * t3) - (3.0 * t2) + 1.0;
        var h10 = t3 - (2.0 * t2) + t;
        var h01 = (-2.0 * t3) + (3.0 * t2);
        var h11 = t3 - t2;

        value =
            (h00 * y[intervalIndex])
            + (h10 * intervalWidth * tangents[intervalIndex])
            + (h01 * y[intervalIndex + 1])
            + (h11 * intervalWidth * tangents[intervalIndex + 1]);
        return true;
    }

    public double Interpolate(double queryX)
    {
        return TryInterpolate(queryX, out var value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(queryX), "Interpolation queries must remain within the converged anchor envelope.");
    }

    private static double[] BuildTangents(
        IReadOnlyList<double> x,
        IReadOnlyList<double> y)
    {
        var count = x.Count;
        var h = new double[count - 1];
        var slopes = new double[count - 1];

        for (var index = 0; index < count - 1; index++)
        {
            h[index] = x[index + 1] - x[index];
            slopes[index] = (y[index + 1] - y[index]) / h[index];
        }

        var tangents = new double[count];
        tangents[0] = ComputeEndpointSlope(h[0], h[1], slopes[0], slopes[1]);
        tangents[^1] = ComputeEndpointSlope(h[^1], h[^2], slopes[^1], slopes[^2]);

        for (var index = 1; index < count - 1; index++)
        {
            if (slopes[index - 1] == 0.0 || slopes[index] == 0.0 || Math.Sign(slopes[index - 1]) != Math.Sign(slopes[index]))
            {
                tangents[index] = 0.0;
                continue;
            }

            var w1 = (2.0 * h[index]) + h[index - 1];
            var w2 = h[index] + (2.0 * h[index - 1]);
            tangents[index] = (w1 + w2) / ((w1 / slopes[index - 1]) + (w2 / slopes[index]));
        }

        return tangents;
    }

    private static double ComputeEndpointSlope(
        double nearWidth,
        double farWidth,
        double nearSlope,
        double farSlope)
    {
        var tangent = (((2.0 * nearWidth) + farWidth) * nearSlope - (nearWidth * farSlope))
            / (nearWidth + farWidth);

        if (Math.Sign(tangent) != Math.Sign(nearSlope))
        {
            return 0.0;
        }

        if (Math.Sign(nearSlope) != Math.Sign(farSlope) && Math.Abs(tangent) > Math.Abs(3.0 * nearSlope))
        {
            return 3.0 * nearSlope;
        }

        return tangent;
    }
}
