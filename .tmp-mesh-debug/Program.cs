using Clipper2Lib;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Meshing.Layers;
using CustomFoilSolver.Meshing.Refinement;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;
using NetTopologySuite.Geometries;
using System.Reflection;

var fixtureRoot = Path.GetFullPath(Path.Combine(
    AppContext.BaseDirectory,
    "..",
    "..",
    "..",
    "..",
    "tests",
    "CustomFoilSolver.Geometry.Tests",
    "Fixtures"));
var geometryArg = args.Length > 0 ? args[0] : "clarky.dat";
var useUiucStudyTuning = args.Skip(1).Any(arg => string.Equals(arg, "uiuc", StringComparison.OrdinalIgnoreCase));
var inspectPrimaryOnly = args.Skip(1).Any(arg => string.Equals(arg, "primary", StringComparison.OrdinalIgnoreCase));
var inspectFallbackOnly = args.Skip(1).Any(arg => string.Equals(arg, "fallback", StringComparison.OrdinalIgnoreCase));
var inspectSitesOnly = args.Skip(1).Any(arg => string.Equals(arg, "sites", StringComparison.OrdinalIgnoreCase));
var inspectStagesOnly = args.Skip(1).Any(arg => string.Equals(arg, "stages", StringComparison.OrdinalIgnoreCase));
var explicitCellIds = args
    .Skip(1)
    .Select(arg =>
    {
        const string prefix = "cell=";
        return arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && int.TryParse(arg[prefix.Length..], out var value)
            ? value
            : (int?)null;
    })
    .Where(value => value.HasValue)
    .Select(value => value!.Value)
    .ToArray();
var explicitMergePairs = args
    .Skip(1)
    .Select(arg =>
    {
        const string prefix = "merge=";
        if (!arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return ((int Left, int Right)?)null;
        }

        var tokens = arg[prefix.Length..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return tokens.Length == 2
            && int.TryParse(tokens[0], out var left)
            && int.TryParse(tokens[1], out var right)
            ? (left, right)
            : null;
    })
    .Where(value => value.HasValue)
    .Select(value => value!.Value)
    .ToArray();
var referenceChordOverride = args
    .Skip(1)
    .Select(arg =>
    {
        const string prefix = "chord=";
        return arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && double.TryParse(arg[prefix.Length..], out var value)
            ? value
            : (double?)null;
    })
    .FirstOrDefault(value => value.HasValue)
    ?? 1.0;
var geometryPath = ResolveGeometryPath(fixtureRoot, geometryArg);
var rawText = File.ReadAllText(geometryPath);

var importer = new GeometryImporter(new SeligParser());
var geometryResult = importer.Import(new GeometryImportRequest(
    referenceChordOverride,
    [new GeometryElementInput("main", rawText, Path.GetFileName(geometryPath))],
    sectionName: Path.GetFileNameWithoutExtension(geometryPath)));

if (!geometryResult.Accepted || geometryResult.Geometry is null)
{
    Console.WriteLine("geometry import failed");
    return;
}

var mesher = new SectionMesher();
var overrides = useUiucStudyTuning
    ? new MeshGenerationOverrides(
        TargetSurfacePointsPerBody: 260,
        WakeLengthInReferenceChords: 18.0,
        FarfieldRadiusInReferenceChords: 24.0)
    : null;
var operatingPointHint = useUiucStudyTuning
    ? new MeshOperatingPointHint(200900.0, 1.0, "debug")
    : null;
MeshGenerationResult? meshResult = null;
if (!inspectSitesOnly && !inspectStagesOnly && !inspectPrimaryOnly && !inspectFallbackOnly)
{
    meshResult = mesher.Generate(new MeshGenerationRequest(
        geometryResult.Geometry,
        MeshGenerationPreset.SolverDefault,
        Overrides: overrides,
        OperatingPointHint: operatingPointHint));
}

var surfaces = new SectionSurfaceDiscretizer().Discretize(geometryResult.Geometry, MeshGenerationPreset.SolverDefault, overrides);
var sizing = MeshSizingField.Compose(
    surfaces,
    MeshGenerationPreset.SolverDefault,
    overrides,
    operatingPointHint);
var collarPlan = new BoundaryLayerCollarBuilder().Build(
    surfaces,
    MeshGenerationPreset.SolverDefault,
    overrides,
    operatingPointHint);
var wakePlan = new WakeStripPlanner().Plan(surfaces, sizing);
var gapPlan = new GapRefinementPlanner().Plan(collarPlan, sizing);
Console.WriteLine($"Using UIUC tuning: {useUiucStudyTuning}");
Console.WriteLine($"Reference chord: {referenceChordOverride:G17}");
Console.WriteLine($"Geometry path: {geometryPath}");
var chain = surfaces.Chains.Single();
var collar = collarPlan.Collars.Single();
var wake = wakePlan.Strips.Single();
var baseRing = chain.Loop[^1].Equals(chain.Loop[0]) ? chain.Loop.Take(chain.Loop.Count - 1).ToArray() : chain.Loop.ToArray();
var path = new PathD(baseRing.Select(point => new PointD(point.X, point.Y)));
var inflatedPaths = Clipper.InflatePaths([path], Math.Max(0.001, sizing.Surface.SurfaceCellSize * 0.02), JoinType.Round, EndType.Polygon);
var inflated = inflatedPaths.OrderByDescending(candidate => Math.Abs(Clipper.Area(candidate))).First();
Console.WriteLine("First inflated loop points:");
foreach (var point in inflated.Take(10))
{
    Console.WriteLine($"  {point.x:G17}, {point.y:G17}");
}

var mesherAssembly = typeof(SectionMesher).Assembly;
var mesherType = mesherAssembly.GetType("CustomFoilSolver.Meshing.BodyFitted.BodyFittedHybridMesher", throwOnError: true)!;
var outerCoreModeType = mesherAssembly.GetType("CustomFoilSolver.Meshing.BodyFitted.BodyFittedOuterCoreMode", throwOnError: true)!;
var buildBodyGrid = mesherType.GetMethod("BuildBodyGrid", BindingFlags.NonPublic | BindingFlags.Static)!;
var buildBoundaryLayerCells = mesherType.GetMethod("BuildBoundaryLayerCells", BindingFlags.NonPublic | BindingFlags.Static)!;
var resolveBodyPointCount = mesherType.GetMethod("ResolveBodyPointCount", BindingFlags.NonPublic | BindingFlags.Static)!;
var resolveWakeShoulderIndices = mesherType.GetMethod("ResolveWakeShoulderIndices", BindingFlags.NonPublic | BindingFlags.Static)!;
var redistributeClosedLoop = mesherType.GetMethod("RedistributeClosedLoop", BindingFlags.NonPublic | BindingFlags.Static)!;
var coarsenTrailingEdgeShoulderBand = mesherType.GetMethod("CoarsenTrailingEdgeShoulderBand", BindingFlags.NonPublic | BindingFlags.Static)!;
var coarsenBoundaryLayerCollapseSpans = mesherType.GetMethod("CoarsenBoundaryLayerCollapseSpans", BindingFlags.NonPublic | BindingFlags.Static)!;
var targetPointCount = (int)resolveBodyPointCount.Invoke(null, [chain, sizing])!;
var redistributedBodyRing = ((IReadOnlyList<SectionPoint>)redistributeClosedLoop.Invoke(null, [chain, sizing, targetPointCount])!).ToArray();
var shoulderBandBodyRing = ((IReadOnlyList<SectionPoint>)coarsenTrailingEdgeShoulderBand.Invoke(null, [redistributedBodyRing, sizing])!).ToArray();
var coarsenedBodyRing = ((IReadOnlyList<SectionPoint>)coarsenBoundaryLayerCollapseSpans.Invoke(null, [shoulderBandBodyRing, sizing, collar])!).ToArray();
var closedShoulders = ((ValueTuple<int, int>)resolveWakeShoulderIndices.Invoke(null, [coarsenedBodyRing, sizing])!);
Console.WriteLine($"Closed body-ring point count: {coarsenedBodyRing.Length}");
Console.WriteLine($"Closed wake shoulder indices: upper={closedShoulders.Item1}, lower={closedShoulders.Item2}");
Console.WriteLine($"Closed upper shoulder point: ({coarsenedBodyRing[closedShoulders.Item1].X:G17}, {coarsenedBodyRing[closedShoulders.Item1].Y:G17})");
Console.WriteLine($"Closed lower shoulder point: ({coarsenedBodyRing[closedShoulders.Item2].X:G17}, {coarsenedBodyRing[closedShoulders.Item2].Y:G17})");
for (var index = 0; index < Math.Min(36, coarsenedBodyRing.Length); index++)
{
    Console.WriteLine($"  closed[{index}] = ({coarsenedBodyRing[index].X:G17}, {coarsenedBodyRing[index].Y:G17})");
}
for (var index = Math.Max(0, coarsenedBodyRing.Length - 36); index < coarsenedBodyRing.Length; index++)
{
    Console.WriteLine($"  closed[{index}] = ({coarsenedBodyRing[index].X:G17}, {coarsenedBodyRing[index].Y:G17})");
}
Console.WriteLine($"Sizing surface cell={sizing.Surface.SurfaceCellSize:G17} LE cell={sizing.Surface.LeadingEdgeCellSize:G17} TE cell={sizing.Surface.TrailingEdgeCellSize:G17} TE radius={sizing.Surface.TrailingEdgeRadius:G17}");
Console.WriteLine($"Sizing first layer={sizing.WallSpacing.FirstLayerHeight:G17} wake stream={sizing.Wake.StreamwiseCellSize:G17} wake cross={sizing.Wake.CrossStreamCellSize:G17} wake half width={sizing.Wake.HalfWidth:G17}");
Console.WriteLine($"Planned wake stream={wake.StreamwiseCellSize:G17} wake cross={wake.CrossStreamCellSize:G17} wake half width={wake.HalfWidth:G17} trailing-edge thickness={wake.TrailingEdgeThickness:G17}");
var bodyGrid = buildBodyGrid.Invoke(null, [chain, sizing, collar, wake])!;
var buildWakeStripMesh = mesherType.GetMethod("BuildWakeStripMesh", BindingFlags.NonPublic | BindingFlags.Static)!;
var buildOuterCoreTransitionMesh = mesherType.GetMethod("BuildOuterCoreTransitionMesh", BindingFlags.NonPublic | BindingFlags.Static)!;
var buildOuterCoreBoundaryChains = mesherType.GetMethod("BuildOuterCoreBoundaryChains", BindingFlags.NonPublic | BindingFlags.Static)!;
var buildOuterCoreCells = mesherType.GetMethod("BuildOuterCoreCells", BindingFlags.NonPublic | BindingFlags.Static)!;
var ensureConformingBoundaryInterfaces = mesherType.GetMethod("EnsureConformingBoundaryInterfaces", BindingFlags.NonPublic | BindingFlags.Static)!;
var repairFluidOrthogonality = mesherType.GetMethod("RepairFluidOrthogonality", BindingFlags.NonPublic | BindingFlags.Static)!;
var assembleMesh = mesherType.GetMethod("AssembleMesh", BindingFlags.NonPublic | BindingFlags.Static)!;
var analyzeCellDefinition = mesherType.GetMethod("AnalyzeCellDefinition", BindingFlags.NonPublic | BindingFlags.Static)!;
var tryBuildMergedPolygonCell = mesherType.GetMethod("TryBuildMergedPolygonCell", BindingFlags.NonPublic | BindingFlags.Static)!;
var createOuterCorePolygon = mesherType.GetMethod("CreateOuterCorePolygon", BindingFlags.NonPublic | BindingFlags.Static)!;
var createSparseConformingOuterCoreSites = mesherType.GetMethod("CreateSparseConformingOuterCoreSites", BindingFlags.NonPublic | BindingFlags.Static)!;
var buildOpenCurveOffsetDirections = mesherType.GetMethod("BuildOpenCurveOffsetDirections", BindingFlags.NonPublic | BindingFlags.Static)!;
var createsValidPolygon = mesherType.GetMethod("CreatesValidPolygon", BindingFlags.NonPublic | BindingFlags.Static, [typeof(IReadOnlyList<SolverPoint>)])!;
var applyUniformDirection = mesherType.GetMethod("ApplyUniformDirection", BindingFlags.NonPublic | BindingFlags.Static)!;
var blendDirectionRange = mesherType.GetMethod("BlendDirectionRange", BindingFlags.NonPublic | BindingFlags.Static)!;
var computeSignedArea = mesherType.GetMethod("ComputeSignedArea", BindingFlags.NonPublic | BindingFlags.Static, [typeof(IReadOnlyList<SolverPoint>)])!;
var generateBodyFittedMesh = mesherType.GetMethod("Generate", BindingFlags.Instance | BindingFlags.Public)!;
var wakeMesh = buildWakeStripMesh.Invoke(null, [bodyGrid])!;
var farfieldDomain = new CustomFoilSolver.Meshing.Cartesian.FarfieldDomainBuilder().Build(surfaces, sizing, wakePlan);
var outerTransition = buildOuterCoreTransitionMesh.Invoke(null, [wakeMesh, sizing, farfieldDomain])!;
var bodyGridArray = Array.CreateInstance(bodyGrid.GetType(), 1);
bodyGridArray.SetValue(bodyGrid, 0);
var outerTransitionArray = Array.CreateInstance(outerTransition.GetType(), 1);
outerTransitionArray.SetValue(outerTransition, 0);
var corePolygon = (NetTopologySuite.Geometries.Polygon)createOuterCorePolygon.Invoke(null, [farfieldDomain, bodyGridArray, outerTransitionArray, sizing])!;
var sparseSites = ((IReadOnlyList<Coordinate>)createSparseConformingOuterCoreSites.Invoke(
    null,
    [farfieldDomain, outerTransitionArray, sizing, corePolygon, CancellationToken.None])!).ToArray();
var wakeHoleLoop = ((IReadOnlyList<SolverPoint>)wakeMesh.GetType().GetProperty("HoleLoop")!.GetValue(wakeMesh)!).ToArray();
var lowerWakeBoundaryStartIndex = (int)wakeMesh.GetType().GetProperty("LowerWakeBoundaryStartIndex")!.GetValue(wakeMesh)!;
var lowerWakeBoundaryCount = (int)wakeMesh.GetType().GetProperty("LowerWakeBoundaryCount")!.GetValue(wakeMesh)!;
var downstreamCapStartIndex = (int)wakeMesh.GetType().GetProperty("DownstreamCapStartIndex")!.GetValue(wakeMesh)!;
var downstreamCapCount = (int)wakeMesh.GetType().GetProperty("DownstreamCapCount")!.GetValue(wakeMesh)!;
var upperWakeBoundaryStartIndex = (int)wakeMesh.GetType().GetProperty("UpperWakeBoundaryStartIndex")!.GetValue(wakeMesh)!;
var upperWakeBoundaryCount = (int)wakeMesh.GetType().GetProperty("UpperWakeBoundaryCount")!.GetValue(wakeMesh)!;
var bodyBoundaryCount = lowerWakeBoundaryStartIndex;
var transitionOffset = Math.Max(
    sizing.Wake.CrossStreamCellSize * 4.0,
    Math.Max(
        sizing.WallTransition.TargetThickness * 1.5,
        sizing.Surface.BandThickness * 0.35));
var provisionalDirections = new SolverPoint[wakeHoleLoop.Length];
var provisionalBodyDirections = ((SolverPoint[])buildOpenCurveOffsetDirections.Invoke(null, [wakeHoleLoop.Take(bodyBoundaryCount).ToArray()])!);
Array.Copy(provisionalBodyDirections, provisionalDirections, provisionalBodyDirections.Length);
applyUniformDirection.Invoke(null, [provisionalDirections, lowerWakeBoundaryStartIndex, lowerWakeBoundaryCount, new SolverPoint(0.0, -1.0)]);
applyUniformDirection.Invoke(null, [provisionalDirections, downstreamCapStartIndex, downstreamCapCount, new SolverPoint(1.0, 0.0)]);
applyUniformDirection.Invoke(null, [provisionalDirections, upperWakeBoundaryStartIndex, upperWakeBoundaryCount, new SolverPoint(0.0, 1.0)]);
var shoulderBlendSpan = Math.Min(12, Math.Max(4, bodyBoundaryCount / 18));
blendDirectionRange.Invoke(null, [provisionalDirections, 0, shoulderBlendSpan, new SolverPoint(0.0, 1.0)]);
blendDirectionRange.Invoke(null, [provisionalDirections, bodyBoundaryCount - shoulderBlendSpan, shoulderBlendSpan, new SolverPoint(0.0, -1.0)]);
var provisionalTransitionOuterLoop = wakeHoleLoop
    .Select((point, index) => new SolverPoint(
        point.X + (provisionalDirections[index].X * transitionOffset),
        point.Y + (provisionalDirections[index].Y * transitionOffset)))
    .ToArray();
var provisionalValid = (bool)createsValidPolygon.Invoke(null, [provisionalTransitionOuterLoop])!;
var provisionalAreaSign = Math.Sign((double)computeSignedArea.Invoke(null, [provisionalTransitionOuterLoop])!);
var holeAreaSign = Math.Sign((double)computeSignedArea.Invoke(null, [wakeHoleLoop])!);
var outerLoop = ((IReadOnlyList<SolverPoint>)outerTransition.GetType().GetProperty("OuterLoop")!.GetValue(outerTransition)!).ToArray();
var downstreamClearance = farfieldDomain.MaxX - outerLoop.Max(point => point.X);
Console.WriteLine($"Outer-loop max X: {outerLoop.Max(point => point.X):G17}");
Console.WriteLine($"Farfield max X: {farfieldDomain.MaxX:G17}");
Console.WriteLine($"Downstream clearance: {downstreamClearance:G17}");
Console.WriteLine($"Wake-hole point count: {wakeHoleLoop.Length}");
Console.WriteLine($"Transition outer-loop point count: {outerLoop.Length}");
Console.WriteLine($"Sparse outer-core site count: {sparseSites.Length}");
Console.WriteLine($"Outer-core polygon shell point count: {corePolygon.ExteriorRing.Coordinates.Length - 1}");
Console.WriteLine($"Provisional transition offset={transitionOffset:G17} valid={provisionalValid} areaSign={provisionalAreaSign} holeSign={holeAreaSign}");
Console.WriteLine($"Provisional first/last body outer points: ({provisionalTransitionOuterLoop[0].X:G17}, {provisionalTransitionOuterLoop[0].Y:G17}) / ({provisionalTransitionOuterLoop[bodyBoundaryCount - 1].X:G17}, {provisionalTransitionOuterLoop[bodyBoundaryCount - 1].Y:G17})");
var ringsProperty = bodyGrid.GetType().GetProperty("Rings")!;
var rings = ((System.Collections.IEnumerable)ringsProperty.GetValue(bodyGrid)!).Cast<object>().ToArray();
var ring0 = ((IReadOnlyList<SolverPoint>)rings[0].GetType().GetProperty("Points")!.GetValue(rings[0])!).ToArray();
var ring1 = ((IReadOnlyList<SolverPoint>)rings[1].GetType().GetProperty("Points")!.GetValue(rings[1])!).ToArray();
var outerRing = rings[^1];
var outerRingClosure = ((IReadOnlyList<SolverPoint>)outerRing.GetType().GetProperty("ClosureColumn")!.GetValue(outerRing)!).ToArray();
var outerRingUpperWakePoint = (SolverPoint)outerRing.GetType().GetProperty("UpperWakePoint")!.GetValue(outerRing)!;
var outerRingLowerWakePoint = (SolverPoint)outerRing.GetType().GetProperty("LowerWakePoint")!.GetValue(outerRing)!;
var upperWakeShoulderIndex = (int)bodyGrid.GetType().GetProperty("UpperWakeShoulderIndex")!.GetValue(bodyGrid)!;
var lowerWakeShoulderIndex = (int)bodyGrid.GetType().GetProperty("LowerWakeShoulderIndex")!.GetValue(bodyGrid)!;
var surfaceSpans = ((System.Collections.IEnumerable)bodyGrid.GetType().GetProperty("SurfaceSpans")!.GetValue(bodyGrid)!)
    .Cast<object>()
    .Select(span => new
    {
        StartIndex = (int)span.GetType().GetProperty("StartIndex")!.GetValue(span)!,
        EndIndex = (int)span.GetType().GetProperty("EndIndex")!.GetValue(span)!,
    })
    .ToArray();
Console.WriteLine($"Body-fitted ring count: {rings.Length}");
Console.WriteLine($"Body-fitted ring0 point count: {ring0.Length}");
Console.WriteLine($"Body-fitted first-layer max displacement: {ring0.Zip(ring1).Max(pair => Math.Sqrt(Math.Pow(pair.Second.X - pair.First.X, 2) + Math.Pow(pair.Second.Y - pair.First.Y, 2))):G17}");
Console.WriteLine($"Wake shoulder indices: upper={upperWakeShoulderIndex}, lower={lowerWakeShoulderIndex}");
Console.WriteLine($"Outer ring upper wake point: ({outerRingUpperWakePoint.X:G17}, {outerRingUpperWakePoint.Y:G17})");
Console.WriteLine($"Outer ring lower wake point: ({outerRingLowerWakePoint.X:G17}, {outerRingLowerWakePoint.Y:G17})");
Console.WriteLine($"Outer ring closure top/bottom: ({outerRingClosure[0].X:G17}, {outerRingClosure[0].Y:G17}) -> ({outerRingClosure[^1].X:G17}, {outerRingClosure[^1].Y:G17})");
Console.WriteLine("Surface spans:");
foreach (var span in surfaceSpans.Take(24))
{
    Console.WriteLine($"  span {span.StartIndex}->{span.EndIndex}");
}
for (var index = 0; index < Math.Min(12, ring0.Length - 1); index++)
{
    Console.WriteLine($"  ring0 span {index}: length={DistanceToPoint(ring0[index], ring0[index + 1]):G17} start=({ring0[index].X:G17},{ring0[index].Y:G17}) end=({ring0[index + 1].X:G17},{ring0[index + 1].Y:G17})");
}
for (var index = Math.Max(0, ring0.Length - 12); index < ring0.Length - 1; index++)
{
    Console.WriteLine($"  ring0 tail span {index}: length={DistanceToPoint(ring0[index], ring0[index + 1]):G17} start=({ring0[index].X:G17},{ring0[index].Y:G17}) end=({ring0[index + 1].X:G17},{ring0[index + 1].Y:G17})");
}
var boundaryLayerCells = ((IReadOnlyList<object>)buildBoundaryLayerCells.Invoke(null, [bodyGrid])!).ToArray();
Console.WriteLine($"Raw body-layer cell count before agglomeration: {boundaryLayerCells.Length}");
foreach (var rawIndex in new[] { 236, 498 })
{
    if (rawIndex < 0 || rawIndex >= boundaryLayerCells.Length)
    {
        continue;
    }

    var rawCell = boundaryLayerCells[rawIndex];
    var rawPoints = ((IReadOnlyList<SolverPoint>)rawCell.GetType().GetProperty("Points")!.GetValue(rawCell)!).ToArray();
    Console.WriteLine($"Raw body-layer cell {rawIndex}:");
    foreach (var point in rawPoints)
    {
        Console.WriteLine($"  ({point.X:G17}, {point.Y:G17})");
    }
}

var createDiagnostics = typeof(SectionMesher).GetMethod("CreateDiagnostics", BindingFlags.NonPublic | BindingFlags.Static)!;
var createRefinementRecipe = typeof(SectionMesher).GetMethod("CreateRefinementRecipe", BindingFlags.NonPublic | BindingFlags.Static)!;
var diagnostics = (MeshGenerationDiagnostics)createDiagnostics.Invoke(null, [collarPlan, gapPlan])!;
var refinementRecipe = (MeshRefinementRecipe)createRefinementRecipe.Invoke(null, [wakePlan, gapPlan])!;
var recipe = new MeshRecipeMetadata(
    sizing.Recipe.Preset,
    sizing.Recipe.WallSpacing,
    sizing.Recipe.ReferenceChord,
    diagnostics.HasEvents,
    sizing.Recipe.OverrideSummary,
    refinementRecipe,
    MeshReferenceConventions.FromGeometryReference(
        geometryResult.Geometry.ReferenceMetadata ?? throw new InvalidOperationException("Missing reference metadata.")));
var qualityEvaluator = new CustomFoilSolver.Meshing.Diagnostics.MeshQualityEvaluator();
if (inspectStagesOnly)
{
    var stageTimer = System.Diagnostics.Stopwatch.StartNew();

    var boundaryLayerCellsObject = buildBoundaryLayerCells.Invoke(null, [bodyGrid])!;
    Console.WriteLine($"Stage boundary-layer cells: {stageTimer.ElapsedMilliseconds} ms count={GetEnumerableCount(boundaryLayerCellsObject)}");

    var wakeCellsObject = wakeMesh.GetType().GetProperty("Cells")!.GetValue(wakeMesh)!;
    Console.WriteLine($"Stage wake cells: {stageTimer.ElapsedMilliseconds} ms count={GetEnumerableCount(wakeCellsObject)}");

    var transitionCellsObject = outerTransition.GetType().GetProperty("Cells")!.GetValue(outerTransition)!;
    Console.WriteLine($"Stage transition cells: {stageTimer.ElapsedMilliseconds} ms count={GetEnumerableCount(transitionCellsObject)}");

    var outerCoreMode = Enum.Parse(outerCoreModeType, "ConstrainedAnnulus");
    var outerCoreCellsObject = buildOuterCoreCells.Invoke(
        null,
        [farfieldDomain, bodyGridArray, outerTransitionArray, sizing, outerCoreMode, CancellationToken.None])!;
    Console.WriteLine($"Stage outer-core cells: {stageTimer.ElapsedMilliseconds} ms count={GetEnumerableCount(outerCoreCellsObject)}");

    var transitionAndCoreCells = CreateRuntimeListFromCollections(transitionCellsObject, outerCoreCellsObject);
    Console.WriteLine($"Stage transition+core list: {stageTimer.ElapsedMilliseconds} ms count={GetEnumerableCount(transitionAndCoreCells)}");

    var repairedCellsObject = repairFluidOrthogonality.Invoke(null, [transitionAndCoreCells, sizing])!;
    Console.WriteLine($"Stage orthogonality repair: {stageTimer.ElapsedMilliseconds} ms count={GetEnumerableCount(repairedCellsObject)}");

    var boundaryChainsObject = buildOuterCoreBoundaryChains.Invoke(null, [farfieldDomain, outerTransitionArray, sizing])!;
    Console.WriteLine($"Stage boundary chains: {stageTimer.ElapsedMilliseconds} ms");

    var conformedCellsObject = ensureConformingBoundaryInterfaces.Invoke(null, [repairedCellsObject, boundaryChainsObject])!;
    Console.WriteLine($"Stage conforming split: {stageTimer.ElapsedMilliseconds} ms count={GetEnumerableCount(conformedCellsObject)}");

    var allCells = CreateRuntimeListFromCollections(boundaryLayerCellsObject, wakeCellsObject, conformedCellsObject);
    Console.WriteLine($"Stage aggregate all cells: {stageTimer.ElapsedMilliseconds} ms count={GetEnumerableCount(allCells)}");

    var assembledMesh = (SolverMesh)assembleMesh.Invoke(null, [bodyGridArray, allCells, farfieldDomain, recipe])!;
    Console.WriteLine($"Stage assemble mesh: {stageTimer.ElapsedMilliseconds} ms cells={assembledMesh.Cells.Count} faces={assembledMesh.Faces.Count}");

    var stageReport = qualityEvaluator.Evaluate(assembledMesh, recipe, diagnostics);
    Console.WriteLine($"Stage quality evaluate: {stageTimer.ElapsedMilliseconds} ms accepted={stageReport.Accepted} diagnostics={stageReport.Diagnostics.Events.Count}");
    return;
}
else if (inspectPrimaryOnly || inspectFallbackOnly)
{
    var outerCoreMode = inspectPrimaryOnly
        ? Enum.Parse(outerCoreModeType, "ConstrainedAnnulus")
        : Enum.Parse(outerCoreModeType, "ConformingCoverage");
    var explicitBodyFittedMesher = Activator.CreateInstance(mesherType)!;
    var explicitMesh = (SolverMesh)generateBodyFittedMesh.Invoke(
        explicitBodyFittedMesher,
        [surfaces, sizing, collarPlan, wakePlan, recipe, outerCoreMode, CancellationToken.None])!;
    var explicitReport = qualityEvaluator.Evaluate(explicitMesh, recipe, diagnostics);
    meshResult = new MeshGenerationResult(
        explicitReport.Accepted,
        explicitMesh,
        recipe,
        explicitReport.Diagnostics);
    Console.WriteLine($"Inspecting explicit body-fitted mode: {outerCoreMode}");
}
else if (inspectSitesOnly)
{
    return;
}

if (meshResult is null)
{
    return;
}

Console.WriteLine($"Accepted: {meshResult.Accepted}");
Console.WriteLine($"Cells: {meshResult.Mesh?.Cells.Count ?? 0}");
Console.WriteLine($"Faces: {meshResult.Mesh?.Faces.Count ?? 0}");
if (meshResult.Mesh is not null)
{
    Console.WriteLine("Boundary segments:");
    foreach (var boundary in meshResult.Mesh.Boundaries.OrderBy(boundary => boundary.BoundaryType).ThenBy(boundary => boundary.SegmentId, StringComparer.Ordinal))
    {
        Console.WriteLine($"  {boundary.BoundaryType} {boundary.SegmentId} faces={boundary.FaceIds.Count} body={boundary.BodyId}");
    }

    var untaggedBoundaryFaces = meshResult.Mesh.Faces
        .Where(face => face.RightCellId is null && string.IsNullOrWhiteSpace(face.BoundarySegmentId))
        .OrderByDescending(face => Math.Max(face.Start.X, face.End.X))
        .ThenByDescending(face => Math.Max(face.Start.Y, face.End.Y))
        .Take(16)
        .ToArray();
    Console.WriteLine($"Untagged right-null faces: {untaggedBoundaryFaces.Length}");
    foreach (var face in untaggedBoundaryFaces)
    {
        var midpointX = 0.5 * (face.Start.X + face.End.X);
        var midpointY = 0.5 * (face.Start.Y + face.End.Y);
        Console.WriteLine($"  face={face.Id} start=({face.Start.X:G17},{face.Start.Y:G17}) end=({face.End.X:G17},{face.End.Y:G17}) midpoint=({midpointX:G17},{midpointY:G17})");
    }
}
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
var unmatchedInteriorFaces = meshResult.Mesh.Faces
    .Where(face => face.RightCellId is null && string.IsNullOrWhiteSpace(face.BoundarySegmentId))
    .ToArray();
Console.WriteLine($"Unmatched interior faces: {unmatchedInteriorFaces.Length}");
foreach (var face in unmatchedInteriorFaces
    .OrderBy(face => Math.Abs(face.Start.X - 0.8) + Math.Abs(face.Start.Y + 0.03))
    .Take(12))
{
    Console.WriteLine($"  face={face.Id} {face.Start.X:G17},{face.Start.Y:G17} -> {face.End.X:G17},{face.End.Y:G17} left={face.LeftCellId}");
}

foreach (var face in unmatchedInteriorFaces.Take(6))
{
    var faceMidpoint = new SolverPoint(
        0.5 * (face.Start.X + face.End.X),
        0.5 * (face.Start.Y + face.End.Y));
    var faceLength = DistanceToPoint(face.Start, face.End);
    var nearest = meshResult.Mesh.Faces
        .Where(candidate => candidate.Id != face.Id)
        .Select(candidate =>
        {
            var candidateMidpoint = new SolverPoint(
                0.5 * (candidate.Start.X + candidate.End.X),
                0.5 * (candidate.Start.Y + candidate.End.Y));
            var forward = DistanceToPoint(face.Start, candidate.Start) + DistanceToPoint(face.End, candidate.End);
            var reverse = DistanceToPoint(face.Start, candidate.End) + DistanceToPoint(face.End, candidate.Start);
            return new
            {
                Face = candidate,
                MidpointDistance = DistanceToPoint(faceMidpoint, candidateMidpoint),
                EndpointDistance = Math.Min(forward, reverse),
                LengthDelta = Math.Abs(faceLength - DistanceToPoint(candidate.Start, candidate.End)),
            };
        })
        .OrderBy(candidate => candidate.EndpointDistance)
        .ThenBy(candidate => candidate.MidpointDistance)
        .Take(3)
        .ToArray();

    Console.WriteLine($"Nearest matches for open face {face.Id}:");
    foreach (var candidate in nearest)
    {
        Console.WriteLine(
            $"  face={candidate.Face.Id} endpointDelta={candidate.EndpointDistance:G17} midpointDelta={candidate.MidpointDistance:G17} lengthDelta={candidate.LengthDelta:G17} start=({candidate.Face.Start.X:G17},{candidate.Face.Start.Y:G17}) end=({candidate.Face.End.X:G17},{candidate.Face.End.Y:G17}) left={candidate.Face.LeftCellId} right={candidate.Face.RightCellId}");
    }
}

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

var candidateBoundaryFace = meshResult.Mesh.Faces
    .Where(face => face.RightCellId is null)
    .OrderBy(face => DistanceToPoint(face.Start, ring0[0]) + DistanceToPoint(face.End, ring0[0]))
    .FirstOrDefault();
if (candidateBoundaryFace is not null)
{
    var wallStartIndex = FindPointIndex(ring0, candidateBoundaryFace.Start);
    var wallEndIndex = FindPointIndex(ring0, candidateBoundaryFace.End);
    Console.WriteLine($"Nearest boundary face span indices: start={wallStartIndex}, end={wallEndIndex}");
    for (var offset = -2; offset <= 2; offset++)
    {
        var sampleIndex = Math.Clamp(wallStartIndex + offset, 0, ring0.Length - 1);
        Console.WriteLine($"  ring0[{sampleIndex}] = ({ring0[sampleIndex].X:G17}, {ring0[sampleIndex].Y:G17})");
        Console.WriteLine($"  ring1[{sampleIndex}] = ({ring1[sampleIndex].X:G17}, {ring1[sampleIndex].Y:G17})");
    }
}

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

var diagnosticTargetIds = new HashSet<int>(
    new[] { 130, 68, 2669, 928480, 928479, 13455, 933749, 17083, 17117, 16375, 17049, 15467, 15962, 16553, 2247771, 2251650, 11520, 11521, 11522, 11523, 11524, 11525 }
        .Concat(cellAnalyses.OrderBy(entry => entry.MinAngle).Take(5).Select(entry => entry.CellId))
        .Concat(cellAnalyses.OrderByDescending(entry => entry.AspectRatio).Take(5).Select(entry => entry.CellId))
        .Concat(unmatchedInteriorFaces.Take(12).Select(face => face.LeftCellId))
        .Concat(explicitCellIds));

foreach (var targetId in diagnosticTargetIds)
{
    var matchingCell = cellAnalyses.SingleOrDefault(entry => entry.CellId == targetId);
    if (matchingCell == default)
    {
        continue;
    }

    var cell = matchingCell;
    Console.WriteLine($"Cell {cell.CellId} detail:");
    Console.WriteLine($"  Type: {cell.CellType}");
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

foreach (var mergePair in explicitMergePairs)
{
    var leftMeshCell = meshResult.Mesh.Cells.SingleOrDefault(candidate => candidate.Id == mergePair.Left);
    var rightMeshCell = meshResult.Mesh.Cells.SingleOrDefault(candidate => candidate.Id == mergePair.Right);
    Console.WriteLine($"Merge {mergePair.Left},{mergePair.Right}:");
    if (leftMeshCell is null || rightMeshCell is null)
    {
        Console.WriteLine("  one or both cells not found");
        continue;
    }

    var leftDefinition = CreateDebugCellDefinition(meshResult.Mesh, leftMeshCell);
    var rightDefinition = CreateDebugCellDefinition(meshResult.Mesh, rightMeshCell);
    var mergedDefinition = tryBuildMergedPolygonCell.Invoke(null, [leftDefinition, rightDefinition]);
    if (mergedDefinition is null)
    {
        Console.WriteLine("  merged: null");
        continue;
    }

    var mergedAnalysis = analyzeCellDefinition.Invoke(null, [mergedDefinition])!;
    var minimumCornerAngle = (double)mergedAnalysis.GetType().GetProperty("MinimumCornerAngleDegrees")!.GetValue(mergedAnalysis)!;
    var aspectRatio = (double)mergedAnalysis.GetType().GetProperty("AspectRatio")!.GetValue(mergedAnalysis)!;
    var maximumEdgeLength = (double)mergedAnalysis.GetType().GetProperty("MaximumEdgeLength")!.GetValue(mergedAnalysis)!;
    var mergedPoints = ((IReadOnlyList<SolverPoint>)mergedDefinition.GetType().GetProperty("Points")!.GetValue(mergedDefinition)!).ToArray();
    Console.WriteLine($"  points={mergedPoints.Length} minAngle={minimumCornerAngle:G17} aspect={aspectRatio:G17} maxEdge={maximumEdgeLength:G17}");
    foreach (var point in mergedPoints)
    {
        Console.WriteLine($"  ({point.X:G17}, {point.Y:G17})");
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

static int FindPointIndex(IReadOnlyList<SolverPoint> points, SolverPoint target)
{
    return Enumerable.Range(0, points.Count)
        .OrderBy(index => Math.Sqrt(Math.Pow(points[index].X - target.X, 2) + Math.Pow(points[index].Y - target.Y, 2)))
        .First();
}

static double DistanceToPoint(SolverPoint left, SolverPoint right)
{
    return Math.Sqrt(Math.Pow(left.X - right.X, 2) + Math.Pow(left.Y - right.Y, 2));
}

static object CreateDebugCellDefinition(SolverMesh mesh, SolverCell meshCell)
{
    var mesherAssembly = typeof(SectionMesher).Assembly;
    var mesherType = mesherAssembly.GetType("CustomFoilSolver.Meshing.BodyFitted.BodyFittedHybridMesher", throwOnError: true)!;
    var cellDefinitionType = mesherType.GetNestedType("CellDefinition", BindingFlags.NonPublic)!;
    var boundaryDescriptorType = mesherType.GetNestedType("BoundaryDescriptor", BindingFlags.NonPublic)!;

    var facesById = mesh.Faces.ToDictionary(face => face.Id);
    var points = SolverCellGeometry.BuildOrderedPolygon(meshCell, facesById).ToArray();
    var boundaries = Array.CreateInstance(boundaryDescriptorType, points.Length);
    return Activator.CreateInstance(cellDefinitionType, [meshCell.CellType, points, boundaries])!;
}

static int GetEnumerableCount(object enumerableObject)
{
    return ((System.Collections.IEnumerable)enumerableObject).Cast<object>().Count();
}

static object CreateRuntimeListFromCollections(params object[] collectionObjects)
{
    var firstItem = collectionObjects
        .SelectMany(collectionObject => ((System.Collections.IEnumerable)collectionObject).Cast<object>())
        .FirstOrDefault()
        ?? throw new InvalidOperationException("Cannot infer runtime collection item type from empty collections.");
    var itemType = firstItem.GetType();
    var listType = typeof(List<>).MakeGenericType(itemType);
    var list = (System.Collections.IList)Activator.CreateInstance(listType)!;
    foreach (var collectionObject in collectionObjects)
    {
        foreach (var item in ((System.Collections.IEnumerable)collectionObject).Cast<object>())
        {
            list.Add(item);
        }
    }

    return list;
}

static string ResolveGeometryPath(string fixtureRoot, string geometryArg)
{
    if (Path.IsPathFullyQualified(geometryArg) && File.Exists(geometryArg))
    {
        return geometryArg;
    }

    var directFixturePath = Path.Combine(fixtureRoot, geometryArg);
    if (File.Exists(directFixturePath))
    {
        return directFixturePath;
    }

    var corpusPath = Path.Combine(fixtureRoot, "Geometry", "Corpus", "uiuc-validation", geometryArg);
    if (File.Exists(corpusPath))
    {
        return corpusPath;
    }

    return directFixturePath;
}
