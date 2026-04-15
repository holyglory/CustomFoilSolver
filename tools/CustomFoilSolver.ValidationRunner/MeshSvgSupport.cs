using System.Globalization;
using System.Text;
using System.Text.Json;
using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Generation;

internal sealed record MeshSvgCommand(
    string? FixtureName,
    string? CaseId,
    double? AngleOfAttackDegrees,
    string OutputRoot,
    MeshGenerationPreset? Preset,
    int? SurfacePointsPerBody,
    int? MaximumBackgroundIntervalsPerAxis,
    MeshTopologyKind? TopologyKind,
    double? FirstLayerHeight,
    double? LayerGrowthFactor,
    int? WallLayerCount,
    double? WakeLengthInReferenceChords,
    double? FarfieldRadiusInReferenceChords,
    double? NearBodyRefinementBandThicknessInReferenceChords,
    double? NearBodyTargetCellSizeInReferenceChords,
    double? NearBodyGlobalXAxisBandThicknessInReferenceChords,
    double? NearBodyGlobalYAxisBandThicknessInReferenceChords,
    double? NearBodyGlobalXAxisTargetCellSizeInReferenceChords,
    double? NearBodyGlobalYAxisTargetCellSizeInReferenceChords,
    double? BodyIntersectingCellMaximumSizeRatio,
    double? LeadingEdgeRefinementRadiusInReferenceChords,
    double? TrailingEdgeRefinementRadiusInReferenceChords) : ValidationRunnerCommand
{
    public static new MeshSvgCommand Parse(string[] args)
    {
        string? fixtureName = null;
        string? caseId = null;
        double? angleOfAttackDegrees = null;
        var outputRoot = Path.Combine(Environment.CurrentDirectory, "artifacts", "mesh-review", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        MeshGenerationPreset? preset = null;
        int? surfacePointsPerBody = null;
        int? maximumBackgroundIntervalsPerAxis = null;
        MeshTopologyKind? topologyKind = null;
        double? firstLayerHeight = null;
        double? layerGrowthFactor = null;
        int? wallLayerCount = null;
        double? wakeLengthInReferenceChords = null;
        double? farfieldRadiusInReferenceChords = null;
        double? nearBodyRefinementBandThicknessInReferenceChords = null;
        double? nearBodyTargetCellSizeInReferenceChords = null;
        double? nearBodyGlobalXAxisBandThicknessInReferenceChords = null;
        double? nearBodyGlobalYAxisBandThicknessInReferenceChords = null;
        double? nearBodyGlobalXAxisTargetCellSizeInReferenceChords = null;
        double? nearBodyGlobalYAxisTargetCellSizeInReferenceChords = null;
        double? bodyIntersectingCellMaximumSizeRatio = null;
        double? leadingEdgeRefinementRadiusInReferenceChords = null;
        double? trailingEdgeRefinementRadiusInReferenceChords = null;

        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--fixture" when index + 1 < args.Length: fixtureName = args[++index]; break;
                case "--case" when index + 1 < args.Length: caseId = args[++index]; break;
                case "--alpha" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedAlpha): angleOfAttackDegrees = parsedAlpha; break;
                case "--output" when index + 1 < args.Length: outputRoot = Path.GetFullPath(args[++index]); break;
                case "--preset" when index + 1 < args.Length: preset = ParsePreset(args[++index]); break;
                case "--surface-points" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedSurfacePoints): surfacePointsPerBody = parsedSurfacePoints; break;
                case "--max-background-intervals" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedMaximumBackgroundIntervals): maximumBackgroundIntervalsPerAxis = parsedMaximumBackgroundIntervals; break;
                case "--topology" when index + 1 < args.Length: topologyKind = ParseTopologyKind(args[++index]); break;
                case "--first-layer-height" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedFirstLayerHeight): firstLayerHeight = parsedFirstLayerHeight; break;
                case "--layer-growth-factor" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedLayerGrowthFactor): layerGrowthFactor = parsedLayerGrowthFactor; break;
                case "--wall-layer-count" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedWallLayerCount): wallLayerCount = parsedWallLayerCount; break;
                case "--wake-length" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedWakeLength): wakeLengthInReferenceChords = parsedWakeLength; break;
                case "--farfield-radius" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedFarfieldRadius): farfieldRadiusInReferenceChords = parsedFarfieldRadius; break;
                case "--near-body-band" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedNearBodyBandThickness): nearBodyRefinementBandThicknessInReferenceChords = parsedNearBodyBandThickness; break;
                case "--near-body-target-cell-size" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedNearBodyTargetCellSize): nearBodyTargetCellSizeInReferenceChords = parsedNearBodyTargetCellSize; break;
                case "--near-body-global-x-band" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedNearBodyGlobalXBand): nearBodyGlobalXAxisBandThicknessInReferenceChords = parsedNearBodyGlobalXBand; break;
                case "--near-body-global-y-band" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedNearBodyGlobalYBand): nearBodyGlobalYAxisBandThicknessInReferenceChords = parsedNearBodyGlobalYBand; break;
                case "--near-body-global-x-cell-size" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedNearBodyGlobalXCellSize): nearBodyGlobalXAxisTargetCellSizeInReferenceChords = parsedNearBodyGlobalXCellSize; break;
                case "--near-body-global-y-cell-size" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedNearBodyGlobalYCellSize): nearBodyGlobalYAxisTargetCellSizeInReferenceChords = parsedNearBodyGlobalYCellSize; break;
                case "--body-cut-cell-ratio" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedBodyCutCellRatio): bodyIntersectingCellMaximumSizeRatio = parsedBodyCutCellRatio; break;
                case "--leading-edge-radius" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedLeadingEdgeRadius): leadingEdgeRefinementRadiusInReferenceChords = parsedLeadingEdgeRadius; break;
                case "--trailing-edge-radius" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedTrailingEdgeRadius): trailingEdgeRefinementRadiusInReferenceChords = parsedTrailingEdgeRadius; break;
                default: throw new ArgumentException("Unsupported mesh-svg argument '" + args[index] + "'. Supported arguments are --fixture, --case, --alpha, --output, --preset, --surface-points, --max-background-intervals, --topology, --first-layer-height, --layer-growth-factor, --wall-layer-count, --wake-length, --farfield-radius, --near-body-band, --near-body-target-cell-size, --near-body-global-x-band, --near-body-global-y-band, --near-body-global-x-cell-size, --near-body-global-y-cell-size, --body-cut-cell-ratio, --leading-edge-radius, and --trailing-edge-radius.");
            }
        }

        if (string.IsNullOrWhiteSpace(fixtureName) == string.IsNullOrWhiteSpace(caseId))
        {
            throw new ArgumentException("mesh-svg mode requires exactly one of --fixture <name> or --case <id>.");
        }

        if (caseId is not null && angleOfAttackDegrees is null)
        {
            throw new ArgumentException("mesh-svg benchmark mode requires --alpha <degrees>.");
        }

        return new MeshSvgCommand(
            fixtureName,
            caseId,
            angleOfAttackDegrees,
            outputRoot,
            preset,
            surfacePointsPerBody,
            maximumBackgroundIntervalsPerAxis,
            topologyKind,
            firstLayerHeight,
            layerGrowthFactor,
            wallLayerCount,
            wakeLengthInReferenceChords,
            farfieldRadiusInReferenceChords,
            nearBodyRefinementBandThicknessInReferenceChords,
            nearBodyTargetCellSizeInReferenceChords,
            nearBodyGlobalXAxisBandThicknessInReferenceChords,
            nearBodyGlobalYAxisBandThicknessInReferenceChords,
            nearBodyGlobalXAxisTargetCellSizeInReferenceChords,
            nearBodyGlobalYAxisTargetCellSizeInReferenceChords,
            bodyIntersectingCellMaximumSizeRatio,
            leadingEdgeRefinementRadiusInReferenceChords,
            trailingEdgeRefinementRadiusInReferenceChords);
    }

    private static MeshTopologyKind ParseTopologyKind(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var normalized = value.Trim()
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);

        if (normalized.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            return MeshTopologyKind.Auto;
        }

        if (normalized.Equals("bodyfitted", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("ogrid", StringComparison.OrdinalIgnoreCase))
        {
            return MeshTopologyKind.BodyFitted;
        }

        if (normalized.Equals("cartesiancutcell", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("cutcell", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("cartesian", StringComparison.OrdinalIgnoreCase))
        {
            return MeshTopologyKind.CartesianCutCell;
        }

        throw new ArgumentException(
            $"Unsupported mesh topology override '{value}'. Supported values are auto, body-fitted, and cartesian-cut-cell.",
            nameof(value));
    }

    private static MeshGenerationPreset ParsePreset(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var normalized = value.Trim()
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);

        if (normalized.Equals("solverdefault", StringComparison.OrdinalIgnoreCase))
        {
            return MeshGenerationPreset.SolverDefault;
        }

        if (normalized.Equals("highliftgapaware", StringComparison.OrdinalIgnoreCase))
        {
            return MeshGenerationPreset.HighLiftGapAware;
        }

        throw new ArgumentException(
            $"Unsupported mesh preset '{value}'. Supported values are solver-default and high-lift-gap-aware.",
            nameof(value));
    }
}

internal static class MeshSvgExportService
{
    public static Task RunAsync(MeshSvgCommand options)
    {
        Directory.CreateDirectory(options.OutputRoot);

        var geometryImporter = new GeometryImporter(new SeligParser());
        var sectionMesher = new SectionMesher();
        var (request, label, sourceDescription) = BuildMeshRequest(options);
        var geometryResult = geometryImporter.Import(request.Geometry);
        if (!geometryResult.Accepted || geometryResult.Geometry is null)
        {
            throw new InvalidOperationException($"Geometry import failed for mesh export '{label}'.");
        }

        var meshResult = sectionMesher.Generate(new MeshGenerationRequest(
            geometryResult.Geometry,
            request.MeshPreset,
            request.MeshOverrides,
            request.MeshOperatingPointHint));
        if (meshResult.Mesh is null)
        {
            throw new InvalidOperationException($"Mesh generation did not produce a mesh for '{label}'.");
        }

        var fullSvgPath = Path.Combine(options.OutputRoot, "mesh-full.svg");
        var nearBodySvgPath = Path.Combine(options.OutputRoot, "mesh-nearbody.svg");
        var summaryJsonPath = Path.Combine(options.OutputRoot, "mesh-summary.json");

        var svgSummary = MeshSvgExporter.Write(meshResult.Mesh, meshResult, label, sourceDescription, fullSvgPath, nearBodySvgPath);
        File.WriteAllText(summaryJsonPath, JsonSerializer.Serialize(svgSummary, new JsonSerializerOptions { WriteIndented = true }));

        Console.WriteLine($"Mesh SVG full view: {fullSvgPath}");
        Console.WriteLine($"Mesh SVG near-body view: {nearBodySvgPath}");
        Console.WriteLine($"Mesh summary JSON: {summaryJsonPath}");

        return Task.CompletedTask;
    }

    private static (MeshExportRequest Request, string Label, string SourceDescription) BuildMeshRequest(MeshSvgCommand options)
    {
        if (options.CaseId is not null)
        {
            var catalog = new BenchmarkCatalog();
            var benchmarkCase = catalog.GetCase(options.CaseId);
            var baselineRequest = catalog.CreateSingleCaseRequest(benchmarkCase, options.AngleOfAttackDegrees!.Value);
            var meshOverrides = ApplyOverrides(baselineRequest.MeshOverrides, options);
            return (
                new MeshExportRequest(
                    baselineRequest.Geometry,
                    baselineRequest.MeshPreset,
                    meshOverrides,
                    baselineRequest.MeshOperatingPointHint),
                $"{options.CaseId}-alpha-{options.AngleOfAttackDegrees.Value.ToString("0.###", CultureInfo.InvariantCulture)}",
                $"benchmark case {options.CaseId} at alpha={options.AngleOfAttackDegrees.Value.ToString("0.###", CultureInfo.InvariantCulture)}");
        }

        var fixture = GeometryFixtureLoader.Load(options.FixtureName!);
        var request = new GeometryImportRequest(
            fixture.PhysicalReferenceChord,
            fixture.Elements,
            sectionName: fixture.SectionName);
        return (
            new MeshExportRequest(
                request,
                options.Preset ?? MeshGenerationPreset.SolverDefault,
                ApplyOverrides(null, options),
                MeshOperatingPointHint: null),
            options.FixtureName!,
            $"geometry fixture {options.FixtureName}");
    }

    private static MeshGenerationOverrides? ApplyOverrides(MeshGenerationOverrides? baseline, MeshSvgCommand options)
    {
        if (options.SurfacePointsPerBody is null
            && options.MaximumBackgroundIntervalsPerAxis is null
            && options.TopologyKind is null
            && options.FirstLayerHeight is null
            && options.LayerGrowthFactor is null
            && options.WallLayerCount is null
            && options.WakeLengthInReferenceChords is null
            && options.FarfieldRadiusInReferenceChords is null
            && options.NearBodyRefinementBandThicknessInReferenceChords is null
            && options.NearBodyTargetCellSizeInReferenceChords is null
            && options.NearBodyGlobalXAxisBandThicknessInReferenceChords is null
            && options.NearBodyGlobalYAxisBandThicknessInReferenceChords is null
            && options.NearBodyGlobalXAxisTargetCellSizeInReferenceChords is null
            && options.NearBodyGlobalYAxisTargetCellSizeInReferenceChords is null
            && options.BodyIntersectingCellMaximumSizeRatio is null
            && options.LeadingEdgeRefinementRadiusInReferenceChords is null
            && options.TrailingEdgeRefinementRadiusInReferenceChords is null)
        {
            return baseline;
        }

        baseline ??= new MeshGenerationOverrides();
        return new MeshGenerationOverrides(
            TargetSurfacePointsPerBody: options.SurfacePointsPerBody ?? baseline.TargetSurfacePointsPerBody,
            MaximumBackgroundIntervalsPerAxis: options.MaximumBackgroundIntervalsPerAxis ?? baseline.MaximumBackgroundIntervalsPerAxis,
            TopologyKind: options.TopologyKind ?? baseline.TopologyKind,
            FirstLayerHeight: options.FirstLayerHeight ?? baseline.FirstLayerHeight,
            LayerGrowthFactor: options.LayerGrowthFactor ?? baseline.LayerGrowthFactor,
            WallLayerCount: options.WallLayerCount ?? baseline.WallLayerCount,
            WakeLengthInReferenceChords: options.WakeLengthInReferenceChords ?? baseline.WakeLengthInReferenceChords,
            WakeHalfWidthInReferenceChords: baseline.WakeHalfWidthInReferenceChords,
            WakeTargetCellSizeInReferenceChords: baseline.WakeTargetCellSizeInReferenceChords,
            FarfieldRadiusInReferenceChords: options.FarfieldRadiusInReferenceChords ?? baseline.FarfieldRadiusInReferenceChords,
            NearBodyRefinementBandThicknessInReferenceChords: options.NearBodyRefinementBandThicknessInReferenceChords ?? baseline.NearBodyRefinementBandThicknessInReferenceChords,
            NearBodyTargetCellSizeInReferenceChords: options.NearBodyTargetCellSizeInReferenceChords ?? baseline.NearBodyTargetCellSizeInReferenceChords,
            NearBodyGlobalXAxisBandThicknessInReferenceChords: options.NearBodyGlobalXAxisBandThicknessInReferenceChords ?? baseline.NearBodyGlobalXAxisBandThicknessInReferenceChords,
            NearBodyGlobalYAxisBandThicknessInReferenceChords: options.NearBodyGlobalYAxisBandThicknessInReferenceChords ?? baseline.NearBodyGlobalYAxisBandThicknessInReferenceChords,
            NearBodyGlobalXAxisTargetCellSizeInReferenceChords: options.NearBodyGlobalXAxisTargetCellSizeInReferenceChords ?? baseline.NearBodyGlobalXAxisTargetCellSizeInReferenceChords,
            NearBodyGlobalYAxisTargetCellSizeInReferenceChords: options.NearBodyGlobalYAxisTargetCellSizeInReferenceChords ?? baseline.NearBodyGlobalYAxisTargetCellSizeInReferenceChords,
            BodyIntersectingCellMaximumSizeRatio: options.BodyIntersectingCellMaximumSizeRatio ?? baseline.BodyIntersectingCellMaximumSizeRatio,
            LeadingEdgeRefinementRadiusInReferenceChords: options.LeadingEdgeRefinementRadiusInReferenceChords ?? baseline.LeadingEdgeRefinementRadiusInReferenceChords,
            TrailingEdgeRefinementRadiusInReferenceChords: options.TrailingEdgeRefinementRadiusInReferenceChords ?? baseline.TrailingEdgeRefinementRadiusInReferenceChords);
    }

    private sealed record MeshExportRequest(
        GeometryImportRequest Geometry,
        MeshGenerationPreset MeshPreset,
        MeshGenerationOverrides? MeshOverrides,
        MeshOperatingPointHint? MeshOperatingPointHint);
}

internal static class GeometryFixtureLoader
{
    public static LoadedGeometryFixture Load(string fixtureName)
    {
        var manifest = JsonSerializer.Deserialize<RegressionManifest>(
            File.ReadAllText(Path.Combine(FixtureRoot(), "Geometry", "fixture-manifest.json")),
            JsonOptions()) ?? throw new InvalidOperationException("Failed to load geometry fixture manifest.");
        var entry = manifest.Cases.Single(candidate => string.Equals(candidate.Name, fixtureName, StringComparison.Ordinal));

        return entry.Kind switch
        {
            "single-dat" => new LoadedGeometryFixture(
                entry.SectionName,
                entry.PhysicalReferenceChord,
                [new GeometryElementInput(entry.SingleElementId ?? "main", ReadFixture(entry.Path), entry.SingleElementSourceName)]),
            "section-json" => CreateMultiElementFixture(entry),
            _ => throw new InvalidOperationException($"Unsupported geometry fixture kind '{entry.Kind}'."),
        };
    }

    private static LoadedGeometryFixture CreateMultiElementFixture(RegressionCase entry)
    {
        var fixture = JsonSerializer.Deserialize<MultiElementFixture>(ReadFixture(entry.Path), JsonOptions())
            ?? throw new InvalidOperationException($"Failed to deserialize geometry fixture '{entry.Path}'.");

        return new LoadedGeometryFixture(
            fixture.SectionName,
            fixture.PhysicalReferenceChord,
            fixture.Elements.Select(element => new GeometryElementInput(element.ElementId, element.RawText, element.SourceName)).ToArray());
    }

    private static string ReadFixture(string relativePath)
    {
        return File.ReadAllText(Path.Combine(FixtureRoot(), relativePath));
    }

    private static string FixtureRoot()
    {
        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "..",
            "tests",
            "CustomFoilSolver.Geometry.Tests",
            "Fixtures"));
    }

    private static JsonSerializerOptions JsonOptions()
    {
        return new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        };
    }

    internal sealed record LoadedGeometryFixture(string SectionName, double PhysicalReferenceChord, IReadOnlyList<GeometryElementInput> Elements);

    private sealed record RegressionManifest(RegressionCase[] Cases);

    private sealed record RegressionCase(
        string Name,
        string Kind,
        string Path,
        string SectionName,
        double PhysicalReferenceChord,
        string? SingleElementId,
        string? SingleElementSourceName);

    private sealed record MultiElementFixture(string SectionName, double PhysicalReferenceChord, FixtureElement[] Elements);

    private sealed record FixtureElement(string ElementId, string SourceName, string RawText);
}

internal static class MeshSvgExporter
{
    public static object Write(
        SolverMesh mesh,
        MeshGenerationResult result,
        string label,
        string sourceDescription,
        string fullSvgPath,
        string nearBodySvgPath)
    {
        var facesById = mesh.Faces.ToDictionary(face => face.Id);
        var wallFaceIds = mesh.Boundaries
            .Where(boundary => boundary.BoundaryType == SolverBoundaryType.Wall)
            .SelectMany(boundary => boundary.FaceIds)
            .ToHashSet();
        var wallBounds = ComputeBounds(mesh.Faces.Where(face => wallFaceIds.Contains(face.Id)).ToArray());
        var fullBounds = ComputeBounds(mesh.Faces);
        var chord = Math.Max(wallBounds.MaxX - wallBounds.MinX, 1.0e-9);
        var nearBodyBounds = new SvgBounds(
            wallBounds.MinX - (0.18 * chord),
            wallBounds.MaxX + (0.70 * chord),
            wallBounds.MinY - (0.35 * chord),
            wallBounds.MaxY + (0.35 * chord));

        File.WriteAllText(fullSvgPath, CreateSvg(mesh, facesById, result, label, sourceDescription, fullBounds, wallFaceIds));
        File.WriteAllText(nearBodySvgPath, CreateSvg(mesh, facesById, result, label + " near-body", sourceDescription, nearBodyBounds, wallFaceIds));

        return new
        {
            Label = label,
            Source = sourceDescription,
            result.Accepted,
            CellCount = mesh.Cells.Count,
            FaceCount = mesh.Faces.Count,
            BoundaryCount = mesh.Boundaries.Count,
            Recipe = new
            {
                result.Recipe.Preset,
                result.Recipe.OverrideSummary,
                result.Recipe.ReferenceChord,
                result.Recipe.WallSpacing,
            },
            Diagnostics = new
            {
                Errors = result.Diagnostics.Errors.Select(diagnostic => new
                {
                    diagnostic.Code,
                    diagnostic.Message,
                    diagnostic.ElementId,
                    diagnostic.RelatedElementId,
                    diagnostic.MeasuredValue,
                    diagnostic.Threshold,
                }).ToArray(),
                Events = result.Diagnostics.Events.Select(diagnostic => new
                {
                    diagnostic.Code,
                    diagnostic.Message,
                    diagnostic.ElementId,
                    diagnostic.RelatedElementId,
                    diagnostic.MeasuredValue,
                    diagnostic.Threshold,
                }).ToArray(),
            },
            FullView = fullSvgPath,
            NearBodyView = nearBodySvgPath,
        };
    }

    private static string CreateSvg(
        SolverMesh mesh,
        IReadOnlyDictionary<int, SolverFace> facesById,
        MeshGenerationResult result,
        string title,
        string sourceDescription,
        SvgBounds bounds,
        IReadOnlySet<int> wallFaceIds)
    {
        const int width = 2200;
        const int height = 1400;
        const double padding = 48.0;
        var spanX = Math.Max(bounds.MaxX - bounds.MinX, 1.0e-9);
        var spanY = Math.Max(bounds.MaxY - bounds.MinY, 1.0e-9);
        var scale = Math.Min((width - (2.0 * padding)) / spanX, (height - (2.0 * padding)) / spanY);
        var offsetX = padding + ((width - (2.0 * padding) - (spanX * scale)) * 0.5);
        var offsetY = padding + ((height - (2.0 * padding) - (spanY * scale)) * 0.5);

        var builder = new StringBuilder();
        builder.AppendLine($"""<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">""");
        builder.AppendLine("""  <rect width="100%" height="100%" fill="#ffffff" />""");
        builder.AppendLine("""  <g fill="none" stroke-linejoin="round" stroke-linecap="round">""");

        foreach (var cell in mesh.Cells.Where(cell => cell.CellType == SolverCellType.Fluid))
        {
            AppendCellPolygon(builder, cell, facesById, bounds, scale, offsetX, offsetY, "#cbd5e1", 0.45);
        }

        foreach (var cell in mesh.Cells.Where(cell => cell.CellType == SolverCellType.BoundaryLayer))
        {
            AppendCellPolygon(builder, cell, facesById, bounds, scale, offsetX, offsetY, "#60a5fa", 0.65);
        }

        foreach (var cell in mesh.Cells.Where(cell => cell.CellType == SolverCellType.CutCell))
        {
            AppendCellPolygon(builder, cell, facesById, bounds, scale, offsetX, offsetY, "#f59e0b", 0.70);
        }

        foreach (var boundary in mesh.Boundaries.Where(boundary => boundary.BoundaryType == SolverBoundaryType.Farfield))
        {
            foreach (var faceId in boundary.FaceIds)
            {
                AppendFaceLine(builder, facesById[faceId], bounds, scale, offsetX, offsetY, "#64748b", 1.0);
            }
        }

        foreach (var faceId in wallFaceIds)
        {
            AppendFaceLine(builder, facesById[faceId], bounds, scale, offsetX, offsetY, "#111827", 2.2);
        }

        builder.AppendLine("  </g>");
        builder.AppendLine($"""  <text x="32" y="42" font-family="Consolas, 'Courier New', monospace" font-size="26" fill="#111827">{EscapeXml(title)}</text>""");
        builder.AppendLine($"""  <text x="32" y="74" font-family="Consolas, 'Courier New', monospace" font-size="18" fill="#334155">{EscapeXml(sourceDescription)}</text>""");
        builder.AppendLine($"""  <text x="32" y="104" font-family="Consolas, 'Courier New', monospace" font-size="18" fill="#334155">accepted={result.Accepted} cells={mesh.Cells.Count} faces={mesh.Faces.Count} boundaries={mesh.Boundaries.Count}</text>""");
        if (result.Diagnostics.Errors.Count > 0)
        {
            builder.AppendLine($"""  <text x="32" y="134" font-family="Consolas, 'Courier New', monospace" font-size="18" fill="#b91c1c">errors={EscapeXml(string.Join("; ", result.Diagnostics.Errors.Select(error => $"{error.Code}:{error.MeasuredValue:G6}/{error.Threshold:G6}")))}</text>""");
        }

        builder.AppendLine("</svg>");
        return builder.ToString();
    }

    private static void AppendCellPolygon(
        StringBuilder builder,
        SolverCell cell,
        IReadOnlyDictionary<int, SolverFace> facesById,
        SvgBounds bounds,
        double scale,
        double offsetX,
        double offsetY,
        string stroke,
        double strokeWidth)
    {
        IReadOnlyList<SolverPoint> polygon;
        try
        {
            polygon = SolverCellGeometry.BuildOrderedPolygon(cell, facesById);
        }
        catch
        {
            return;
        }

        if (polygon.Count < 3)
        {
            return;
        }

        var points = string.Join(
            " ",
            polygon.Select(point => FormatSvgPoint(point, bounds, scale, offsetX, offsetY)));
        builder.AppendLine($"""    <polygon points="{points}" stroke="{stroke}" stroke-width="{strokeWidth.ToString("0.###", CultureInfo.InvariantCulture)}" fill="none" />""");
    }

    private static void AppendFaceLine(
        StringBuilder builder,
        SolverFace face,
        SvgBounds bounds,
        double scale,
        double offsetX,
        double offsetY,
        string stroke,
        double strokeWidth)
    {
        var start = Transform(face.Start, bounds, scale, offsetX, offsetY);
        var end = Transform(face.End, bounds, scale, offsetX, offsetY);
        builder.AppendLine($"""    <line x1="{start.X.ToString("0.###", CultureInfo.InvariantCulture)}" y1="{start.Y.ToString("0.###", CultureInfo.InvariantCulture)}" x2="{end.X.ToString("0.###", CultureInfo.InvariantCulture)}" y2="{end.Y.ToString("0.###", CultureInfo.InvariantCulture)}" stroke="{stroke}" stroke-width="{strokeWidth.ToString("0.###", CultureInfo.InvariantCulture)}" />""");
    }

    private static string FormatSvgPoint(
        SolverPoint point,
        SvgBounds bounds,
        double scale,
        double offsetX,
        double offsetY)
    {
        var transformed = Transform(point, bounds, scale, offsetX, offsetY);
        return $"{transformed.X.ToString("0.###", CultureInfo.InvariantCulture)},{transformed.Y.ToString("0.###", CultureInfo.InvariantCulture)}";
    }

    private static SvgPoint Transform(SolverPoint point, SvgBounds bounds, double scale, double offsetX, double offsetY)
    {
        return new SvgPoint(
            offsetX + ((point.X - bounds.MinX) * scale),
            offsetY + ((bounds.MaxY - point.Y) * scale));
    }

    private static SvgBounds ComputeBounds(IReadOnlyCollection<SolverFace> faces)
    {
        if (faces.Count == 0)
        {
            return new SvgBounds(-1.0, 1.0, -1.0, 1.0);
        }

        var minX = faces.Min(face => Math.Min(face.Start.X, face.End.X));
        var maxX = faces.Max(face => Math.Max(face.Start.X, face.End.X));
        var minY = faces.Min(face => Math.Min(face.Start.Y, face.End.Y));
        var maxY = faces.Max(face => Math.Max(face.Start.Y, face.End.Y));
        var span = Math.Max(Math.Max(maxX - minX, maxY - minY), 1.0e-9);
        var padding = span * 0.03;
        return new SvgBounds(minX - padding, maxX + padding, minY - padding, maxY + padding);
    }

    private static string EscapeXml(string value)
    {
        return value
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal);
    }

    private readonly record struct SvgBounds(double MinX, double MaxX, double MinY, double MaxY);

    private readonly record struct SvgPoint(double X, double Y);
}
