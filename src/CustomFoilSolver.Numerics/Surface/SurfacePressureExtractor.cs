using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Operators;

namespace CustomFoilSolver.Numerics.Surface;

public sealed record SurfacePressurePoint(double X, double Y, double Cp)
{
    public double X { get; } = double.IsFinite(X)
        ? X
        : throw new ArgumentOutOfRangeException(nameof(X), "Surface sample X must be finite.");

    public double Y { get; } = double.IsFinite(Y)
        ? Y
        : throw new ArgumentOutOfRangeException(nameof(Y), "Surface sample Y must be finite.");

    public double Cp { get; } = double.IsFinite(Cp)
        ? Cp
        : throw new ArgumentOutOfRangeException(nameof(Cp), "Pressure coefficient must be finite.");
}

public sealed record SurfacePressureSeries(
    string BodyId,
    string DisplayName,
    int InputOrder,
    IReadOnlyList<SurfacePressurePoint> Samples)
{
    public string BodyId { get; } = string.IsNullOrWhiteSpace(BodyId)
        ? throw new ArgumentException("Surface pressure series body id is required.", nameof(BodyId))
        : BodyId;

    public string DisplayName { get; } = string.IsNullOrWhiteSpace(DisplayName)
        ? throw new ArgumentException("Surface pressure series display name is required.", nameof(DisplayName))
        : DisplayName;

    public int InputOrder { get; } = InputOrder >= 0
        ? InputOrder
        : throw new ArgumentOutOfRangeException(nameof(InputOrder), "Surface pressure series input order must be zero or greater.");

    public IReadOnlyList<SurfacePressurePoint> Samples { get; } = Samples is { Count: > 0 }
        ? Samples
        : throw new ArgumentException("Surface pressure series must contain at least one sample.", nameof(Samples));
}

public sealed class SurfacePressureExtractor
{
    public IReadOnlyList<SurfacePressureSeries> Extract(TurbulentSolveState solveState)
    {
        ArgumentNullException.ThrowIfNull(solveState);

        var staticPressureInfinity = solveState.FreestreamBoundary.StaticPressure;
        var dynamicPressure = SurfaceForceIntegrator.ComputeDynamicPressure(solveState);
        var topology = FiniteVolumeTopology.Build(solveState.Mesh);
        var staticPressure = new double[solveState.Mesh.CellCount];
        var pressureGradientX = new double[solveState.Mesh.CellCount];
        var pressureGradientY = new double[solveState.Mesh.CellCount];
        for (var cellIndex = 0; cellIndex < solveState.Mesh.CellCount; cellIndex++)
        {
            staticPressure[cellIndex] = SurfaceFieldSampling.ComputeStaticPressure(
                solveState.Fields,
                cellIndex,
                solveState.FlowModel.HeatCapacityRatio);
        }

        LeastSquaresGradientCalculator.ComputeScalarGradient(
            topology,
            staticPressure,
            (_, boundaryFace) => boundaryFace.BoundaryType == SolverBoundaryType.Farfield
                ? staticPressureInfinity
                : double.NaN,
            pressureGradientX,
            pressureGradientY);

        return solveState.Mesh.GetWallSurfaces()
            .Select(surface => new SurfacePressureSeries(
                surface.BodyId,
                surface.DisplayName,
                surface.InputOrder,
                surface.OrderedFaceIndices
                    .Select(faceIndex =>
                    {
                        var wallStaticPressure = SurfaceFieldSampling.ReconstructBoundaryStaticPressure(
                            solveState.Mesh,
                            topology,
                            staticPressure,
                            pressureGradientX,
                            pressureGradientY,
                            staticPressureInfinity,
                            faceIndex);
                        return new SurfacePressurePoint(
                            solveState.Mesh.FaceCenterX[faceIndex],
                            solveState.Mesh.FaceCenterY[faceIndex],
                            (wallStaticPressure - staticPressureInfinity) / dynamicPressure);
                    })
                    .ToArray()))
            .ToArray();
    }
}
