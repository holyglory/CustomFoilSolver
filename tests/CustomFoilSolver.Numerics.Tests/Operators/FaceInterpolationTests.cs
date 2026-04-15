using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Operators;

namespace CustomFoilSolver.Numerics.Tests.Operators;

public sealed class FaceInterpolationTests
{
    [Fact]
    public void InterpolateCentralReconstructedValue_recovers_linear_field_on_skewed_interior_face()
    {
        var mesh = CreateTwoCellSkewedMesh();
        var topology = FiniteVolumeTopology.Build(mesh);
        var cellValues = Enumerable.Range(0, mesh.CellCount)
            .Select(cellIndex => EvaluateLinearField(mesh.CellCenterX[cellIndex], mesh.CellCenterY[cellIndex]))
            .ToArray();
        var gradientX = Enumerable.Repeat(2.0, mesh.CellCount).ToArray();
        var gradientY = Enumerable.Repeat(-3.0, mesh.CellCount).ToArray();

        var interpolated = FaceInterpolation.InterpolateCentralReconstructedValue(
            topology,
            faceIndex: 1,
            cellValues,
            gradientX,
            gradientY);

        Assert.Equal(
            EvaluateLinearField(mesh.FaceCenterX[1], mesh.FaceCenterY[1]),
            interpolated,
            10);
    }

    private static ControlVolumeMesh CreateTwoCellSkewedMesh()
    {
        var recipe = MeshRecipeMetadata.ForAcceptedMesh(
            MeshGenerationPreset.SolverDefault,
            new MeshWallSpacingAssumption(
                AssumptionId: "face-interpolation-test",
                ReferenceReynoldsNumber: 1_000_000.0,
                TargetWallYPlus: 1.0,
                FirstLayerHeight: 1.0e-5,
                Notes: "Face interpolation unit test mesh"),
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
                new SolverCell(1, [1, 4, 5, 6], SolverCellType.CutCell),
            ],
            Faces:
            [
                new SolverFace(0, new SolverPoint(0.0, 0.0), new SolverPoint(1.0, 0.0), 0, null, "bottom-left"),
                new SolverFace(1, new SolverPoint(1.0, 0.0), new SolverPoint(1.0, 1.0), 0, 1, "interior"),
                new SolverFace(2, new SolverPoint(1.0, 1.0), new SolverPoint(0.0, 1.0), 0, null, "top-left"),
                new SolverFace(3, new SolverPoint(0.0, 1.0), new SolverPoint(0.0, 0.0), 0, null, "left"),
                new SolverFace(4, new SolverPoint(1.0, 0.0), new SolverPoint(3.0, 0.0), 1, null, "bottom-right"),
                new SolverFace(5, new SolverPoint(3.0, 0.0), new SolverPoint(3.0, 1.0), 1, null, "right"),
                new SolverFace(6, new SolverPoint(3.0, 1.0), new SolverPoint(1.0, 1.0), 1, null, "top-right"),
            ],
            Boundaries:
            [
                new SolverBoundarySegment("bottom-left", SolverBoundaryType.Farfield, null, [0]),
                new SolverBoundarySegment("top-left", SolverBoundaryType.Farfield, null, [2]),
                new SolverBoundarySegment("left", SolverBoundaryType.Farfield, null, [3]),
                new SolverBoundarySegment("bottom-right", SolverBoundaryType.Farfield, null, [4]),
                new SolverBoundarySegment("right", SolverBoundaryType.Farfield, null, [5]),
                new SolverBoundarySegment("top-right", SolverBoundaryType.Farfield, null, [6]),
            ],
            BodyIdentities: [],
            Recipe: recipe);

        return ControlVolumeMesh.FromSolverMesh(solverMesh);
    }

    private static double EvaluateLinearField(double x, double y)
    {
        return (2.0 * x) - (3.0 * y) + 1.0;
    }
}
