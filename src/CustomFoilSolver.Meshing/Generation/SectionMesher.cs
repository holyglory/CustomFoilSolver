using System.Globalization;
using System.Security.Cryptography;
using System.Text;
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
        var domain = new FarfieldDomainBuilder().Build(surfaces, sizing);
        var backgroundGrid = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);
        var refinedGrid = ApplyRefinement(backgroundGrid, domain, surfaces, wakePlan, gapPlan, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var clipped = new CutCellClipper().Clip(refinedGrid, surfaces);
        var diagnostics = CreateDiagnostics(collarPlan, gapPlan);
        var recipe = new MeshRecipeMetadata(
            sizing.Recipe.Preset,
            sizing.Recipe.WallSpacing,
            sizing.Recipe.ReferenceChord,
            diagnostics.HasEvents,
            sizing.Recipe.OverrideSummary,
            CreateRefinementRecipe(wakePlan, gapPlan),
            MeshReferenceConventions.FromGeometryReference(
                request.Section.ReferenceMetadata ?? throw new InvalidOperationException("Accepted mesh generation requires section reference metadata.")));

        var mesh = new SolverMesh(
            clipped.Cells,
            clipped.Faces,
            clipped.Boundaries,
            clipped.BodyIdentities,
            recipe);
        var qualityReport = new MeshQualityEvaluator().Evaluate(mesh, recipe, diagnostics);

        return acceptancePolicy.CreateResult(mesh, qualityReport);
    }

    private static CartesianBackgroundGrid ApplyRefinement(
        CartesianBackgroundGrid backgroundGrid,
        FarfieldDomain domain,
        SectionSurfaceDiscretization surfaces,
        WakeStripPlan wakePlan,
        GapRefinementPlan gapPlan,
        CancellationToken cancellationToken)
    {
        var bodyBounds = surfaces.Chains.ToDictionary(
            chain => chain.BodyId,
            GetBounds,
            StringComparer.Ordinal);
        var refinementRegions = wakePlan.Strips
            .Select(strip => new RefinementRegion(
                strip.BodyId,
                strip.Origin.X,
                strip.Origin.X + strip.Length,
                strip.Origin.Y - strip.HalfWidth,
                strip.Origin.Y + strip.HalfWidth,
                Math.Min(strip.StreamwiseCellSize, strip.CrossStreamCellSize)))
            .Concat(gapPlan.Rules.Select(rule => CreateGapRegion(rule, bodyBounds)))
            .ToArray();

        var provisionalCells = new List<ProvisionalCell>(backgroundGrid.Cells.Count);
        foreach (var cell in backgroundGrid.Cells)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var targetCellSize = refinementRegions
                .Where(region => region.Intersects(cell.MinX, cell.MaxX, cell.MinY, cell.MaxY))
                .Select(region => region.TargetCellSize)
                .DefaultIfEmpty(backgroundGrid.CellSize)
                .Min();
            Subdivide(
                cell.MinX,
                cell.MaxX,
                cell.MinY,
                cell.MaxY,
                targetCellSize,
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
        double targetCellSize,
        FarfieldDomain domain,
        ICollection<ProvisionalCell> output,
        int depth,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var width = maxX - minX;
        var height = maxY - minY;
        if ((Math.Max(width, height) <= targetCellSize * 1.05) || depth >= 4)
        {
            output.Add(new ProvisionalCell(minX, maxX, minY, maxY, GetBoundaryLabels(minX, maxX, minY, maxY, domain)));
            return;
        }

        var midX = 0.5 * (minX + maxX);
        var midY = 0.5 * (minY + maxY);
        Subdivide(minX, midX, minY, midY, targetCellSize, domain, output, depth + 1, cancellationToken);
        Subdivide(midX, maxX, minY, midY, targetCellSize, domain, output, depth + 1, cancellationToken);
        Subdivide(minX, midX, midY, maxY, targetCellSize, domain, output, depth + 1, cancellationToken);
        Subdivide(midX, maxX, midY, maxY, targetCellSize, domain, output, depth + 1, cancellationToken);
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
