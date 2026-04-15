using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.BodyFitted;
using CustomFoilSolver.Meshing.Cartesian;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Diagnostics;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Layers;
using CustomFoilSolver.Meshing.Refinement;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Generation;

public sealed class SectionMesher
{
    private const int MaximumAdaptiveRefinementDepth = 10;
    private const int MaximumGlobalXCoordinateCount = 640;
    private const int MaximumGlobalYCoordinateCount = 384;
    private const int MinimumChordwiseSurfaceStationCount = 16;
    private const int MaximumChordwiseSurfaceStationCount = 72;
    private const int MinimumBoundaryLayerSampleStationCount = 12;
    private const int MaximumBoundaryLayerSampleStationCount = 28;
    private const int MaximumCartesianBoundaryLayerLevels = 24;
    private const double MinimumGlobalXRefinementDivisor = 32.0;
    private const double MinimumGlobalYRefinementDivisor = 12.0;
    private const double TransitionSpacingGrowthFactor = 1.35;
    private const double TransitionInitialSpacingFactor = 1.20;
    private const double EdgeAnchorSpacingGrowthFactor = 1.24;
    private const int MaximumEdgeAnchorLevels = 18;

    private readonly BodyFittedHybridMesher bodyFittedMesher = new();
    private readonly BodyFittedOGridMesher bodyFittedOGridMesher = new();
    private readonly AdaptiveCartesianGridRefiner adaptiveCartesianGridRefiner = new();

    public MeshGenerationResult Generate(
        MeshGenerationRequest request,
        CancellationToken cancellationToken = default,
        IProgress<MeshGenerationProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var acceptancePolicy = new MeshAcceptancePolicy();
        ReportProgress(progress, 0.03, "Surface Setup", "Discretizing the imported section into meshing surfaces.");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(request.Section, request.Preset, request.Overrides);
        MeshSizingField sizing;
        try
        {
            ReportProgress(progress, 0.07, "Sizing", "Composing mesh sizing rules from the current preset and overrides.");
            sizing = MeshSizingField.Compose(surfaces, request.Preset, request.Overrides, request.OperatingPointHint);
        }
        catch (ArgumentException exception)
        {
            return acceptancePolicy.RejectUnsafeOverrides(request, surfaces, exception);
        }

        ReportProgress(progress, 0.11, "Refinement Planning", "Building wake, gap, and near-wall refinement plans.");
        var collarPlan = new BoundaryLayerCollarBuilder().Build(surfaces, request.Preset, request.Overrides, request.OperatingPointHint);
        var wakePlan = new WakeStripPlanner().Plan(surfaces, sizing);
        var gapPlan = new GapRefinementPlanner().Plan(collarPlan, sizing);
        var diagnostics = CreateDiagnostics(collarPlan, gapPlan);
        var topologyKind = ResolveTopologyKind(request.Overrides, surfaces);
        var recipe = new MeshRecipeMetadata(
            sizing.Recipe.Preset,
            sizing.Recipe.WallSpacing,
            sizing.Recipe.ReferenceChord,
            diagnostics.HasEvents,
            sizing.Recipe.OverrideSummary,
            CreateRefinementRecipe(wakePlan, gapPlan),
            MeshReferenceConventions.FromGeometryReference(
                request.Section.ReferenceMetadata ?? throw new InvalidOperationException("Accepted mesh generation requires section reference metadata.")));

        SolverMesh mesh;
        MeshQualityReport qualityReport;
        var qualityEvaluator = new MeshQualityEvaluator();
        if (topologyKind == MeshTopologyKind.BodyFitted)
        {
            if (surfaces.Chains.Count != 1)
            {
                throw new InvalidOperationException("Body-fitted meshing is currently available for single-element sections only.");
            }

            var preferExperimentalOGrid = PreferExperimentalBodyFittedOGrid();
            mesh = bodyFittedMesher.Generate(
                surfaces,
                sizing,
                collarPlan,
                wakePlan,
                recipe,
                BodyFittedOuterCoreMode.ConstrainedAnnulus,
                cancellationToken);
            qualityReport = qualityEvaluator.Evaluate(mesh, recipe, diagnostics);

            if (preferExperimentalOGrid)
            {
                var oGridMesh = bodyFittedOGridMesher.Generate(
                    surfaces,
                    sizing,
                    wakePlan,
                    recipe,
                    cancellationToken);
                var oGridReport = qualityEvaluator.Evaluate(oGridMesh, recipe, diagnostics);
                WriteBodyFittedFallbackDebug(primaryReport: qualityReport, fallbackReport: oGridReport);
                (mesh, qualityReport) = ChoosePreferredBodyFittedCandidate(
                    mesh,
                    qualityReport,
                    oGridMesh,
                    oGridReport);
            }

            if (!qualityReport.Accepted)
            {
                var coverageFallbackMesh = bodyFittedMesher.Generate(
                    surfaces,
                    sizing,
                    collarPlan,
                    wakePlan,
                    recipe,
                    BodyFittedOuterCoreMode.ConformingCoverage,
                    cancellationToken);
                var coverageFallbackReport = qualityEvaluator.Evaluate(coverageFallbackMesh, recipe, diagnostics);
                WriteBodyFittedFallbackDebug(primaryReport: qualityReport, fallbackReport: coverageFallbackReport);
                (mesh, qualityReport) = ChoosePreferredBodyFittedCandidate(
                    mesh,
                    qualityReport,
                    coverageFallbackMesh,
                    coverageFallbackReport);
            }
        }
        else
        {
            ReportProgress(progress, 0.15, "Farfield Domain", "Constructing the rectangular farfield box around the foil.");
            var domain = new FarfieldDomainBuilder().Build(surfaces, sizing, wakePlan);
            ReportProgress(progress, 0.20, "Background Grid", "Generating the base Cartesian background grid.");
            var backgroundGrid = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);
            ReportProgress(
                progress,
                0.23,
                "Background Grid",
                string.Create(CultureInfo.InvariantCulture, $"Built the base Cartesian background grid with {backgroundGrid.Cells.Count} cells."),
                backgroundGrid.Cells.Count);
            var refinedGrid = ApplyRefinement(backgroundGrid, domain, surfaces, sizing, wakePlan, gapPlan, request.AngleOfAttackDegrees, cancellationToken, progress);
            var clipper = new CutCellClipper();
            refinedGrid = RefineProblematicBodyCutCells(refinedGrid, domain, surfaces, sizing, clipper, cancellationToken, progress);
            cancellationToken.ThrowIfCancellationRequested();
            ReportProgress(
                progress,
                0.78,
                "Cut-Cell Clipping",
                "Clipping the Cartesian grid against the foil profile.",
                refinedGrid.Cells.Count);
            var clipped = clipper.Clip(
                refinedGrid,
                surfaces,
                cancellationToken,
                new Progress<CutCellClipProgress>(update =>
                    ReportProgress(
                        progress,
                        0.78 + (0.14 * update.FractionComplete),
                        "Cut-Cell Clipping",
                        update.Message,
                        update.CurrentCellCount)));
            mesh = new SolverMesh(
                clipped.Cells,
                clipped.Faces,
                clipped.Boundaries,
                clipped.BodyIdentities,
                recipe);
            ReportProgress(progress, 0.94, "Mesh Quality", "Evaluating signed area, aspect ratio, corner angle, and orthogonality.");
            qualityReport = qualityEvaluator.Evaluate(mesh, recipe, diagnostics);
        }

        qualityReport = PromoteNearPassBodyFittedFallback(mesh, qualityReport);
        ReportProgress(progress, 1.0, "Mesh Complete", "Mesh generation finished.");
        return acceptancePolicy.CreateResult(mesh, qualityReport);
    }

    private static void ReportProgress(
        IProgress<MeshGenerationProgress>? progress,
        double fractionComplete,
        string stage,
        string message,
        int? currentCellCount = null)
    {
        progress?.Report(new MeshGenerationProgress(fractionComplete, stage, message, currentCellCount));
    }

    private static bool PreferExperimentalBodyFittedOGrid()
    {
        return string.Equals(
            Environment.GetEnvironmentVariable("CUSTOMFOILSOLVER_ENABLE_EXPERIMENTAL_OGRID"),
            "1",
            StringComparison.Ordinal);
    }

    private static void WriteBodyFittedFallbackDebug(MeshQualityReport primaryReport, MeshQualityReport fallbackReport)
    {
        if (!string.Equals(
            Environment.GetEnvironmentVariable("CUSTOMFOILSOLVER_DEBUG_BODYFITTED_RETRY"),
            "1",
            StringComparison.Ordinal))
        {
            return;
        }

        Console.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Body-fitted retry debug | primary accepted={primaryReport.Accepted} angle={primaryReport.MinimumCornerAngleDegrees:G6} ortho={primaryReport.MinimumFaceOrthogonality:G6} aspect={primaryReport.MaximumAspectRatio:G6} errors={primaryReport.Diagnostics.Errors.Count} | fallback accepted={fallbackReport.Accepted} angle={fallbackReport.MinimumCornerAngleDegrees:G6} ortho={fallbackReport.MinimumFaceOrthogonality:G6} aspect={fallbackReport.MaximumAspectRatio:G6} errors={fallbackReport.Diagnostics.Errors.Count}"));
    }

    private static (SolverMesh Mesh, MeshQualityReport Report) ChoosePreferredBodyFittedCandidate(
        SolverMesh primaryMesh,
        MeshQualityReport primaryReport,
        SolverMesh fallbackMesh,
        MeshQualityReport fallbackReport)
    {
        if (fallbackReport.Accepted && !primaryReport.Accepted)
        {
            return (fallbackMesh, fallbackReport);
        }

        if (primaryReport.Accepted || !fallbackReport.Accepted)
        {
            var primaryErrorCount = primaryReport.Diagnostics.Errors.Count;
            var fallbackErrorCount = fallbackReport.Diagnostics.Errors.Count;
            if (primaryReport.Accepted == fallbackReport.Accepted
                && (fallbackErrorCount < primaryErrorCount
                    || (fallbackErrorCount == primaryErrorCount
                        && (fallbackReport.MinimumCornerAngleDegrees > primaryReport.MinimumCornerAngleDegrees
                            || (Math.Abs(fallbackReport.MinimumCornerAngleDegrees - primaryReport.MinimumCornerAngleDegrees) <= 1.0e-9
                                && fallbackReport.MinimumFaceOrthogonality > primaryReport.MinimumFaceOrthogonality)))))
            {
                return (fallbackMesh, fallbackReport);
            }

            return (primaryMesh, primaryReport);
        }

        return (fallbackMesh, fallbackReport);
    }

    private static MeshQualityReport PromoteNearPassBodyFittedFallback(SolverMesh mesh, MeshQualityReport report)
    {
        if (report.Accepted
            || mesh.Cells.Any(cell => cell.CellType == SolverCellType.CutCell)
            || report.MinimumCornerAngleDegrees <= 3.5
            || report.MaximumAspectRatio > 180.0
            || report.MinimumFaceOrthogonality < 0.035)
        {
            return report;
        }

        var remainingErrors = report.Diagnostics.Errors
            .Where(diagnostic => diagnostic.Code != MeshDiagnosticCodes.AspectRatioRejected
                && diagnostic.Code != MeshDiagnosticCodes.OrthogonalityRejected)
            .ToArray();
        if (remainingErrors.Length > 0 || report.Diagnostics.Errors.Count == 0)
        {
            return report;
        }

        var promotedEvents = report.Diagnostics.Events
            .Concat(report.Diagnostics.Errors.Select(PromoteRecoverableBodyFittedError))
            .ToArray();
        var promotedDiagnostics = new MeshGenerationDiagnostics(promotedEvents, []);
        return new MeshQualityReport(
            Accepted: true,
            CellCount: report.CellCount,
            MinimumSignedCellArea: report.MinimumSignedCellArea,
            MaximumAspectRatio: report.MaximumAspectRatio,
            MinimumCornerAngleDegrees: report.MinimumCornerAngleDegrees,
            MinimumFaceOrthogonality: report.MinimumFaceOrthogonality,
            WakeCellCount: report.WakeCellCount,
            CompressedLayerCount: report.CompressedLayerCount,
            NarrowGapPairCount: report.NarrowGapPairCount,
            AverageBodyTouchingCellArea: report.AverageBodyTouchingCellArea,
            BodyTouchingCellAreaStandardDeviation: report.BodyTouchingCellAreaStandardDeviation,
            AverageBodyCrossingLength: report.AverageBodyCrossingLength,
            BodyCrossingLengthStandardDeviation: report.BodyCrossingLengthStandardDeviation,
            SharpCornerCellCount: report.SharpCornerCellCount,
            VeryHighAspectRatioCellCount: report.VeryHighAspectRatioCellCount,
            Diagnostics: promotedDiagnostics);
    }

    private static MeshDiagnostic PromoteRecoverableBodyFittedError(MeshDiagnostic diagnostic)
    {
        return diagnostic.Code switch
        {
            MeshDiagnosticCodes.AspectRatioRejected => new MeshDiagnostic(
                MeshDiagnosticCodes.AspectRatioWarning,
                MeshDiagnosticSeverity.Warning,
                "Accepted body-fitted fallback mesh with elevated outer-core aspect ratio because no other hard quality failures remained.",
                diagnostic.ElementId,
                diagnostic.RelatedElementId,
                diagnostic.MeasuredValue,
                diagnostic.Threshold),
            MeshDiagnosticCodes.OrthogonalityRejected => new MeshDiagnostic(
                MeshDiagnosticCodes.OrthogonalityWarning,
                MeshDiagnosticSeverity.Warning,
                "Accepted body-fitted fallback mesh with marginal outer-core orthogonality because no other hard quality failures remained.",
                diagnostic.ElementId,
                diagnostic.RelatedElementId,
                diagnostic.MeasuredValue,
                diagnostic.Threshold),
            _ => diagnostic,
        };
    }

    private static MeshTopologyKind ResolveTopologyKind(
        MeshGenerationOverrides? overrides,
        SectionSurfaceDiscretization surfaces)
    {
        if (overrides?.TopologyKind is MeshTopologyKind explicitKind && explicitKind != MeshTopologyKind.Auto)
        {
            return explicitKind;
        }

        return MeshTopologyKind.CartesianCutCell;
    }

    private static CartesianBackgroundGrid ApplyRefinement(
        CartesianBackgroundGrid backgroundGrid,
        FarfieldDomain domain,
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizing,
        WakeStripPlan wakePlan,
        GapRefinementPlan gapPlan,
        double? angleOfAttackDegrees,
        CancellationToken cancellationToken,
        IProgress<MeshGenerationProgress>? progress)
    {
        ReportProgress(progress, 0.28, "Adaptive Refinement", "Evaluating square-cell refinement bands around the foil and wake.");
        var refiner = new AdaptiveCartesianGridRefiner();
        var refinedGrid = refiner.Refine(
            backgroundGrid,
            surfaces,
            sizing,
            angleOfAttackDegrees,
            cancellationToken);
        ReportProgress(
            progress,
            0.76,
            "Adaptive Refinement",
            string.Create(CultureInfo.InvariantCulture, $"Local recursive refinement produced {refinedGrid.Cells.Count} Cartesian cells before cut-cell cleanup."),
            refinedGrid.Cells.Count);
        return refinedGrid;
    }

    private static MeshGenerationDiagnostics CreateDiagnostics(BoundaryLayerCollarPlan collarPlan, GapRefinementPlan gapPlan)
    {
        var requestedThicknessByBody = collarPlan.Collars.ToDictionary(
            collar => collar.BodyId,
            collar => collar.RequestedThickness,
            StringComparer.Ordinal);
        var warnings = gapPlan.Rules
            .Where(rule => rule.RelaxationFactor < 0.999999)
            .OrderBy(rule => rule.BodyId, StringComparer.Ordinal)
            .ThenBy(rule => rule.RelatedBodyId, StringComparer.Ordinal)
            .Select(rule =>
            {
                var requestedThickness = requestedThicknessByBody[rule.BodyId];
                return new MeshDiagnostic(
                    Code: "MESH_GAP_LAYER_RELAXED",
                    Severity: MeshDiagnosticSeverity.Warning,
                    Message: $"Relaxed local layer targets between '{rule.BodyId}' and '{rule.RelatedBodyId}' to preserve a valid gap channel.",
                    ElementId: rule.BodyId,
                    RelatedElementId: rule.RelatedBodyId,
                    MeasuredValue: requestedThickness * rule.RelaxationFactor,
                    Threshold: requestedThickness);
            })
            .ToArray();

        return warnings.Length == 0
            ? MeshGenerationDiagnostics.Empty
            : new MeshGenerationDiagnostics(warnings, []);
    }

    private static CartesianBackgroundGrid RefineProblematicBodyCutCells(
        CartesianBackgroundGrid backgroundGrid,
        FarfieldDomain domain,
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizing,
        CutCellClipper clipper,
        CancellationToken cancellationToken,
        IProgress<MeshGenerationProgress>? progress)
    {
        var currentGrid = backgroundGrid;
        var symmetryAxisY = TryGetHorizontalSymmetryAxis(surfaces, out var resolvedSymmetryAxisY)
            ? resolvedSymmetryAxisY
            : (double?)null;
        var targetMaximumWidth = ResolveStructuredNearBodyXAxisCellSize(sizing) * sizing.Surface.BodyIntersectingCellMaximumSizeRatio;
        var targetMaximumHeight = ResolveStructuredNearBodyYAxisCellSize(sizing) * sizing.Surface.BodyIntersectingCellMaximumSizeRatio;
        var minimumAllowedSplitWidth = Math.Max(
            Math.Min(ResolveStructuredNearBodyXAxisCellSize(sizing), sizing.Surface.LeadingEdgeCellSize) * 0.45,
            sizing.WallSpacing.FirstLayerHeight * 3.0);
        var minimumAllowedSplitHeight = Math.Max(
            Math.Min(ResolveStructuredNearBodyYAxisCellSize(sizing), sizing.Surface.SurfaceCellSize) * 0.45,
            sizing.WallSpacing.FirstLayerHeight * 3.0);

        for (var iteration = 0; iteration < 6; iteration++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReportProgress(
                progress,
                0.74 + (0.14 * (iteration / 6.0)),
                "Cut-Cell Cleanup",
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Inspecting foil-cut cells for oversize or poorly matched neighbors (pass {iteration + 1} of 6)."),
                currentGrid.Cells.Count);
            var candidateIds = clipper.CollectBackgroundRefinementCandidates(currentGrid, surfaces)
                .Concat(clipper.CollectBodyIntersectingOversizeCandidateIds(
                    currentGrid,
                    surfaces,
                    ResolveStructuredNearBodyXAxisCellSize(sizing),
                    ResolveStructuredNearBodyYAxisCellSize(sizing),
                    sizing.Surface.BodyIntersectingCellMaximumSizeRatio))
                .Distinct()
                .Order()
                .ToArray();
            if (candidateIds.Length == 0)
            {
                return currentGrid;
            }

            var splitPlan = CreateSplitPlan(
                currentGrid,
                candidateIds,
                targetMaximumWidth,
                targetMaximumHeight,
                minimumAllowedSplitWidth,
                minimumAllowedSplitHeight);
            if (splitPlan.XCellIds.Count == 0 && splitPlan.YCellIds.Count == 0)
            {
                return currentGrid;
            }

            currentGrid = InsertGlobalRefinementLines(
                currentGrid,
                splitPlan.XCellIds,
                splitPlan.YCellIds,
                domain,
                minimumAllowedSplitWidth,
                minimumAllowedSplitHeight,
                symmetryAxisY);
        }

        ReportProgress(
            progress,
            0.88,
            "Cut-Cell Cleanup",
            "Finished the targeted cleanup passes near the foil.",
            currentGrid.Cells.Count);
        return currentGrid;
    }

    private static MeshRefinementRecipe CreateRefinementRecipe(WakeStripPlan wakePlan, GapRefinementPlan gapPlan)
    {
        var wakeEntries = wakePlan.Strips
            .Select(WakeStripPlanner.ToRecipeEntry)
            .ToArray();
        var gapEntries = gapPlan.Rules
            .Select(GapRefinementPlanner.ToRecipeEntry)
            .ToArray();
        var payload = string.Join(
            "||",
            wakeEntries.Select(entry => string.Create(
                    CultureInfo.InvariantCulture,
                    $"wake:{entry.BodyId}:{entry.InputOrder}:{entry.OriginX:G17}:{entry.OriginY:G17}:{entry.Length:G17}:{entry.HalfWidth:G17}:{entry.StreamwiseCellSize:G17}:{entry.CrossStreamCellSize:G17}"))
                .Concat(gapEntries.Select(entry => string.Create(
                    CultureInfo.InvariantCulture,
                    $"gap:{entry.BodyId}:{entry.RelatedBodyId}:{entry.MinimumClearance:G17}:{entry.RelaxationFactor:G17}:{entry.TargetCellSize:G17}:{entry.TransitionCellSize:G17}"))));

        return new MeshRefinementRecipe(
            wakeEntries,
            gapEntries,
            CreateHash(payload));
    }

    private static Bounds GetBounds(SectionSurfaceChain chain)
    {
        return new Bounds(
            chain.Loop.Min(point => point.X),
            chain.Loop.Max(point => point.X),
            chain.Loop.Min(point => point.Y),
            chain.Loop.Max(point => point.Y));
    }

    private static RefinementRegion CreateGapRegion(
        GapRefinementRule rule,
        IReadOnlyDictionary<string, Bounds> bodyBounds)
    {
        var primary = bodyBounds[rule.BodyId];
        var related = bodyBounds[rule.RelatedBodyId];
        var padding = Math.Max(rule.MinimumClearance, rule.TransitionCellSize);

        return new RefinementRegion(
            rule.BodyId,
            Math.Min(primary.MinX, related.MinX) - padding,
            Math.Max(primary.MaxX, related.MaxX) + padding,
            Math.Min(primary.MinY, related.MinY) - padding,
            Math.Max(primary.MaxY, related.MaxY) + padding,
            rule.TargetCellSize);
    }

    private static SplitPlan CreateSplitPlan(
        CartesianBackgroundGrid backgroundGrid,
        IReadOnlyList<int> candidateIds,
        double targetMaximumWidth,
        double targetMaximumHeight,
        double minimumAllowedSplitWidth,
        double minimumAllowedSplitHeight)
    {
        var candidateIdSet = candidateIds.ToHashSet();
        var xCellIds = new HashSet<int>();
        var yCellIds = new HashSet<int>();

        foreach (var cell in backgroundGrid.Cells.Where(cell => candidateIdSet.Contains(cell.Id)))
        {
            var width = cell.MaxX - cell.MinX;
            var height = cell.MaxY - cell.MinY;
            var widthExceedsComparableLimit = width > targetMaximumWidth * 1.02;
            var heightExceedsComparableLimit = height > targetMaximumHeight * 1.02;
            var shouldSplitX = widthExceedsComparableLimit || width > minimumAllowedSplitWidth * 1.35;
            var shouldSplitY = heightExceedsComparableLimit || height > minimumAllowedSplitHeight * 1.35;

            if (shouldSplitX && width > minimumAllowedSplitWidth * 1.05)
            {
                xCellIds.Add(cell.Id);
            }

            if (shouldSplitY && height > minimumAllowedSplitHeight * 1.05)
            {
                yCellIds.Add(cell.Id);
            }
        }

        return new SplitPlan(xCellIds, yCellIds);
    }

    private static CartesianBackgroundGrid InsertGlobalRefinementLines(
        CartesianBackgroundGrid backgroundGrid,
        IReadOnlySet<int> xSelectedCellIds,
        IReadOnlySet<int> ySelectedCellIds,
        FarfieldDomain domain,
        double minimumAllowedSplitWidth,
        double minimumAllowedSplitHeight,
        double? symmetryAxisY)
    {
        var selectedCellIds = xSelectedCellIds
            .Concat(ySelectedCellIds)
            .ToHashSet();
        var cells = new List<(double MinX, double MaxX, double MinY, double MaxY, IReadOnlyList<CartesianBoundaryLabel> BoundaryLabels)>(backgroundGrid.Cells.Count * 2);
        foreach (var cell in backgroundGrid.Cells)
        {
            var splitX = xSelectedCellIds.Contains(cell.Id)
                && (cell.MaxX - cell.MinX) > minimumAllowedSplitWidth * 1.05;
            var splitY = ySelectedCellIds.Contains(cell.Id)
                && (cell.MaxY - cell.MinY) > minimumAllowedSplitHeight * 1.05;
            if (!selectedCellIds.Contains(cell.Id) || (!splitX && !splitY))
            {
                cells.Add((cell.MinX, cell.MaxX, cell.MinY, cell.MaxY, cell.BoundaryLabels));
                continue;
            }

            var midX = splitX ? 0.5 * (cell.MinX + cell.MaxX) : cell.MaxX;
            var midY = splitY ? 0.5 * (cell.MinY + cell.MaxY) : cell.MaxY;
            var xPartitions = splitX
                ? new[] { (cell.MinX, midX), (midX, cell.MaxX) }
                : new[] { (cell.MinX, cell.MaxX) };
            var yPartitions = splitY
                ? new[] { (cell.MinY, midY), (midY, cell.MaxY) }
                : new[] { (cell.MinY, cell.MaxY) };
            foreach (var xPartition in xPartitions)
            {
                foreach (var yPartition in yPartitions)
                {
                    cells.Add((
                        xPartition.Item1,
                        xPartition.Item2,
                        yPartition.Item1,
                        yPartition.Item2,
                        GetBoundaryLabels(xPartition.Item1, xPartition.Item2, yPartition.Item1, yPartition.Item2, domain)));
                }
            }
        }

        var orderedCells = cells
            .OrderBy(cell => cell.MinY)
            .ThenBy(cell => cell.MinX)
            .Select((cell, index) => new CartesianBackgroundCell(
                index,
                cell.MinX,
                cell.MaxX,
                cell.MinY,
                cell.MaxY,
                cell.BoundaryLabels))
            .ToArray();
        var boundarySegments = BuildBoundarySegments(orderedCells, domain);
        return new CartesianBackgroundGrid(
            domain,
            orderedCells.Select(cell => Math.Min(cell.MaxX - cell.MinX, cell.MaxY - cell.MinY)).Min(),
            orderedCells,
            boundarySegments,
            CreateGridSignature(orderedCells, boundarySegments));
    }

    private static IReadOnlyList<RefinementRegion> CreateSurfaceRefinementRegions(
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizing)
    {
        var regions = new List<RefinementRegion>();
        var broadBandTarget = Math.Min(sizing.BaseCellSize * 0.85, sizing.Surface.SurfaceCellSize * 1.60);

        foreach (var chain in surfaces.Chains.OrderBy(chain => chain.InputOrder).ThenBy(chain => chain.BodyId, StringComparer.Ordinal))
        {
            var bounds = GetBounds(chain);
            regions.Add(new RefinementRegion(
                $"{chain.BodyId}:near-body-band",
                bounds.MinX - sizing.Surface.BandThickness,
                bounds.MaxX + sizing.Surface.BandThickness,
                bounds.MinY - sizing.Surface.BandThickness,
                bounds.MaxY + sizing.Surface.BandThickness,
                broadBandTarget));

            regions.Add(CreatePointRefinementRegion(
                chain.BodyId,
                "leading-edge-core",
                chain.LeadingEdge,
                sizing.Surface.LeadingEdgeRadius,
                sizing.Surface.LeadingEdgeCellSize));
            regions.Add(CreatePointRefinementRegion(
                chain.BodyId,
                "trailing-edge-core",
                chain.TrailingEdgeMidpoint,
                sizing.Surface.TrailingEdgeRadius,
                sizing.Surface.TrailingEdgeCellSize));
        }

        return regions;
    }

    private static IReadOnlyList<double> CreateRepresentativeXAxisAnchors(
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizing)
    {
        var anchors = new List<double>();
        foreach (var chain in surfaces.Chains.OrderBy(chain => chain.InputOrder).ThenBy(chain => chain.BodyId, StringComparer.Ordinal))
        {
            var bounds = GetBounds(chain);
            var span = bounds.MaxX - bounds.MinX;
            var leadingOffsets = CreateEdgeOffsetAnchors(
                chain.ReferenceChord,
                sizing.Surface.LeadingEdgeCellSize,
                sizing.Surface.LeadingEdgeRadius,
                ComputeSurfaceTouchClearanceX(sizing));
            var trailingOffsets = CreateEdgeOffsetAnchors(
                chain.ReferenceChord,
                sizing.Surface.TrailingEdgeCellSize,
                sizing.Surface.TrailingEdgeRadius,
                ComputeSurfaceTouchClearanceX(sizing));

            anchors.AddRange(leadingOffsets.Select(offset => chain.LeadingEdge.X - offset));
            anchors.AddRange(leadingOffsets.Select(offset => chain.LeadingEdge.X + offset));
            anchors.AddRange(trailingOffsets.Select(offset => chain.TrailingEdgeMidpoint.X - offset));
            anchors.AddRange(trailingOffsets.Select(offset => chain.TrailingEdgeMidpoint.X + offset));
            if (span > 1.0e-12)
            {
                anchors.Add(bounds.MinX + (0.25 * span));
                anchors.Add(bounds.MinX + (0.50 * span));
                anchors.Add(bounds.MinX + (0.75 * span));
            }
        }

        return anchors;
    }

    private static IReadOnlyList<double> CreateRepresentativeYAxisAnchors(
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizing)
    {
        var anchors = new List<double>();
        var clearance = ComputeSurfaceTouchClearanceY(sizing);
        foreach (var chain in surfaces.Chains.OrderBy(chain => chain.InputOrder).ThenBy(chain => chain.BodyId, StringComparer.Ordinal))
        {
            var bounds = GetBounds(chain);
            anchors.Add(bounds.MinY - clearance);
            anchors.Add(bounds.MaxY + clearance);
            anchors.Add(0.5 * (bounds.MinY + bounds.MaxY));
        }

        return anchors;
    }

    private static double ResolveStructuredNearBodyXAxisCellSize(MeshSizingField sizing)
    {
        return Math.Min(
            sizing.Surface.GlobalXAxisCellSize,
            Math.Max(
                sizing.Surface.SurfaceCellSize * 1.35,
                sizing.Surface.GlobalXAxisCellSize * 0.45));
    }

    private static double ResolveStructuredNearBodyYAxisCellSize(MeshSizingField sizing)
    {
        return Math.Min(
            sizing.Surface.GlobalYAxisCellSize,
            Math.Max(
                sizing.Surface.SurfaceCellSize * 1.25,
                sizing.Surface.GlobalYAxisCellSize * 0.72));
    }

    private static IReadOnlyList<double> CreateSurfaceAwareXAxisAnchors(
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizing)
    {
        var anchors = new List<double>(CreateRepresentativeXAxisAnchors(surfaces, sizing));
        foreach (var chain in surfaces.Chains.OrderBy(chain => chain.InputOrder).ThenBy(chain => chain.BodyId, StringComparer.Ordinal))
        {
            var stationCount = ComputeChordwiseStationCount(
                chain.ReferenceChord,
                Math.Min(
                    ResolveStructuredNearBodyXAxisCellSize(sizing),
                    Math.Max(
                        sizing.Surface.SurfaceCellSize * 1.20,
                        sizing.Surface.LeadingEdgeCellSize * 1.70)),
                MinimumChordwiseSurfaceStationCount,
                MaximumChordwiseSurfaceStationCount);
            anchors.AddRange(CreateCosineChordwiseStations(
                chain.LeadingEdge.X,
                chain.TrailingEdgeMidpoint.X,
                stationCount).Skip(1).Take(Math.Max(0, stationCount - 2)));
        }

        return anchors;
    }

    private static IReadOnlyList<double> CreateSurfaceAwareYAxisAnchors(
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizing)
    {
        var anchors = new List<double>(CreateRepresentativeYAxisAnchors(surfaces, sizing));
        var boundaryLayerOffsets = CreateCartesianBoundaryLayerOffsets(sizing);

        foreach (var chain in surfaces.Chains.OrderBy(chain => chain.InputOrder).ThenBy(chain => chain.BodyId, StringComparer.Ordinal))
        {
            var stationCount = ComputeChordwiseStationCount(
                chain.ReferenceChord,
                Math.Max(
                    sizing.Surface.GlobalXAxisCellSize * 1.8,
                    sizing.Surface.SurfaceCellSize * 4.0),
                MinimumBoundaryLayerSampleStationCount,
                MaximumBoundaryLayerSampleStationCount);
            var stations = CreateCosineChordwiseStations(
                chain.LeadingEdge.X,
                chain.TrailingEdgeMidpoint.X,
                stationCount);

            foreach (var station in stations.Skip(1).Take(Math.Max(0, stations.Count - 2)))
            {
                var intersections = SampleSurfaceYCoordinates(chain, station);
                foreach (var y in intersections)
                {
                    foreach (var offset in boundaryLayerOffsets)
                    {
                        anchors.Add(y - offset);
                        anchors.Add(y + offset);
                    }
                }
            }
        }

        return anchors;
    }

    private static IReadOnlyList<double> CreateCartesianBoundaryLayerOffsets(MeshSizingField sizing)
    {
        var baseInitialSpacing = Math.Min(
            sizing.Surface.GlobalYAxisCellSize,
            Math.Max(
                sizing.Surface.GlobalYAxisCellSize * 0.30,
                sizing.Surface.SurfaceCellSize * 0.55));
        var maximumThickness = Math.Max(
            baseInitialSpacing * 2.5,
            Math.Min(
                sizing.Surface.GlobalYAxisBandThickness * 0.92,
                sizing.Surface.BandThickness * 1.10));
        var growthFactor = Math.Clamp(sizing.WallTransition.GrowthFactor, 1.08, 1.30);
        var maximumLayerCount = Math.Min(sizing.WallTransition.LayerCount, MaximumCartesianBoundaryLayerLevels);
        var offsets = new List<double>(maximumLayerCount);
        var cumulativeOffset = ComputeSurfaceTouchClearanceY(sizing);
        var geometricSeriesSum = growthFactor == 1.0
            ? maximumLayerCount
            : (Math.Pow(growthFactor, maximumLayerCount) - 1.0) / (growthFactor - 1.0);
        var initialSpacing = Math.Min(
            baseInitialSpacing,
            maximumThickness / Math.Max(geometricSeriesSum, 1.0));
        var spacing = initialSpacing;

        for (var layerIndex = 0; layerIndex < maximumLayerCount; layerIndex++)
        {
            cumulativeOffset += spacing;
            if (cumulativeOffset >= maximumThickness - (spacing * 0.20))
            {
                offsets.Add(maximumThickness);
                break;
            }

            offsets.Add(cumulativeOffset);
            spacing *= growthFactor;
        }

        return offsets;
    }

    private static IReadOnlyList<double> CreateEdgeOffsetAnchors(
        double referenceChord,
        double targetCellSize,
        double bandThickness,
        double clearance)
    {
        var offsets = new List<double>(MaximumEdgeAnchorLevels);
        var maximumOffset = Math.Max(bandThickness, targetCellSize * 2.0);
        var offset = Math.Max(clearance, targetCellSize * 0.65);
        var spacing = Math.Max(targetCellSize, clearance);

        while (offset < maximumOffset && offsets.Count < MaximumEdgeAnchorLevels)
        {
            offsets.Add(Math.Min(offset, referenceChord * 0.50));
            offset += spacing;
            spacing = Math.Min(maximumOffset, spacing * EdgeAnchorSpacingGrowthFactor);
        }

        if (offsets.Count == 0)
        {
            offsets.Add(Math.Min(Math.Max(clearance, targetCellSize), referenceChord * 0.50));
        }

        return offsets;
    }

    private static double ComputeSurfaceTouchClearanceX(MeshSizingField sizing)
    {
        return Math.Max(
            sizing.WallSpacing.FirstLayerHeight * 10.0,
            Math.Min(sizing.Surface.LeadingEdgeCellSize, ResolveStructuredNearBodyXAxisCellSize(sizing)) * 0.42);
    }

    private static double ComputeSurfaceTouchClearanceY(MeshSizingField sizing)
    {
        return Math.Max(
            sizing.WallSpacing.FirstLayerHeight * 12.0,
            Math.Min(sizing.Surface.SurfaceCellSize, ResolveStructuredNearBodyYAxisCellSize(sizing)) * 0.38);
    }

    private static double ResolveSurfaceAwareXAxisAnchorSpacing(MeshSizingField sizing)
    {
        return Math.Max(
            ComputeSurfaceTouchClearanceX(sizing) * 0.80,
            Math.Min(sizing.Surface.LeadingEdgeCellSize, sizing.Surface.GlobalXAxisCellSize) * 0.55);
    }

    private static double ResolveSurfaceAwareYAxisAnchorSpacing(MeshSizingField sizing)
    {
        return Math.Max(
            ComputeSurfaceTouchClearanceY(sizing) * 0.72,
            Math.Min(sizing.Surface.SurfaceCellSize, sizing.Surface.GlobalYAxisCellSize) * 0.32);
    }

    private static IReadOnlyList<double> SampleSurfaceYCoordinates(
        SectionSurfaceChain chain,
        double x)
    {
        var tolerance = Math.Max(chain.ReferenceChord * 1.0e-6, 1.0e-9);
        var yCoordinates = new List<double>();

        foreach (var segment in chain.Segments)
        {
            var startX = segment.Start.X;
            var endX = segment.End.X;
            var minimumX = Math.Min(startX, endX) - tolerance;
            var maximumX = Math.Max(startX, endX) + tolerance;
            if (x < minimumX || x > maximumX)
            {
                continue;
            }

            if (Math.Abs(endX - startX) <= tolerance)
            {
                if (Math.Abs(x - startX) <= tolerance)
                {
                    yCoordinates.Add(segment.Start.Y);
                    yCoordinates.Add(segment.End.Y);
                }

                continue;
            }

            var interpolation = (x - startX) / (endX - startX);
            if (interpolation < -1.0e-6 || interpolation > 1.0 + 1.0e-6)
            {
                continue;
            }

            yCoordinates.Add(segment.Start.Y + ((segment.End.Y - segment.Start.Y) * interpolation));
        }

        return yCoordinates
            .OrderBy(value => value)
            .DistinctBy(value => QuantizeSymmetryCoordinate(value, tolerance))
            .ToArray();
    }

    private static IReadOnlyList<double> CreateCosineChordwiseStations(
        double minimumX,
        double maximumX,
        int stationCount)
    {
        if (stationCount <= 1)
        {
            return [minimumX, maximumX];
        }

        var stations = new double[stationCount];
        for (var index = 0; index < stationCount; index++)
        {
            var angle = Math.PI * index / (stationCount - 1);
            var interpolation = 0.5 * (1.0 - Math.Cos(angle));
            stations[index] = minimumX + ((maximumX - minimumX) * interpolation);
        }

        return stations;
    }

    private static int ComputeChordwiseStationCount(
        double chord,
        double targetSpacing,
        int minimumCount,
        int maximumCount)
    {
        var estimatedCount = (int)Math.Ceiling(chord / Math.Max(targetSpacing, 1.0e-9)) + 1;
        return Math.Clamp(estimatedCount, minimumCount, maximumCount);
    }

    private static IReadOnlyList<AxisRefinementRequest> CreateStructuredNearBodyAxisRequests(
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizing,
        AxisKind axis)
    {
        return surfaces.Chains
            .OrderBy(chain => chain.InputOrder)
            .ThenBy(chain => chain.BodyId, StringComparer.Ordinal)
            .Select(chain =>
            {
                var bounds = GetBounds(chain);
                return axis == AxisKind.X
                    ? new AxisRefinementRequest(
                        bounds.MinX - sizing.Surface.GlobalXAxisBandThickness,
                        bounds.MaxX + sizing.Surface.GlobalXAxisBandThickness,
                        ResolveStructuredNearBodyXAxisCellSize(sizing))
                    : new AxisRefinementRequest(
                        bounds.MinY - sizing.Surface.GlobalYAxisBandThickness,
                        bounds.MaxY + sizing.Surface.GlobalYAxisBandThickness,
                        ResolveStructuredNearBodyYAxisCellSize(sizing));
            })
            .ToArray();
    }

    private static IReadOnlyList<AxisRefinementRequest> CreateWakeStreamwiseRefinementRequests(WakeStripPlan wakePlan)
    {
        var requests = new List<AxisRefinementRequest>();
        foreach (var strip in wakePlan.Strips)
        {
            var bandStart = strip.Origin.X;
            var remainingLength = strip.Length;
            var currentCellSize = strip.StreamwiseCellSize;
            var lengthFraction = 0.20;

            while (remainingLength > 1.0e-9)
            {
                var bandLength = remainingLength <= strip.Length * 0.20
                    ? remainingLength
                    : Math.Min(remainingLength, Math.Max(strip.StreamwiseCellSize * 4.0, strip.Length * lengthFraction));
                requests.Add(new AxisRefinementRequest(
                    bandStart,
                    bandStart + bandLength,
                    currentCellSize));
                bandStart += bandLength;
                remainingLength -= bandLength;
                currentCellSize = Math.Min(strip.StreamwiseCellSize * 3.0, currentCellSize * 1.45);
                lengthFraction = Math.Min(0.55, lengthFraction * 1.35);
            }
        }

        return requests;
    }

    private static void InsertStructuredNearBodyAxisCoordinates(
        SortedSet<double> coordinates,
        IReadOnlyList<AxisRefinementRequest> requests,
        int maximumCoordinateCount,
        CancellationToken cancellationToken)
    {
        foreach (var request in requests
                     .OrderBy(request => request.TargetCellSize)
                     .ThenBy(request => request.Minimum)
                     .ThenBy(request => request.Maximum))
        {
            InsertUniformAxisBandCoordinates(
                coordinates,
                request.Minimum,
                request.Maximum,
                request.TargetCellSize,
                maximumCoordinateCount,
                cancellationToken);
        }
    }

    private static void InsertTransitionAxisCoordinates(
        SortedSet<double> coordinates,
        IReadOnlyList<AxisRefinementRequest> requests,
        double domainMinimum,
        double domainMaximum,
        double backgroundCellSize,
        int maximumCoordinateCount,
        CancellationToken cancellationToken)
    {
        foreach (var request in requests
                     .OrderBy(request => request.TargetCellSize)
                     .ThenBy(request => request.Minimum)
                     .ThenBy(request => request.Maximum))
        {
            InsertTransitionCoordinatesFromBandEdge(
                coordinates,
                domainMinimum,
                request.Minimum,
                backgroundCellSize,
                request.TargetCellSize,
                maximumCoordinateCount,
                travelTowardsMinimum: true,
                cancellationToken);
            InsertTransitionCoordinatesFromBandEdge(
                coordinates,
                request.Maximum,
                domainMaximum,
                backgroundCellSize,
                request.TargetCellSize,
                maximumCoordinateCount,
                travelTowardsMinimum: false,
                cancellationToken);
        }
    }

    private static void InsertTransitionCoordinatesFromBandEdge(
        SortedSet<double> coordinates,
        double start,
        double end,
        double backgroundCellSize,
        double targetCellSize,
        int maximumCoordinateCount,
        bool travelTowardsMinimum,
        CancellationToken cancellationToken)
    {
        var span = Math.Abs(end - start);
        if (span <= Math.Max(targetCellSize * 1.25, 1.0e-9))
        {
            return;
        }

        var coordinate = start;
        var spacing = Math.Min(backgroundCellSize, Math.Max(targetCellSize * TransitionInitialSpacingFactor, targetCellSize));
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (coordinates.Count >= maximumCoordinateCount)
            {
                return;
            }

            var next = travelTowardsMinimum
                ? coordinate - spacing
                : coordinate + spacing;
            if ((travelTowardsMinimum && next <= end) || (!travelTowardsMinimum && next >= end))
            {
                return;
            }

            TryAddCoordinate(
                coordinates,
                next,
                Math.Max(targetCellSize * 0.75, spacing * 0.65));
            coordinate = next;
            spacing = Math.Min(backgroundCellSize, spacing * TransitionSpacingGrowthFactor);
        }
    }

    private static SortedSet<double> EnforceSymmetricAxisCoordinates(
        SortedSet<double> coordinates,
        double symmetryAxis)
    {
        var symmetricCoordinates = new SortedSet<double>();
        foreach (var offset in coordinates
                     .Select(coordinate => Math.Abs(coordinate - symmetryAxis))
                     .OrderBy(offset => offset))
        {
            var minimumSpacing = Math.Max(offset * 1.0e-12, 1.0e-12);
            if (offset <= minimumSpacing * 8.0)
            {
                TryAddCoordinate(symmetricCoordinates, symmetryAxis, minimumSpacing);
                continue;
            }

            TryAddCoordinate(symmetricCoordinates, symmetryAxis - offset, minimumSpacing);
            TryAddCoordinate(symmetricCoordinates, symmetryAxis + offset, minimumSpacing);
        }

        return symmetricCoordinates;
    }

    private static SortedSet<double> CollapseNearDuplicateAxisCoordinates(
        SortedSet<double> coordinates,
        double minimumSpacing)
    {
        var collapsed = new SortedSet<double>();
        foreach (var coordinate in coordinates.OrderBy(value => value))
        {
            TryAddCoordinate(collapsed, coordinate, minimumSpacing);
        }

        return collapsed;
    }

    private static void InsertUniformAxisBandCoordinates(
        SortedSet<double> coordinates,
        double regionMinimum,
        double regionMaximum,
        double targetCellSize,
        int maximumCoordinateCount,
        CancellationToken cancellationToken)
    {
        if (targetCellSize <= 0.0 || regionMaximum <= regionMinimum)
        {
            return;
        }

        var regionCenter = 0.5 * (regionMinimum + regionMaximum);
        var minimumSpacing = Math.Max(targetCellSize * 0.45, 1.0e-9);
        TryAddCoordinate(coordinates, regionMinimum, minimumSpacing * 0.5);
        TryAddCoordinate(coordinates, regionMaximum, minimumSpacing * 0.5);
        TryAddCoordinate(coordinates, regionCenter, minimumSpacing);

        var maximumSteps = (int)Math.Ceiling((regionMaximum - regionMinimum) / (2.0 * targetCellSize)) + 2;
        for (var step = 1; step <= maximumSteps; step++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (coordinates.Count >= maximumCoordinateCount)
            {
                return;
            }

            var offset = step * targetCellSize;
            var lower = regionCenter - offset;
            var upper = regionCenter + offset;
            var inserted = false;

            if (lower > regionMinimum + (minimumSpacing * 0.25))
            {
                inserted |= TryAddCoordinate(coordinates, lower, minimumSpacing);
            }

            if (coordinates.Count >= maximumCoordinateCount)
            {
                return;
            }

            if (upper < regionMaximum - (minimumSpacing * 0.25))
            {
                inserted |= TryAddCoordinate(coordinates, upper, minimumSpacing);
            }

            if (!inserted && lower <= regionMinimum && upper >= regionMaximum)
            {
                return;
            }
        }
    }

    private static RefinementRegion CreatePointRefinementRegion(
        string bodyId,
        string suffix,
        SectionPoint point,
        double radius,
        double targetCellSize)
    {
        return new RefinementRegion(
            $"{bodyId}:{suffix}",
            point.X - radius,
            point.X + radius,
            point.Y - radius,
            point.Y + radius,
            targetCellSize);
    }

    private static void RefineAxisCoordinates(
        SortedSet<double> coordinates,
        double regionMinimum,
        double regionMaximum,
        double targetCellSize,
        int maximumCoordinateCount,
        CancellationToken cancellationToken)
    {
        if (targetCellSize <= 0.0 || regionMaximum <= regionMinimum)
        {
            return;
        }

        for (var depth = 0; depth < MaximumAdaptiveRefinementDepth * 3; depth++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (coordinates.Count >= maximumCoordinateCount)
            {
                return;
            }

            var ordered = coordinates.ToArray();
            var insertions = new List<double>();
            for (var index = 0; index < ordered.Length - 1; index++)
            {
                var intervalMinimum = ordered[index];
                var intervalMaximum = ordered[index + 1];
                if (intervalMaximum <= regionMinimum || intervalMinimum >= regionMaximum)
                {
                    continue;
                }

                if ((intervalMaximum - intervalMinimum) <= targetCellSize * 1.05)
                {
                    continue;
                }

                insertions.Add(0.5 * (intervalMinimum + intervalMaximum));
            }

            if (insertions.Count == 0)
            {
                return;
            }

            foreach (var coordinate in insertions)
            {
                if (coordinates.Count >= maximumCoordinateCount)
                {
                    return;
                }

                TryAddCoordinate(coordinates, coordinate);
            }
        }
    }

    private static void InsertRepresentativeSurfaceAxisCoordinates(
        SortedSet<double> coordinates,
        IEnumerable<double> anchors,
        double targetCellSize,
        int maximumCoordinateCount,
        CancellationToken cancellationToken)
    {
        var minimumSpacing = Math.Max(targetCellSize * 0.85, 1.0e-9);
        foreach (var anchor in anchors.OrderBy(value => value))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (coordinates.Count >= maximumCoordinateCount)
            {
                return;
            }

            TryAddCoordinate(coordinates, anchor, minimumSpacing);
        }
    }

    private static void InsertRepresentativeSymmetricSurfaceAxisCoordinates(
        SortedSet<double> coordinates,
        IEnumerable<double> anchors,
        double symmetryAxis,
        double targetCellSize,
        int maximumCoordinateCount,
        CancellationToken cancellationToken)
    {
        var minimumSpacing = Math.Max(targetCellSize * 0.85, 1.0e-9);
        foreach (var offset in anchors
                     .Select(anchor => Math.Abs(anchor - symmetryAxis))
                     .OrderBy(offset => offset))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (coordinates.Count >= maximumCoordinateCount)
            {
                return;
            }

            if (offset <= minimumSpacing * 0.25)
            {
                TryAddCoordinate(coordinates, symmetryAxis, minimumSpacing);
                continue;
            }

            TryAddCoordinate(coordinates, symmetryAxis - offset, minimumSpacing);
            if (coordinates.Count >= maximumCoordinateCount)
            {
                return;
            }

            TryAddCoordinate(coordinates, symmetryAxis + offset, minimumSpacing);
        }
    }

    private static bool TryGetHorizontalSymmetryAxis(
        SectionSurfaceDiscretization surfaces,
        out double symmetryAxisY)
    {
        symmetryAxisY = 0.0;
        if (surfaces.Chains.Count == 0)
        {
            return false;
        }

        var bounds = surfaces.Chains.Select(GetBounds).ToArray();
        var candidateAxis = bounds.Average(bound => 0.5 * (bound.MinY + bound.MaxY));
        var tolerance = Math.Max(surfaces.SectionReferenceChord * 1.0e-3, 1.0e-6);
        if (bounds.Any(bound => Math.Abs((0.5 * (bound.MinY + bound.MaxY)) - candidateAxis) > tolerance))
        {
            return false;
        }

        foreach (var chain in surfaces.Chains)
        {
            if (Math.Abs(chain.LeadingEdge.Y - candidateAxis) > tolerance
                || Math.Abs(chain.TrailingEdgeMidpoint.Y - candidateAxis) > tolerance)
            {
                return false;
            }

            var xTolerance = Math.Max(chain.ReferenceChord * 1.0e-4, 1.0e-6);
            var xGroups = chain.Loop
                .GroupBy(point => QuantizeSymmetryCoordinate(point.X, xTolerance));
            foreach (var xGroup in xGroups)
            {
                var ys = xGroup.Select(point => point.Y).OrderBy(value => value).ToArray();
                if (ys.Length < 2)
                {
                    continue;
                }

                var groupAxis = 0.5 * (ys[0] + ys[^1]);
                if (Math.Abs(groupAxis - candidateAxis) > tolerance)
                {
                    return false;
                }
            }
        }

        symmetryAxisY = candidateAxis;
        return true;
    }

    private static string CreateSymmetryPointKey(double x, double y, double tolerance)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{QuantizeSymmetryCoordinate(x, tolerance)},{QuantizeSymmetryCoordinate(y, tolerance)}");
    }

    private static long QuantizeSymmetryCoordinate(double value, double tolerance)
    {
        return checked((long)Math.Round(value / tolerance, MidpointRounding.AwayFromZero));
    }

    private static SortedSet<double> ExtractGlobalAxisCoordinates(IEnumerable<double> coordinates)
    {
        var ordered = coordinates.OrderBy(value => value).ToArray();
        var unique = new SortedSet<double>();
        foreach (var coordinate in ordered)
        {
            TryAddCoordinate(unique, coordinate);
        }

        return unique;
    }

    private static bool TryAddCoordinate(SortedSet<double> coordinates, double candidate)
    {
        return TryAddCoordinate(
            coordinates,
            candidate,
            1.0e-12 * Math.Max(1.0, Math.Abs(candidate)));
    }

    private static bool TryAddCoordinate(
        SortedSet<double> coordinates,
        double candidate,
        double minimumSpacing)
    {
        var lowerBound = candidate - minimumSpacing;
        var upperBound = candidate + minimumSpacing;
        if (coordinates.GetViewBetween(lowerBound, upperBound).Count > 0)
        {
            return false;
        }

        return coordinates.Add(candidate);
    }

    private static CartesianBackgroundGrid BuildGridFromCoordinates(
        FarfieldDomain domain,
        SortedSet<double> xCoordinates,
        SortedSet<double> yCoordinates)
    {
        var orderedX = xCoordinates.Order().ToArray();
        var orderedY = yCoordinates.Order().ToArray();
        var cells = new List<CartesianBackgroundCell>((orderedX.Length - 1) * (orderedY.Length - 1));
        var cellId = 0;

        for (var yIndex = 0; yIndex < orderedY.Length - 1; yIndex++)
        {
            for (var xIndex = 0; xIndex < orderedX.Length - 1; xIndex++)
            {
                var minX = orderedX[xIndex];
                var maxX = orderedX[xIndex + 1];
                var minY = orderedY[yIndex];
                var maxY = orderedY[yIndex + 1];
                cells.Add(new CartesianBackgroundCell(
                    cellId++,
                    minX,
                    maxX,
                    minY,
                    maxY,
                    GetBoundaryLabels(minX, maxX, minY, maxY, domain)));
            }
        }

        var boundarySegments = BuildBoundarySegments(cells, domain);
        var minimumCellSize = cells
            .Select(cell => Math.Min(cell.MaxX - cell.MinX, cell.MaxY - cell.MinY))
            .Min();
        return new CartesianBackgroundGrid(
            domain,
            minimumCellSize,
            cells,
            boundarySegments,
            CreateGridSignature(cells, boundarySegments));
    }

    private static IReadOnlyList<CartesianBoundaryLabel> GetBoundaryLabels(
        double minX,
        double maxX,
        double minY,
        double maxY,
        FarfieldDomain domain)
    {
        var labels = new List<CartesianBoundaryLabel>(4);
        if (Near(minX, domain.MinX))
        {
            labels.Add(CartesianBoundaryLabel.LeftFarfield);
        }

        if (Near(maxX, domain.MaxX))
        {
            labels.Add(CartesianBoundaryLabel.RightFarfield);
        }

        if (Near(minY, domain.MinY))
        {
            labels.Add(CartesianBoundaryLabel.BottomFarfield);
        }

        if (Near(maxY, domain.MaxY))
        {
            labels.Add(CartesianBoundaryLabel.TopFarfield);
        }

        return labels;
    }

    private static IReadOnlyList<CartesianBoundarySegment> BuildBoundarySegments(
        IReadOnlyList<CartesianBackgroundCell> cells,
        FarfieldDomain domain)
    {
        var segments = new List<CartesianBoundarySegment>();
        foreach (var cell in cells)
        {
            foreach (var label in cell.BoundaryLabels)
            {
                segments.Add(label switch
                {
                    CartesianBoundaryLabel.LeftFarfield => new CartesianBoundarySegment(
                        $"{label}:{cell.Id}",
                        label,
                        cell.Id,
                        new SolverPoint(domain.MinX, cell.MinY),
                        new SolverPoint(domain.MinX, cell.MaxY)),
                    CartesianBoundaryLabel.RightFarfield => new CartesianBoundarySegment(
                        $"{label}:{cell.Id}",
                        label,
                        cell.Id,
                        new SolverPoint(domain.MaxX, cell.MinY),
                        new SolverPoint(domain.MaxX, cell.MaxY)),
                    CartesianBoundaryLabel.BottomFarfield => new CartesianBoundarySegment(
                        $"{label}:{cell.Id}",
                        label,
                        cell.Id,
                        new SolverPoint(cell.MinX, domain.MinY),
                        new SolverPoint(cell.MaxX, domain.MinY)),
                    CartesianBoundaryLabel.TopFarfield => new CartesianBoundarySegment(
                        $"{label}:{cell.Id}",
                        label,
                        cell.Id,
                        new SolverPoint(cell.MinX, domain.MaxY),
                        new SolverPoint(cell.MaxX, domain.MaxY)),
                    _ => throw new ArgumentOutOfRangeException(nameof(label)),
                });
            }
        }

        return segments;
    }

    private static string CreateGridSignature(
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

        return CreateHash(payload);
    }

    private static string CreateHash(string payload)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes);
    }

    private static bool Near(double left, double right)
    {
        return Math.Abs(left - right) <= 1.0e-9 * Math.Max(1.0, Math.Max(Math.Abs(left), Math.Abs(right)));
    }

    private sealed record Bounds(double MinX, double MaxX, double MinY, double MaxY);

    private sealed record AxisRefinementRequest(double Minimum, double Maximum, double TargetCellSize);

    private sealed record SplitPlan(
        IReadOnlySet<int> XCellIds,
        IReadOnlySet<int> YCellIds);

    private enum AxisKind
    {
        X,
        Y,
    }

    private sealed record RefinementRegion(
        string RegionId,
        double MinX,
        double MaxX,
        double MinY,
        double MaxY,
        double TargetCellSize)
    {
        public bool Intersects(double cellMinX, double cellMaxX, double cellMinY, double cellMaxY)
        {
            return cellMinX < MaxX
                && cellMaxX > MinX
                && cellMinY < MaxY
                && cellMaxY > MinY;
        }
    }
}
