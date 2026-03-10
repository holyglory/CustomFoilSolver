using System;
using System.Linq;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Diagnostics;
using CustomFoilSolver.Meshing.Domain;

var recipe = new MeshRecipeMetadata(
    MeshGenerationPreset.SolverDefault,
    new MeshWallSpacingAssumption("wall-default", 1_000_000.0, 1.0, 0.001, "Conservative"),
    1.0,
    false,
    "Preset only",
    new MeshRefinementRecipe(
        new[] { new MeshWakeRecipeEntry("main", 0, 0.9, 0.0, 0.5, 0.2, 0.1, 0.1) },
        Array.Empty<MeshGapRecipeEntry>(),
        "WAKE"));

var mesh = new SolverMesh(
    new[]
    {
        new SolverCell(0, new[] { 0, 1, 2, 3 }, SolverCellType.Fluid),
        new SolverCell(1, new[] { 1, 4, 5, 6 }, SolverCellType.Fluid),
    },
    new[]
    {
        new SolverFace(0, new SolverPoint(0.0, 0.0), new SolverPoint(1.0, 0.0), 0, null, "wall-main"),
        new SolverFace(1, new SolverPoint(1.0, 0.0), new SolverPoint(1.0, 1.0), 0, 1),
        new SolverFace(2, new SolverPoint(1.0, 1.0), new SolverPoint(0.0, 1.0), 0, null, "farfield-top"),
        new SolverFace(3, new SolverPoint(0.0, 1.0), new SolverPoint(0.0, 0.0), 0, null, "farfield-left"),
        new SolverFace(4, new SolverPoint(2.0, 0.0), new SolverPoint(2.0, 1.0), 1, null, "wake-main"),
        new SolverFace(5, new SolverPoint(2.0, 1.0), new SolverPoint(1.0, 1.0), 1, null, "farfield-top-2"),
        new SolverFace(6, new SolverPoint(1.0, 0.0), new SolverPoint(2.0, 0.0), 1, null, "farfield-bottom"),
    },
    new[]
    {
        new SolverBoundarySegment("wall-main", SolverBoundaryType.Wall, "main", new[] { 0 }),
        new SolverBoundarySegment("wake-main", SolverBoundaryType.Wake, "main", new[] { 4 }),
        new SolverBoundarySegment("farfield-top", SolverBoundaryType.Farfield, null, new[] { 2 }),
        new SolverBoundarySegment("farfield-left", SolverBoundaryType.Farfield, null, new[] { 3 }),
        new SolverBoundarySegment("farfield-top-2", SolverBoundaryType.Farfield, null, new[] { 5 }),
        new SolverBoundarySegment("farfield-bottom", SolverBoundaryType.Farfield, null, new[] { 6 }),
    },
    new[] { new SolverBodyIdentity("main", "Main", 0) },
    recipe);

var report = new MeshQualityEvaluator().Evaluate(mesh, mesh.Recipe, MeshGenerationDiagnostics.Empty);
Console.WriteLine($"Accepted={report.Accepted}");
Console.WriteLine($"Area={report.MinimumSignedCellArea}");
Console.WriteLine($"Aspect={report.MaximumAspectRatio}");
Console.WriteLine($"Corner={report.MinimumCornerAngleDegrees}");
Console.WriteLine($"Orth={report.MinimumFaceOrthogonality}");
Console.WriteLine($"Errors={report.Diagnostics.Errors.Count}");
foreach (var error in report.Diagnostics.Errors)
{
    Console.WriteLine($"ERR {error.Code} {error.Message} m={error.MeasuredValue} t={error.Threshold}");
}
