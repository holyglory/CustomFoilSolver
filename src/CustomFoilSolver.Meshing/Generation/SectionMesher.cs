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
    private readonly BodyFittedHybridMesher bodyFittedMesher = new();

    public MeshGenerationResult Generate(
        MeshGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var acceptancePolicy = new MeshAcceptancePolicy();
        var surfaces = new SectionSurfaceDiscretizer().Discretize(request.Section, request.Preset, request.Overrides);
        MeshSizingField sizing;
        try
        {
            sizing = MeshSizingField.Compose(surfaces, request.Preset, request.Overrides, request.OperatingPointHint);
        }
        catch (ArgumentException exception)
        {
            return acceptancePolicy.RejectUnsafeOverrides(request, surfaces, exception);
        }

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

            mesh = bodyFittedMesher.Generate(
                surfaces,
                sizing,
                collarPlan,
                wakePlan,
                recipe,
                BodyFittedOuterCoreMode.ConstrainedAnnulus,
                cancellationToken);
            qualityReport = qualityEvaluator.Evaluate(mesh, recipe, diagnostics);
            if (!qualityReport.Accepted)
            {
                var fallbackMesh = bodyFittedMesher.Generate(
                    surfaces,
                    sizing,
                    collarPlan,
                    wakePlan,
                    recipe,
                    BodyFittedOuterCoreMode.ConformingCoverage,
                    cancellationToken);
                var fallbackReport = qualityEvaluator.Evaluate(fallbackMesh, recipe, diagnostics);
                WriteBodyFittedFallbackDebug(primaryReport: qualityReport, fallbackReport);
                (mesh, qualityReport) = ChoosePreferredBodyFittedCandidate(
                    mesh,
                    qualityReport,
                    fallbackMesh,
                    fallbackReport);
            }
        }
        else
        {
            var domain = new FarfieldDomainBuilder().Build(surfaces, sizing, wakePlan);
            var backgroundGrid = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);
            var refinedGrid = ApplyRefinement(backgroundGrid, domain, surfaces, sizing, wakePlan, gapPlan, cancellationToken);
            var clipper = new CutCellClipper();
            refinedGrid = RefineProblematicBodyCutCells(refinedGrid, domain, surfaces, sizing, clipper, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var clipped = clipper.Clip(refinedGrid, surfaces);
            mesh = new SolverMesh(
                clipped.Cells,
                clipped.Faces,
                clipped.Boundaries,
                clipped.BodyIdentities,
                recipe);
            qualityReport = qualityEvaluator.Evaluate(mesh, recipe, diagnostics);
        }

        return acceptancePolicy.CreateResult(mesh, qualityReport);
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

    private static MeshTopologyKind ResolveTopologyKind(
        MeshGenerationOverrides? overrides,
        SectionSurfaceDiscretization surfaces)
    {
        if (overrides?.TopologyKind is MeshTopologyKind explicitKind && explicitKind != MeshTopologyKind.Auto)
        {
            return explicitKind;
        }

        return surfaces.Chains.Count == 1
            ? MeshTopologyKind.BodyFitted
            : MeshTopologyKind.CartesianCutCell;
    }

    private static CartesianBackgroundGrid ApplyRefinement(
        CartesianBackgroundGrid backgroundGrid,
        FarfieldDomain domain,
        SectionSurfaceDiscretization surfaces,
        MeshSizingField sizing,
        WakeStripPlan wakePlan,
        GapRefinementPlan gapPlan,
        CancellationToken cancellationToken)
    {
        var bodyBounds = surfaces.Chains.ToDictionary(
            chain => chain.BodyId,
            GetBounds,
            StringComparer.Ordinal);
        var surfaceRegions = CreateSurfaceRefinementRegions(surfaces, sizing);
        var refinementRegions = surfaceRegions
            .Concat(wakePlan.Strips
            .Select(strip => new RefinementRegion(
                strip.BodyId,
                strip.Origin.X,
                strip.Origin.X + strip.Length,
                strip.Origin.Y - strip.HalfWidth,
                strip.Origin.Y + strip.HalfWidth,
                Math.Min(strip.StreamwiseCellSize, strip.CrossStreamCellSize))))
            .Concat(gapPlan.Rules.Select(rule => CreateGapRegion(rule, bodyBounds)))
            .ToArray();

        var provisionalCells = new List<ProvisionalCell>(backgroundGrid.Cells.Count);
        foreach (var cell in backgroundGrid.Cells)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var intersectingRegions = refinementRegions
                .Where(region => region.Intersects(cell.MinX, cell.MaxX, cell.MinY, cell.MaxY))
                .ToArray();
            Subdivide(
                cell.MinX,
                cell.MaxX,
                cell.MinY,
                cell.MaxY,
                backgroundGrid.CellSize,
                intersectingRegions,
                domain,
                provisionalCells,
                depth: 0,
                cancellationToken);
        }

        var orderedCells = provisionalCells
            .OrderBy(cell => cell.MinY)
            .ThenBy(cell => cell.MinX)
            .ThenBy(cell => cell.MaxY - cell.MinY)
            .ThenBy(cell => cell.MaxX - cell.MinX)
            .Select((cell, index) => new CartesianBackgroundCell(index, cell.MinX, cell.MaxX, cell.MinY, cell.MaxY, cell.BoundaryLabels))
            .ToArray();
        var boundarySegments = BuildBoundarySegments(orderedCells, domain);

        return new CartesianBackgroundGrid(
            domain,
            orderedCells.Min(cell => cell.MaxX - cell.MinX),
            orderedCells,
            boundarySegments,
            CreateGridSignature(orderedCells, boundarySegments));
    }

    private static void Subdivide(
        double minX,
        double maxX,
        double minY,
        double maxY,
        double backgroundCellSize,
        IReadOnlyList<RefinementRegion> refinementRegions,
        FarfieldDomain domain,
        ICollection<ProvisionalCell> output,
        int depth,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var width = maxX - minX;
        var height = maxY - minY;
        var relevantRegions = refinementRegions
            .Where(region => region.Intersects(minX, maxX, minY, maxY))
            .ToArray();
        var targetCellSize = relevantRegions
            .Select(region => region.TargetCellSize)
            .DefaultIfEmpty(backgroundCellSize)
            .Min();
        var maximumDepth = relevantRegions
            .Select(region => ComputeMaximumRefinementDepth(backgroundCellSize, region.TargetCellSize))
            .DefaultIfEmpty(0)
            .Max();
        if (relevantRegions.Length == 0
            || (Math.Max(width, height) <= targetCellSize * 1.05)
            || depth >= maximumDepth)
        {
            output.Add(new ProvisionalCell(minX, maxX, minY, maxY, GetBoundaryLabels(minX, maxX, minY, maxY, domain)));
            return;
        }

        var midX = 0.5 * (minX + maxX);
        var midY = 0.5 * (minY + maxY);
        Subdivide(minX, midX, minY, midY, backgroundCellSize, relevantRegions, domain, output, depth + 1, cancellationToken);
        Subdivide(midX, maxX, minY, midY, backgroundCellSize, relevantRegions, domain, output, depth + 1, cancellationToken);
        Subdivide(minX, midX, midY, maxY, backgroundCellSize, relevantRegions, domain, output, depth + 1, cancellationToken);
        Subdivide(midX, maxX, midY, maxY, backgroundCellSize, relevantRegions, domain, output, depth + 1, cancellationToken);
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
        CancellationToken cancellationToken)
    {
        var currentGrid = backgroundGrid;
        var minimumAllowedCellSize = Math.Max(
            Math.Min(sizing.Surface.LeadingEdgeCellSize, sizing.Surface.TrailingEdgeCellSize) * 0.5,
            sizing.WallSpacing.FirstLayerHeight * 8.0);

        for (var iteration = 0; iteration < 3; iteration++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var candidateIds = clipper.CollectBackgroundRefinementCandidates(currentGrid, surfaces);
            if (candidateIds.Count == 0)
            {
                return currentGrid;
            }

            var splittableIds = currentGrid.Cells
                .Where(cell => candidateIds.Contains(cell.Id) && Math.Max(cell.MaxX - cell.MinX, cell.MaxY - cell.MinY) > minimumAllowedCellSize * 1.05)
                .Select(cell => cell.Id)
                .ToHashSet();
            if (splittableIds.Count == 0)
            {
                return currentGrid;
            }

            currentGrid = SplitSelectedCells(currentGrid, splittableIds, domain);
        }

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

    private static CartesianBackgroundGrid SplitSelectedCells(
        CartesianBackgroundGrid backgroundGrid,
        IReadOnlySet<int> selectedCellIds,
        FarfieldDomain domain)
    {
        var provisionalCells = new List<ProvisionalCell>(backgroundGrid.Cells.Count + (selectedCellIds.Count * 3));
        foreach (var cell in backgroundGrid.Cells)
        {
            if (!selectedCellIds.Contains(cell.Id))
            {
                provisionalCells.Add(new ProvisionalCell(cell.MinX, cell.MaxX, cell.MinY, cell.MaxY, cell.BoundaryLabels));
                continue;
            }

            var midX = 0.5 * (cell.MinX + cell.MaxX);
            var midY = 0.5 * (cell.MinY + cell.MaxY);
            AddSplitCell(provisionalCells, cell.MinX, midX, cell.MinY, midY, domain);
            AddSplitCell(provisionalCells, midX, cell.MaxX, cell.MinY, midY, domain);
            AddSplitCell(provisionalCells, cell.MinX, midX, midY, cell.MaxY, domain);
            AddSplitCell(provisionalCells, midX, cell.MaxX, midY, cell.MaxY, domain);
        }

        var orderedCells = provisionalCells
            .OrderBy(cell => cell.MinY)
            .ThenBy(cell => cell.MinX)
            .ThenBy(cell => cell.MaxY - cell.MinY)
            .ThenBy(cell => cell.MaxX - cell.MinX)
            .Select((cell, index) => new CartesianBackgroundCell(index, cell.MinX, cell.MaxX, cell.MinY, cell.MaxY, cell.BoundaryLabels))
            .ToArray();
        var boundarySegments = BuildBoundarySegments(orderedCells, domain);

        return new CartesianBackgroundGrid(
            domain,
            orderedCells.Min(cell => cell.MaxX - cell.MinX),
            orderedCells,
            boundarySegments,
            CreateGridSignature(orderedCells, boundarySegments));
    }

    private static void AddSplitCell(
        ICollection<ProvisionalCell> provisionalCells,
        double minX,
        double maxX,
        double minY,
        double maxY,
        FarfieldDomain domain)
    {
        provisionalCells.Add(new ProvisionalCell(
            minX,
            maxX,
            minY,
            maxY,
            GetBoundaryLabels(minX, maxX, minY, maxY, domain)));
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

    private static int ComputeMaximumRefinementDepth(double backgroundCellSize, double targetCellSize)
    {
        if (targetCellSize >= backgroundCellSize * 0.98)
        {
            return 0;
        }

        var ratio = Math.Max(1.0, backgroundCellSize / Math.Max(targetCellSize, 1.0e-12));
        return Math.Clamp((int)Math.Ceiling(Math.Log(ratio, 2.0)) + 1, 1, 5);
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

    private sealed record ProvisionalCell(
        double MinX,
        double MaxX,
        double MinY,
        double MaxY,
        IReadOnlyList<CartesianBoundaryLabel> BoundaryLabels);

    private sealed record Bounds(double MinX, double MaxX, double MinY, double MaxY);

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
