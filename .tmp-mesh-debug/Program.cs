using Clipper2Lib;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;

var fixtureRoot = Path.GetFullPath(Path.Combine(
    AppContext.BaseDirectory,
    "..",
    "..",
    "..",
    "..",
    "tests",
    "CustomFoilSolver.Geometry.Tests",
    "Fixtures"));
var airfoilFileName = args.Length > 0 ? args[0] : "clarky.dat";
var geometryPath = Path.Combine(fixtureRoot, "Geometry", "Corpus", "uiuc-validation", airfoilFileName);
var rawText = File.ReadAllText(geometryPath);

var importer = new GeometryImporter(new SeligParser());
var geometryResult = importer.Import(new GeometryImportRequest(
    1.0,
    [new GeometryElementInput("main", rawText, airfoilFileName)],
    sectionName: Path.GetFileNameWithoutExtension(airfoilFileName)));

if (!geometryResult.Accepted || geometryResult.Geometry is null)
{
    Console.WriteLine("geometry import failed");
    return;
}

var mesher = new SectionMesher();
var meshResult = mesher.Generate(new MeshGenerationRequest(
    geometryResult.Geometry,
    MeshGenerationPreset.SolverDefault,
    OperatingPointHint: new MeshOperatingPointHint(200000.0, 1.0, "debug")));

var surfaces = new SectionSurfaceDiscretizer().Discretize(geometryResult.Geometry, MeshGenerationPreset.SolverDefault);
var sizing = MeshSizingField.Compose(
    surfaces,
    MeshGenerationPreset.SolverDefault,
    operatingPointHint: new MeshOperatingPointHint(200000.0, 1.0, "debug"));
var chain = surfaces.Chains.Single();
var baseRing = chain.Loop[^1].Equals(chain.Loop[0]) ? chain.Loop.Take(chain.Loop.Count - 1).ToArray() : chain.Loop.ToArray();
var path = new PathD(baseRing.Select(point => new PointD(point.X, point.Y)));
var inflatedPaths = Clipper.InflatePaths([path], Math.Max(0.001, sizing.Surface.SurfaceCellSize * 0.02), JoinType.Round, EndType.Polygon);
var inflated = inflatedPaths.OrderByDescending(candidate => Math.Abs(Clipper.Area(candidate))).First();
Console.WriteLine("First inflated loop points:");
foreach (var point in inflated.Take(10))
{
    Console.WriteLine($"  {point.x:G17}, {point.y:G17}");
}

Console.WriteLine($"Accepted: {meshResult.Accepted}");
Console.WriteLine($"Cells: {meshResult.Mesh?.Cells.Count ?? 0}");
Console.WriteLine($"Faces: {meshResult.Mesh?.Faces.Count ?? 0}");
Console.WriteLine($"Diagnostics: {meshResult.Diagnostics.Errors.Count} errors, {meshResult.Diagnostics.Events.Count} events");
foreach (var diagnostic in meshResult.Diagnostics.Errors)
{
    Console.WriteLine($"  ERROR {diagnostic.Code} value={diagnostic.MeasuredValue:G17} threshold={diagnostic.Threshold:G17}");
}
foreach (var diagnostic in meshResult.Diagnostics.Events)
{
    Console.WriteLine($"  EVENT {diagnostic.Code} value={diagnostic.MeasuredValue:G17} threshold={diagnostic.Threshold:G17}");
}

if (meshResult.Mesh is null)
{
    return;
}

var facesById = meshResult.Mesh.Faces.ToDictionary(face => face.Id);
var collapsed = new List<(int CellId, double Area, SolverCellType CellType, SolverPoint[] Points)>();
var cellAnalyses = new List<(int CellId, SolverCellType CellType, double Area, double AspectRatio, double MinAngle, SolverPoint Centroid, SolverPoint[] Points)>();
foreach (var cell in meshResult.Mesh.Cells)
{
    var polygon = SolverCellGeometry.BuildOrderedPolygon(cell, facesById).ToArray();
    var centroid = SolverCellGeometry.ComputeCentroid(polygon);
    var area = SolverCellGeometry.ComputeSignedArea(polygon);

    if (Math.Abs(area) <= 1.0e-12)
    {
        collapsed.Add((cell.Id, area, cell.CellType, polygon));
    }

    var minX = polygon.Min(point => point.X);
    var maxX = polygon.Max(point => point.X);
    var minY = polygon.Min(point => point.Y);
    var maxY = polygon.Max(point => point.Y);
    var width = Math.Max(maxX - minX, 1.0e-12);
    var height = Math.Max(maxY - minY, 1.0e-12);
    var minAngle = SolverCellGeometry.MeasureMinimumCornerAngleDegrees(polygon);
    cellAnalyses.Add((cell.Id, cell.CellType, Math.Abs(area), Math.Max(width, height) / Math.Min(width, height), minAngle, centroid, polygon));
}
var cellAnalysesById = cellAnalyses.ToDictionary(cell => cell.CellId);

Console.WriteLine($"Collapsed cells: {collapsed.Count}");
foreach (var cell in collapsed.Take(10))
{
    Console.WriteLine($"Cell {cell.CellId} type={cell.CellType} area={cell.Area:G17}");
    foreach (var point in cell.Points)
    {
        Console.WriteLine($"  {point.X:G17}, {point.Y:G17}");
    }
}

if (collapsed.Count > 0)
{
    var target = meshResult.Mesh.Cells.Single(cell => cell.Id == collapsed[0].CellId);
    Console.WriteLine("Faces for first collapsed cell:");
    foreach (var faceId in target.FaceIds)
    {
        var face = facesById[faceId];
        Console.WriteLine($"  face {face.Id}: {face.Start.X:G17},{face.Start.Y:G17} -> {face.End.X:G17},{face.End.Y:G17}; L={face.LeftCellId}; R={face.RightCellId}; B={face.BoundarySegmentId}");
    }
}

Console.WriteLine("Worst angle cells:");
foreach (var cell in cellAnalyses.OrderBy(entry => entry.MinAngle).Take(10))
{
    Console.WriteLine($"  cell={cell.CellId} type={cell.CellType} minAngle={cell.MinAngle:G17} aspect={cell.AspectRatio:G17} centroid=({cell.Centroid.X:G17},{cell.Centroid.Y:G17})");
}

Console.WriteLine("Worst aspect cells:");
foreach (var cell in cellAnalyses.OrderByDescending(entry => entry.AspectRatio).Take(10))
{
    Console.WriteLine($"  cell={cell.CellId} type={cell.CellType} minAngle={cell.MinAngle:G17} aspect={cell.AspectRatio:G17} centroid=({cell.Centroid.X:G17},{cell.Centroid.Y:G17})");
}

foreach (var targetId in new[] { 130, 68, 2669, 928480, 928479, 13455, 933749 })
{
    var matchingCell = cellAnalyses.SingleOrDefault(entry => entry.CellId == targetId);
    if (matchingCell == default)
    {
        continue;
    }

    var cell = matchingCell;
    Console.WriteLine($"Cell {cell.CellId} detail:");
    foreach (var point in cell.Points)
    {
        Console.WriteLine($"  {point.X:G17}, {point.Y:G17}");
    }

    var meshCell = meshResult.Mesh.Cells.Single(candidate => candidate.Id == targetId);
    Console.WriteLine("  Faces:");
    foreach (var faceId in meshCell.FaceIds)
    {
        var face = facesById[faceId];
        Console.WriteLine($"    face={face.Id} {face.Start.X:G17},{face.Start.Y:G17} -> {face.End.X:G17},{face.End.Y:G17} left={face.LeftCellId} right={face.RightCellId}");
    }
}

var orthogonalityFindings = meshResult.Mesh.Faces
    .Where(face => face.RightCellId is not null)
    .Select(face =>
    {
        var left = cellAnalysesById[face.LeftCellId];
        var right = cellAnalysesById[face.RightCellId!.Value];
        var faceVectorX = face.End.X - face.Start.X;
        var faceVectorY = face.End.Y - face.Start.Y;
        var centerVectorX = right.Centroid.X - left.Centroid.X;
        var centerVectorY = right.Centroid.Y - left.Centroid.Y;
        var normalX = -faceVectorY;
        var normalY = faceVectorX;
        var denominator = Math.Max(1.0e-12, Math.Sqrt((normalX * normalX) + (normalY * normalY)) * Math.Sqrt((centerVectorX * centerVectorX) + (centerVectorY * centerVectorY)));
        var value = Math.Abs((normalX * centerVectorX) + (normalY * centerVectorY)) / denominator;
        return new
        {
            FaceId = face.Id,
            Value = value,
            LeftCellId = face.LeftCellId,
            RightCellId = face.RightCellId!.Value,
            face.Start,
            face.End,
        };
    })
    .OrderBy(entry => entry.Value)
    .Take(10)
    .ToArray();
Console.WriteLine("Worst orthogonality faces:");
foreach (var finding in orthogonalityFindings)
{
    Console.WriteLine($"  face={finding.FaceId} value={finding.Value:G17} left={finding.LeftCellId} right={finding.RightCellId} start=({finding.Start.X:G17},{finding.Start.Y:G17}) end=({finding.End.X:G17},{finding.End.Y:G17})");
}
