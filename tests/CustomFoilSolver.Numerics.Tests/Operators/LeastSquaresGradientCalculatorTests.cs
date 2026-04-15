using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Operators;

namespace CustomFoilSolver.Numerics.Tests.Operators;

public sealed class LeastSquaresGradientCalculatorTests
{
    [Fact]
    public void ComputeScalarGradient_recovers_linear_field_from_boundary_samples()
    {
        var mesh = CreateSingleCellSquareMesh();
        var topology = FiniteVolumeTopology.Build(mesh);
        var values = new[]
        {
            EvaluateLinearField(mesh.CellCenterX[0], mesh.CellCenterY[0]),
        };
        var gradientX = new double[mesh.CellCount];
        var gradientY = new double[mesh.CellCount];

        LeastSquaresGradientCalculator.ComputeScalarGradient(
            topology,
            values,
            (_, boundaryFace) => EvaluateLinearField(
                mesh.FaceCenterX[boundaryFace.FaceIndex],
                mesh.FaceCenterY[boundaryFace.FaceIndex]),
            gradientX,
            gradientY);

        Assert.Equal(2.0, gradientX[0], 10);
        Assert.Equal(-3.0, gradientY[0], 10);
    }

    [Fact]
    public void ComputeScalarGradient_skips_non_finite_boundary_samples()
    {
        var mesh = CreateSingleCellSquareMesh();
        var topology = FiniteVolumeTopology.Build(mesh);
        var values = new[]
        {
            EvaluateLinearField(mesh.CellCenterX[0], mesh.CellCenterY[0]),
        };
        var gradientX = new double[mesh.CellCount];
        var gradientY = new double[mesh.CellCount];

        LeastSquaresGradientCalculator.ComputeScalarGradient(
            topology,
            values,
            (_, boundaryFace) => boundaryFace.FaceIndex == 0
                ? double.NaN
                : EvaluateLinearField(
                    mesh.FaceCenterX[boundaryFace.FaceIndex],
                    mesh.FaceCenterY[boundaryFace.FaceIndex]),
            gradientX,
            gradientY);

        Assert.Equal(2.0, gradientX[0], 10);
        Assert.Equal(-3.0, gradientY[0], 10);
    }

    private static ControlVolumeMesh CreateSingleCellSquareMesh()
    {
        var recipe = MeshRecipeMetadata.ForAcceptedMesh(
            MeshGenerationPreset.SolverDefault,
            new MeshWallSpacingAssumption(
                AssumptionId: "lsq-test",
                ReferenceReynoldsNumber: 1_000_000.0,
                TargetWallYPlus: 1.0,
                FirstLayerHeight: 1.0e-5,
                Notes: "Least-squares test mesh"),
            referenceChord: 1.0,
            warningsIssued: false,
            overrideSummary: "Unit test mesh",
            referenceConventions: new MeshReferenceConventions(
                ReferenceArea: 1.0,
                UnitSpan: 1.0,
                ChordSource: "ExplicitUnitTestChord",
                AreaConvention: "ReferenceChordTimesUnitSpan",
                AxisConvention: "CanonicalFreestreamPositiveX"));

        var solverMesh = new SolverMesh(
            Cells:
            [
                new SolverCell(0, [0, 1, 2, 3], SolverCellType.CutCell),
            ],
            Faces:
            [
                new SolverFace(0, new SolverPoint(0.0, 0.0), new SolverPoint(1.0, 0.0), 0, null, "bottom"),
                new SolverFace(1, new SolverPoint(1.0, 0.0), new SolverPoint(1.0, 1.0), 0, null, "right"),
                new SolverFace(2, new SolverPoint(1.0, 1.0), new SolverPoint(0.0, 1.0), 0, null, "top"),
                new SolverFace(3, new SolverPoint(0.0, 1.0), new SolverPoint(0.0, 0.0), 0, null, "left"),
            ],
            Boundaries:
            [
                new SolverBoundarySegment("bottom", SolverBoundaryType.Farfield, null, [0]),
                new SolverBoundarySegment("right", SolverBoundaryType.Farfield, null, [1]),
                new SolverBoundarySegment("top", SolverBoundaryType.Farfield, null, [2]),
                new SolverBoundarySegment("left", SolverBoundaryType.Farfield, null, [3]),
            ],
            BodyIdentities: [],
            Recipe: recipe);

        return ControlVolumeMesh.FromSolverMesh(solverMesh);
    }

    private static double EvaluateLinearField(double x, double y)
    {
        return (2.0 * x) - (3.0 * y) + 1.25;
    }
}
