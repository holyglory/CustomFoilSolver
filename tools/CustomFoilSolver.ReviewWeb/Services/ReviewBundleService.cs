using System.Globalization;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Cartesian;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;
using CustomFoilSolver.Numerics.Export;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Physics;
using CustomFoilSolver.Numerics.Solvers;

namespace CustomFoilSolver.ReviewWeb.Services;

public sealed record ReviewBundleGenerationRequest(
    string CaseId,
    double AngleOfAttackDegrees,
    int? IterationCap,
    string ProfileSourceKind = "library",
    string? GeometryText = null,
    string? GeometryDisplayName = null,
    string? GeometryElementId = null,
    double? PhysicalChordMillimeters = null,
    string MediumKind = "air",
    double? SpeedMetersPerSecond = null,
    string PressureInputKind = "static-pressure",
    double? StaticPressurePascal = null,
    double? AltitudeAboveMeanSeaLevelMeters = null,
    double? StaticTemperatureCelsius = null,
    string SolverModelKind = "standard-k-omega",
    double? AngleOfAttackEndDegrees = null,
    int? AngleOfAttackStepCount = null,
    int? TargetSurfacePointsPerBody = null,
    int? MaximumBackgroundIntervalsPerAxis = null,
    double? GlobalTargetCellSizeInReferenceChords = null,
    int? MaximumLocalRefinementDepth = null,
    int? WallLayerCount = null,
    double? LayerGrowthFactor = null,
    double? WakeLengthInReferenceChords = null,
    double? WakeHalfWidthInReferenceChords = null,
    IReadOnlyList<MeshDistanceRefinementBand>? BoundaryLayerRefinementBands = null,
    IReadOnlyList<MeshDistanceRefinementBand>? WakeRefinementBands = null,
    double? WakeSpreadAngleDegrees = null,
    double? WakeAngleOfAttackMinimumDegrees = null,
    double? WakeAngleOfAttackMaximumDegrees = null,
    double? FarfieldRadiusInReferenceChords = null,
    double? UpstreamFarfieldExtentInReferenceChords = null,
    double? DownstreamFarfieldExtentInReferenceChords = null,
    double? LateralFarfieldExtentInReferenceChords = null,
    double? NearBodyRefinementBandThicknessInReferenceChords = null,
    double? NearBodyTargetCellSizeInReferenceChords = null,
    double? NearBodyGlobalXAxisBandThicknessInReferenceChords = null,
    double? NearBodyGlobalYAxisBandThicknessInReferenceChords = null,
    double? NearBodyGlobalXAxisTargetCellSizeInReferenceChords = null,
    double? NearBodyGlobalYAxisTargetCellSizeInReferenceChords = null,
    double? BodyIntersectingCellMaximumSizeRatio = null,
    double? LeadingEdgeRefinementRadiusInReferenceChords = null,
    double? TrailingEdgeRefinementRadiusInReferenceChords = null,
    bool MeshPreviewOnly = false,
    bool ForceRegenerate = false);

public sealed record ReviewCatalogCase(
    string CaseId,
    string DisplayName,
    string GeometryCase,
    IReadOnlyList<double> DeclaredAnglesOfAttackDegrees);

public sealed record ReviewLibraryProfile(
    string CaseId,
    string DisplayName,
    string FileName);

public sealed record ReviewCatalogOption(
    string Id,
    string DisplayName,
    string Description);

public sealed record ReviewProfilePreviewPoint(
    double X,
    double Y);

public sealed record ReviewProfilePreviewLoop(
    string ElementId,
    string? SourceName,
    IReadOnlyList<ReviewProfilePreviewPoint> Points);

public sealed record ReviewProfilePreviewDiagnostic(
    string Code,
    string Severity,
    string Message,
    string? ElementId = null,
    string? SourceName = null);

public sealed record ReviewProfilePreviewResponse(
    bool Accepted,
    string CaseId,
    string DisplayName,
    double PhysicalChordMillimeters,
    IReadOnlyList<ReviewProfilePreviewLoop> Loops,
    IReadOnlyList<ReviewProfilePreviewDiagnostic> Diagnostics);

public sealed record ReviewProfileThumbnailResponse(
    string CaseId,
    string DisplayName,
    string SvgDataUrl);

public sealed record ReviewCatalogResponse(
    IReadOnlyList<ReviewCatalogCase> Cases,
    IReadOnlyList<ReviewLibraryProfile> LibraryProfiles,
    IReadOnlyList<ReviewCatalogOption> Mediums,
    IReadOnlyList<ReviewCatalogOption> SolverModels);

public sealed record ReviewBundleListItem(
    string RelativePath,
    string DisplayName,
    long SizeBytes,
    DateTimeOffset LastWriteUtc);

public sealed record ReviewBundleDescriptor(
    string RelativePath,
    string DisplayName,
    string FullPath,
    bool Generated,
    long SizeBytes,
    DateTimeOffset LastWriteUtc);

public sealed class ReviewBundleService
{
    private const int ProfilePreviewSampleCount = 401;

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter(),
        },
    };

    private readonly string repoRoot;
    private readonly string bundleRoot;
    private readonly BenchmarkCatalog benchmarkCatalog = new();
    private readonly SeligAirfoilLibraryService seligAirfoilLibrary;
    private readonly GeometryImporter geometryImporter = new(new SeligParser());
    private readonly SectionMesher sectionMesher = new();
    private readonly AdaptiveCartesianGridRefiner adaptiveCartesianGridRefiner = new();
    private readonly SquareLeafPreviewMeshBuilder squareLeafPreviewMeshBuilder = new();
    private readonly SteadyFlowSolver steadyFlowSolver = new();
    private readonly TurbulentFlowSolver turbulentFlowSolver = new();
    private readonly SolverReviewBundleProjector reviewBundleProjector = new();
    private readonly ILogger<ReviewBundleService> logger;

    private sealed record ConfiguredReviewRun(
        string CaseId,
        string DisplayName,
        GeometryImportRequest GeometryRequest,
        MeshGenerationPreset MeshPreset,
        MeshGenerationOverrides? MeshOverrides,
        MeshOperatingPointHint MeshOperatingPointHint,
        WorkingMediumDefinition Medium,
        FreestreamDefinition Freestream,
        SolverReviewReferencePoint? ReferencePoint,
        TurbulenceModelKind ModelKind,
        TurbulentFlowSolverOptions SolverOptions);

    public ReviewBundleService(
        IWebHostEnvironment environment,
        ILogger<ReviewBundleService> logger,
        SeligAirfoilLibraryService seligAirfoilLibrary)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(seligAirfoilLibrary);

        this.logger = logger;
        this.seligAirfoilLibrary = seligAirfoilLibrary;
        repoRoot = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "..", ".."));
        bundleRoot = Path.Combine(repoRoot, "artifacts", "review-bundles");
        Directory.CreateDirectory(bundleRoot);
    }

    public ReviewCatalogResponse GetCatalog()
    {
        var cases = benchmarkCatalog.LoadCases()
            .OrderBy(caseDefinition => caseDefinition.DisplayName, StringComparer.Ordinal)
            .Select(caseDefinition => new ReviewCatalogCase(
                caseDefinition.CaseId,
                caseDefinition.DisplayName,
                caseDefinition.GeometryCase,
                caseDefinition.AnglesOfAttackDegrees
                    .Order()
                    .ToArray()))
            .ToArray();
        var libraryProfiles = seligAirfoilLibrary.GetEntries()
            .Select(entry => new ReviewLibraryProfile(
                entry.CaseId,
                entry.DisplayName,
                entry.FileName))
            .ToArray();
        ReviewCatalogOption[] mediums =
        [
            new ReviewCatalogOption("air", "Air", "Ideal-gas air with ISA pressure/temperature support."),
            new ReviewCatalogOption("oxygen", "Oxygen", "Ideal-gas oxygen with temperature-dependent viscosity."),
            new ReviewCatalogOption("carbon-dioxide", "Carbon Dioxide", "Ideal-gas CO2 with temperature-dependent viscosity."),
            new ReviewCatalogOption("water", "Water", "Liquid water with room-temperature reference properties."),
            new ReviewCatalogOption("seawater", "Seawater", "Liquid seawater with nominal marine properties."),
            new ReviewCatalogOption("ethanol", "Ethanol", "Liquid ethanol with nominal room-temperature properties."),
            new ReviewCatalogOption("glycerin", "Glycerin", "High-viscosity liquid glycerin with nominal room-temperature properties."),
            new ReviewCatalogOption("kerosene", "Kerosene", "Liquid kerosene/jet-fuel proxy with nominal room-temperature properties."),
            new ReviewCatalogOption("nitrogen", "Nitrogen", "Ideal-gas nitrogen with Sutherland viscosity."),
            new ReviewCatalogOption("helium", "Helium", "Ideal-gas helium with reference transport properties."),
            new ReviewCatalogOption("argon", "Argon", "Ideal-gas argon with nominal transport properties."),
            new ReviewCatalogOption("hydrogen", "Hydrogen", "Ideal-gas hydrogen with nominal transport properties."),
            new ReviewCatalogOption("methane", "Methane", "Ideal-gas methane with nominal transport properties."),
            new ReviewCatalogOption("steam", "Steam", "Water vapor with nominal ideal-gas transport properties."),
        ];
        ReviewCatalogOption[] solverModels =
        [
            new ReviewCatalogOption("standard-k-omega", "k-Omega", "Baseline Wilcox-style k-omega turbulence model."),
            new ReviewCatalogOption("sst-k-omega", "SST k-Omega", "Menter SST k-omega turbulence model."),
        ];

        return new ReviewCatalogResponse(cases, libraryProfiles, mediums, solverModels);
    }

    public ReviewProfileThumbnailResponse BuildLibraryThumbnail(string caseId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        var entry = seligAirfoilLibrary.GetEntry(caseId);
        var geometry = geometryImporter.Import(new GeometryImportRequest(
            physicalReferenceChord: 1.0,
            [new GeometryElementInput("main", seligAirfoilLibrary.GetCoordinateText(caseId), entry.FileName)],
            sectionName: entry.DisplayName));
        if (!geometry.Accepted || geometry.Geometry is null)
        {
            throw new InvalidOperationException($"Unable to build a preview thumbnail for '{entry.DisplayName}'.");
        }

        var loops = geometry.Geometry.Elements
            .Select(element => element.CanonicalLoop.Select(point => (point.X, point.Y)).ToArray())
            .Where(loop => loop.Length > 1)
            .ToArray();
        var svgMarkup = BuildThumbnailSvg(loops);
        return new ReviewProfileThumbnailResponse(
            entry.CaseId,
            entry.DisplayName,
            $"data:image/svg+xml;utf8,{Uri.EscapeDataString(svgMarkup)}");
    }

    public ReviewProfilePreviewResponse BuildProfilePreview(ReviewBundleGenerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var normalizedRequest = ApplyDefaultRequestValues(request);
        var geometryRequest = ResolveGeometryRequest(normalizedRequest, out var resolvedCaseId, out var resolvedDisplayName);
        var geometryResult = geometryImporter.Import(geometryRequest);
        var loops = geometryResult.Geometry?.Elements
            .Select(element => new ReviewProfilePreviewLoop(
                element.ElementId,
                element.SourceName,
                ResamplePreviewLoop(element.CanonicalLoop, ProfilePreviewSampleCount)))
            .ToArray()
            ?? [];
        var diagnostics = geometryResult.Diagnostics.Events
            .Concat(geometryResult.Diagnostics.Errors)
            .Select(diagnostic => new ReviewProfilePreviewDiagnostic(
                diagnostic.Code,
                diagnostic.Severity.ToString(),
                diagnostic.Message,
                diagnostic.ElementId,
                diagnostic.SourceName))
            .ToArray();

        return new ReviewProfilePreviewResponse(
            geometryResult.Accepted && geometryResult.Geometry is not null,
            resolvedCaseId,
            resolvedDisplayName,
            geometryRequest.PhysicalReferenceChord * 1_000.0,
            loops,
            diagnostics);
    }

    public Task<IReadOnlyList<ReviewBundleListItem>> ListBundlesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var items = Directory.Exists(bundleRoot)
            ? Directory.EnumerateFiles(bundleRoot, "review-bundle.json", SearchOption.AllDirectories)
                .Select(path => new FileInfo(path))
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Select(file => new ReviewBundleListItem(
                    ToRelativePath(file.FullName),
                    FormatBundleListDisplayName(file.FullName),
                    file.Length,
                    file.LastWriteTimeUtc))
                .ToArray()
            : [];

        return Task.FromResult<IReadOnlyList<ReviewBundleListItem>>(items);
    }

    public bool TryResolveBundlePath(string relativePath, out string fullPath, out string error)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            fullPath = string.Empty;
            error = "Bundle path is required.";
            return false;
        }

        var candidatePath = Path.GetFullPath(Path.Combine(bundleRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        if (!candidatePath.StartsWith(bundleRoot, StringComparison.OrdinalIgnoreCase))
        {
            fullPath = string.Empty;
            error = "Bundle path must stay inside the review-bundle artifacts directory.";
            return false;
        }

        if (!File.Exists(candidatePath))
        {
            fullPath = string.Empty;
            error = $"Bundle '{relativePath}' was not found.";
            return false;
        }

        fullPath = candidatePath;
        error = string.Empty;
        return true;
    }

    public async Task<ReviewBundleDescriptor> GenerateBenchmarkBundleAsync(
        ReviewBundleGenerationRequest request,
        CancellationToken cancellationToken,
        IProgress<ReviewGenerationProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        var normalizedRequest = ApplyDefaultRequestValues(request);
        var run = ResolveConfiguredRun(normalizedRequest);
        ReportProgress(progress, 0.02, "Case Setup", $"Preparing rebuild inputs for {run.DisplayName}.");

        var bundleDirectory = Path.Combine(
            bundleRoot,
            SanitizeSegment(run.CaseId),
            $"alpha-{FormatToken(normalizedRequest.AngleOfAttackDegrees)}",
            CreateVariantToken(normalizedRequest));
        Directory.CreateDirectory(bundleDirectory);

        var bundlePath = Path.Combine(bundleDirectory, "review-bundle.json");
        if (!normalizedRequest.ForceRegenerate && File.Exists(bundlePath))
        {
            var existing = new FileInfo(bundlePath);
            return new ReviewBundleDescriptor(
                ToRelativePath(bundlePath),
                run.DisplayName,
                bundlePath,
                Generated: false,
                existing.Length,
                existing.LastWriteTimeUtc);
        }

        return await GenerateConfiguredBundleAsync(bundlePath, run, normalizedRequest, cancellationToken, progress);
    }

    private ReviewBundleGenerationRequest ApplyDefaultRequestValues(ReviewBundleGenerationRequest request)
    {
        var normalizedCaseId = string.IsNullOrWhiteSpace(request.CaseId)
            ? "custom-profile"
            : request.CaseId.Trim();
        var normalizedDisplayName = string.IsNullOrWhiteSpace(request.GeometryDisplayName)
            ? null
            : request.GeometryDisplayName.Trim();
        var normalizedGeometryElementId = string.IsNullOrWhiteSpace(request.GeometryElementId)
            ? null
            : request.GeometryElementId.Trim();
        var normalizedProfileSourceKind = string.IsNullOrWhiteSpace(request.ProfileSourceKind)
            ? "library"
            : request.ProfileSourceKind.Trim().ToLowerInvariant();
        var normalizedPressureInputKind = string.IsNullOrWhiteSpace(request.PressureInputKind)
            ? "static-pressure"
            : request.PressureInputKind.Trim().ToLowerInvariant();
        var normalizedMediumKind = string.IsNullOrWhiteSpace(request.MediumKind)
            ? "air"
            : request.MediumKind.Trim().ToLowerInvariant();
        var normalizedSolverModelKind = string.IsNullOrWhiteSpace(request.SolverModelKind)
            ? "standard-k-omega"
            : request.SolverModelKind.Trim().ToLowerInvariant();
        var sweepStepCount = request.AngleOfAttackStepCount is > 1
            ? request.AngleOfAttackStepCount.Value
            : 1;
        var sweepEndAngle = request.AngleOfAttackEndDegrees ?? request.AngleOfAttackDegrees;

        return request with
        {
            CaseId = normalizedCaseId,
            ProfileSourceKind = normalizedProfileSourceKind,
            GeometryDisplayName = normalizedDisplayName,
            GeometryElementId = normalizedGeometryElementId,
            PhysicalChordMillimeters = request.PhysicalChordMillimeters ?? 1_000.0,
            MediumKind = normalizedMediumKind,
            SpeedMetersPerSecond = request.SpeedMetersPerSecond ?? 35.0,
            PressureInputKind = normalizedPressureInputKind,
            StaticPressurePascal = request.StaticPressurePascal ?? 101_325.0,
            AltitudeAboveMeanSeaLevelMeters = request.AltitudeAboveMeanSeaLevelMeters ?? 0.0,
            StaticTemperatureCelsius = request.StaticTemperatureCelsius ?? 15.0,
            SolverModelKind = normalizedSolverModelKind,
            AngleOfAttackEndDegrees = sweepEndAngle,
            AngleOfAttackStepCount = sweepStepCount,
            TargetSurfacePointsPerBody = request.TargetSurfacePointsPerBody ?? 300,
            MaximumBackgroundIntervalsPerAxis = request.MaximumBackgroundIntervalsPerAxis ?? 56,
            GlobalTargetCellSizeInReferenceChords = request.GlobalTargetCellSizeInReferenceChords ?? 0.16,
            MaximumLocalRefinementDepth = request.MaximumLocalRefinementDepth ?? 5,
            WallLayerCount = request.WallLayerCount ?? 16,
            LayerGrowthFactor = request.LayerGrowthFactor ?? 1.15,
            WakeLengthInReferenceChords = request.WakeLengthInReferenceChords ?? 4.5,
            WakeHalfWidthInReferenceChords = request.WakeHalfWidthInReferenceChords ?? 0.12,
            BoundaryLayerRefinementBands = request.BoundaryLayerRefinementBands ?? [
                new MeshDistanceRefinementBand(0.015, 5),
                new MeshDistanceRefinementBand(0.05, 4),
                new MeshDistanceRefinementBand(0.12, 3),
            ],
            WakeRefinementBands = request.WakeRefinementBands ?? [
                new MeshDistanceRefinementBand(1.3, 4),
                new MeshDistanceRefinementBand(2.0, 3),
                new MeshDistanceRefinementBand(4.5, 2),
            ],
            WakeSpreadAngleDegrees = request.WakeSpreadAngleDegrees ?? 6.0,
            WakeAngleOfAttackMinimumDegrees = request.WakeAngleOfAttackMinimumDegrees ?? Math.Min(request.AngleOfAttackDegrees, sweepEndAngle),
            WakeAngleOfAttackMaximumDegrees = request.WakeAngleOfAttackMaximumDegrees ?? Math.Max(request.AngleOfAttackDegrees, sweepEndAngle),
            FarfieldRadiusInReferenceChords = request.FarfieldRadiusInReferenceChords ?? 6.0,
            UpstreamFarfieldExtentInReferenceChords = request.UpstreamFarfieldExtentInReferenceChords ?? 0.5,
            DownstreamFarfieldExtentInReferenceChords = request.DownstreamFarfieldExtentInReferenceChords ?? 3.0,
            LateralFarfieldExtentInReferenceChords = request.LateralFarfieldExtentInReferenceChords ?? 2.5,
            NearBodyRefinementBandThicknessInReferenceChords = request.NearBodyRefinementBandThicknessInReferenceChords ?? 0.16,
            NearBodyTargetCellSizeInReferenceChords = request.NearBodyTargetCellSizeInReferenceChords ?? 0.006,
            NearBodyGlobalXAxisBandThicknessInReferenceChords = request.NearBodyGlobalXAxisBandThicknessInReferenceChords ?? 0.22,
            NearBodyGlobalYAxisBandThicknessInReferenceChords = request.NearBodyGlobalYAxisBandThicknessInReferenceChords ?? 0.14,
            NearBodyGlobalXAxisTargetCellSizeInReferenceChords = request.NearBodyGlobalXAxisTargetCellSizeInReferenceChords ?? 0.014,
            NearBodyGlobalYAxisTargetCellSizeInReferenceChords = request.NearBodyGlobalYAxisTargetCellSizeInReferenceChords ?? 0.009,
            BodyIntersectingCellMaximumSizeRatio = request.BodyIntersectingCellMaximumSizeRatio ?? 1.25,
            LeadingEdgeRefinementRadiusInReferenceChords = request.LeadingEdgeRefinementRadiusInReferenceChords ?? 0.055,
            TrailingEdgeRefinementRadiusInReferenceChords = request.TrailingEdgeRefinementRadiusInReferenceChords ?? 0.03,
        };
    }

    private ConfiguredReviewRun ResolveConfiguredRun(ReviewBundleGenerationRequest request)
    {
        var geometryRequest = ResolveGeometryRequest(request, out var resolvedCaseId, out var resolvedDisplayName);
        var medium = ResolveMediumDefinition(request, geometryRequest.PhysicalReferenceChord, request.SpeedMetersPerSecond ?? 35.0);
        var speedMetersPerSecond = request.SpeedMetersPerSecond ?? 35.0;
        var freestream = new FreestreamDefinition(speedMetersPerSecond, request.AngleOfAttackDegrees);
        var referencePoint = ResolveReferencePoint(request, resolvedCaseId);
        var reynoldsNumber = medium.DensityKilogramsPerCubicMeter
            * speedMetersPerSecond
            * geometryRequest.PhysicalReferenceChord
            / medium.DynamicViscosityPascalSeconds;
        var meshOperatingPointHint = new MeshOperatingPointHint(
            reynoldsNumber,
            TargetWallYPlus: 1.0,
            Notes: $"Review web request for {resolvedDisplayName}.");

        return new ConfiguredReviewRun(
            resolvedCaseId,
            resolvedDisplayName,
            geometryRequest,
            MeshGenerationPreset.SolverDefault,
            MergeMeshOverrides(null, request),
            meshOperatingPointHint,
            medium,
            freestream,
            referencePoint,
            ResolveModelKind(request.SolverModelKind),
            new TurbulentFlowSolverOptions(
                IterationCount: request.IterationCap ?? 3,
                RelaxationFactor: null,
                WarmStartIterations: 1));
    }

    private GeometryImportRequest ResolveGeometryRequest(
        ReviewBundleGenerationRequest request,
        out string resolvedCaseId,
        out string resolvedDisplayName)
    {
        var physicalReferenceChord = (request.PhysicalChordMillimeters ?? 1_000.0) / 1_000.0;
        if (!(physicalReferenceChord > 0.0) || !double.IsFinite(physicalReferenceChord))
        {
            throw new InvalidOperationException("Physical chord must be finite and positive.");
        }

        if (string.Equals(request.ProfileSourceKind, "library", StringComparison.OrdinalIgnoreCase))
        {
            if (TryGetBenchmarkCase(request.CaseId, out var benchmarkCase))
            {
                var baseRequest = benchmarkCatalog.CreateGeometryRequest(benchmarkCase!);
                resolvedCaseId = benchmarkCase!.CaseId;
                resolvedDisplayName = request.GeometryDisplayName ?? benchmarkCase.DisplayName;
                return new GeometryImportRequest(
                    physicalReferenceChord,
                    baseRequest.Elements,
                    baseRequest.InputFormat,
                    baseRequest.FrameHint,
                    resolvedDisplayName);
            }

            var entry = seligAirfoilLibrary.GetEntry(request.CaseId);
            resolvedCaseId = entry.CaseId;
            resolvedDisplayName = request.GeometryDisplayName ?? entry.DisplayName;
            return new GeometryImportRequest(
                physicalReferenceChord,
                [new GeometryElementInput(request.GeometryElementId ?? "main", seligAirfoilLibrary.GetCoordinateText(entry.CaseId), entry.FileName)],
                sectionName: resolvedDisplayName);
        }

        if (string.IsNullOrWhiteSpace(request.GeometryText))
        {
            throw new InvalidOperationException("Custom profile text is required when the profile source is not the library.");
        }

        resolvedDisplayName = request.GeometryDisplayName ?? "Custom Profile";
        resolvedCaseId = string.IsNullOrWhiteSpace(request.CaseId)
            ? "custom-profile"
            : request.CaseId.Trim();
        var elementId = request.GeometryElementId ?? "main";
        return new GeometryImportRequest(
            physicalReferenceChord,
            [new GeometryElementInput(elementId, request.GeometryText, resolvedDisplayName)],
            sectionName: resolvedDisplayName);
    }

    private async Task<ReviewBundleDescriptor> GenerateConfiguredBundleAsync(
        string bundlePath,
        ConfiguredReviewRun run,
        ReviewBundleGenerationRequest request,
        CancellationToken cancellationToken,
        IProgress<ReviewGenerationProgress>? progress)
    {
        logger.LogInformation(
            "Generating review bundle for {DisplayName} at alpha {Alpha} into {BundlePath}.",
            run.DisplayName,
            request.AngleOfAttackDegrees,
            bundlePath);
        var stopwatch = Stopwatch.StartNew();

        var geometryResult = geometryImporter.Import(run.GeometryRequest);
        if (!geometryResult.Accepted || geometryResult.Geometry is null)
        {
            throw new InvalidOperationException($"Geometry import failed for '{run.DisplayName}'.");
        }

        ReportProgress(progress, 0.08, "Geometry Import", $"Imported geometry for {run.DisplayName}.");

        if (request.MeshPreviewOnly)
        {
            return await GenerateSquarePreviewBundleAsync(
                bundlePath,
                run.DisplayName,
                run.CaseId,
                request.AngleOfAttackDegrees,
                geometryResult.Geometry,
                run.MeshPreset,
                run.MeshOverrides,
                run.MeshOperatingPointHint,
                cancellationToken,
                progress);
        }

        var meshResult = sectionMesher.Generate(
            new MeshGenerationRequest(
                geometryResult.Geometry,
                run.MeshPreset,
                run.MeshOverrides,
                run.MeshOperatingPointHint,
                request.AngleOfAttackDegrees),
            cancellationToken,
            RelayMeshProgress(progress, 0.14, 0.84));
        if (meshResult.Mesh is null)
        {
            var detail = FormatMeshFailure(meshResult);
            logger.LogWarning("Review mesh generation failed: {Detail}", detail);
            throw new InvalidOperationException($"Mesh generation failed for '{run.DisplayName}': {detail}");
        }

        ReportProgress(
            progress,
            0.85,
            "Mesh Ready",
            $"Meshing finished with {meshResult.Mesh.Cells.Count} cells and {meshResult.Mesh.Faces.Count} faces.",
            meshResult.Mesh.Cells.Count);

        var preflight = SimulationCase.TryCreate(meshResult.Mesh, run.Medium, run.Freestream);
        if (!preflight.Accepted || preflight.Case is null)
        {
            throw new InvalidOperationException($"Simulation-case preflight failed for '{run.DisplayName}'.");
        }

        ReportProgress(progress, 0.88, "Simulation Setup", "Building the control-volume topology.", meshResult.Mesh.Cells.Count);
        var topology = ControlVolumeMesh.FromSolverMesh(meshResult.Mesh, cancellationToken);

        ReportProgress(progress, 0.93, "Warm Start", "Running the steady warm-start before the turbulent solve.", meshResult.Mesh.Cells.Count);
        _ = steadyFlowSolver.Run(
            preflight.Case,
            topology,
            new SteadyFlowSolverOptions(
                IterationCount: Math.Max(run.SolverOptions.WarmStartIterations, 1),
                RelaxationFactor: LowMachFlowModel.Phase3Baseline.DefaultRelaxationFactor),
            cancellationToken);

        ReportProgress(progress, 0.97, "Flow Solve", "Running the CFD solve.", meshResult.Mesh.Cells.Count);
        var solveState = turbulentFlowSolver.Run(
            TurbulentRunRequest.Create(preflight.Case, run.ModelKind),
            topology,
            run.SolverOptions,
            cancellationToken);
        var outputs = turbulentFlowSolver.CreateSingleRunResult(solveState);

        var bundle = reviewBundleProjector.Project(
            solveState,
            outputs,
            referencePoint: run.ReferencePoint,
            caseId: run.CaseId,
            displayName: run.DisplayName);
        await File.WriteAllTextAsync(
            bundlePath,
            JsonSerializer.Serialize(bundle, SerializerOptions),
            cancellationToken);
        ReportProgress(progress, 1.0, "Complete", $"The bundle is ready for {run.DisplayName}.", meshResult.Mesh.Cells.Count);
        logger.LogInformation("Completed review bundle generation in {ElapsedMs} ms.", stopwatch.ElapsedMilliseconds);

        var fileInfo = new FileInfo(bundlePath);
        return new ReviewBundleDescriptor(
            ToRelativePath(bundlePath),
            run.DisplayName,
            bundlePath,
            Generated: true,
            fileInfo.Length,
            fileInfo.LastWriteTimeUtc);
    }

    private static TurbulenceModelKind ResolveModelKind(string solverModelKind)
    {
        return solverModelKind.Trim().ToLowerInvariant() switch
        {
            "standard-k-omega" => TurbulenceModelKind.StandardKOmega,
            "sst-k-omega" => TurbulenceModelKind.SstKOmega,
            _ => throw new InvalidOperationException($"Unsupported solver model '{solverModelKind}'."),
        };
    }

    private static WorkingMediumDefinition ResolveMediumDefinition(
        ReviewBundleGenerationRequest request,
        double referenceChordMeters,
        double speedMetersPerSecond)
    {
        var mediumKind = request.MediumKind.Trim().ToLowerInvariant();
        var staticTemperatureKelvin = (request.StaticTemperatureCelsius ?? 15.0) + 273.15;
        if (!(staticTemperatureKelvin > 0.0) || !double.IsFinite(staticTemperatureKelvin))
        {
            throw new InvalidOperationException("Static temperature must be finite and above absolute zero.");
        }

        var pressure = request.PressureInputKind == "altitude"
            ? ResolveIsaPressurePascal(request.AltitudeAboveMeanSeaLevelMeters ?? 0.0)
            : request.StaticPressurePascal ?? 101_325.0;

        if (mediumKind is "water" or "seawater" or "ethanol" or "glycerin" or "kerosene")
        {
            var (mediumName, density, dynamicViscosity, speedOfSound) = mediumKind switch
            {
                "water" => ("Water", 997.0, 8.9e-4, 1_480.0),
                "seawater" => ("Seawater", 1_025.0, 1.08e-3, 1_530.0),
                "ethanol" => ("Ethanol", 789.0, 1.074e-3, 1_160.0),
                "glycerin" => ("Glycerin", 1_261.0, 1.49, 1_900.0),
                "kerosene" => ("Kerosene", 810.0, 1.64e-3, 1_320.0),
                _ => throw new InvalidOperationException($"Unsupported liquid medium '{request.MediumKind}'."),
            };
            var reynoldsNumber = density * speedMetersPerSecond * referenceChordMeters / dynamicViscosity;
            var machNumber = speedMetersPerSecond / speedOfSound;
            return WorkingMediumDefinition.Custom(mediumName, density, dynamicViscosity, speedOfSound)
                .WithThermodynamicState(
                    new WorkingMediumThermodynamicState(
                        pressure,
                        staticTemperatureKelvin,
                        density,
                        dynamicViscosity,
                        speedOfSound,
                        reynoldsNumber,
                        machNumber,
                        $"ReviewWeb liquid reference state for {mediumName}."));
        }

        var (name, specificGasConstant, heatCapacityRatio, viscosityReference, viscosityReferenceTemperature, sutherlandConstant) = mediumKind switch
        {
            "air" => ("Air", 287.05287, 1.4, 1.716e-5, 273.15, 111.0),
            "oxygen" => ("Oxygen", 259.84, 1.4, 2.07e-5, 300.0, 127.0),
            "carbon-dioxide" => ("Carbon Dioxide", 188.92, 1.289, 1.37e-5, 293.15, 222.0),
            "nitrogen" => ("Nitrogen", 296.8, 1.4, 1.663e-5, 300.0, 111.0),
            "helium" => ("Helium", 2_077.1, 1.6666666666666667, 1.865e-5, 273.15, 79.4),
            "argon" => ("Argon", 208.13, 1.667, 2.23e-5, 273.15, 144.0),
            "hydrogen" => ("Hydrogen", 4_124.0, 1.41, 8.76e-6, 273.15, 72.0),
            "methane" => ("Methane", 518.3, 1.31, 1.10e-5, 273.15, 170.0),
            "steam" => ("Steam", 461.5, 1.33, 1.12e-5, 350.0, 1_064.0),
            _ => throw new InvalidOperationException($"Unsupported medium '{request.MediumKind}'."),
        };
        var densityKilogramsPerCubicMeter = pressure / (specificGasConstant * staticTemperatureKelvin);
        var dynamicViscosityPascalSeconds = viscosityReference
            * Math.Pow(staticTemperatureKelvin / viscosityReferenceTemperature, 1.5)
            * ((viscosityReferenceTemperature + sutherlandConstant) / (staticTemperatureKelvin + sutherlandConstant));
        var speedOfSoundMetersPerSecond = Math.Sqrt(heatCapacityRatio * specificGasConstant * staticTemperatureKelvin);
        var reynoldsNumberComputed = densityKilogramsPerCubicMeter
            * speedMetersPerSecond
            * referenceChordMeters
            / dynamicViscosityPascalSeconds;
        var machNumberComputed = speedMetersPerSecond / speedOfSoundMetersPerSecond;

        return WorkingMediumDefinition.Custom(name, densityKilogramsPerCubicMeter, dynamicViscosityPascalSeconds, speedOfSoundMetersPerSecond)
            .WithThermodynamicState(
                new WorkingMediumThermodynamicState(
                    pressure,
                    staticTemperatureKelvin,
                    densityKilogramsPerCubicMeter,
                    dynamicViscosityPascalSeconds,
                    speedOfSoundMetersPerSecond,
                    reynoldsNumberComputed,
                    machNumberComputed,
                    $"ReviewWeb ideal-gas state for {name}."));
    }

    private SolverReviewReferencePoint? ResolveReferencePoint(
        ReviewBundleGenerationRequest request,
        string resolvedCaseId)
    {
        if (!string.Equals(request.ProfileSourceKind, "library", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!TryGetBenchmarkCase(resolvedCaseId, out var benchmarkCase))
        {
            return null;
        }

        var referenceData = benchmarkCatalog.LoadReferenceData(benchmarkCase!);
        var referencePoint = referenceData.Points.FirstOrDefault(
            point => Math.Abs(point.AngleOfAttackDegrees - request.AngleOfAttackDegrees) <= 1.0e-9);
        if (referencePoint is null)
        {
            return null;
        }

        return new SolverReviewReferencePoint(
            referencePoint.AngleOfAttackDegrees,
            referencePoint.ExpectedRuntimeStatus.ToString(),
            referencePoint.Lift,
            referencePoint.Drag,
            referencePoint.Cx,
            referencePoint.Cy,
            referencePoint.Notes);
    }

    private bool TryGetBenchmarkCase(string caseId, out BenchmarkCaseDefinition? benchmarkCase)
    {
        benchmarkCase = benchmarkCatalog.LoadCases()
            .FirstOrDefault(candidate => string.Equals(candidate.CaseId, caseId, StringComparison.Ordinal));
        return benchmarkCase is not null;
    }

    private static double ResolveIsaPressurePascal(double altitudeAboveMeanSeaLevelMeters)
    {
        if (!double.IsFinite(altitudeAboveMeanSeaLevelMeters))
        {
            throw new InvalidOperationException("Altitude above MSL must be finite.");
        }

        var clampedAltitude = Math.Max(0.0, altitudeAboveMeanSeaLevelMeters);
        const double seaLevelPressure = 101_325.0;
        const double seaLevelTemperature = 288.15;
        const double lapseRate = 0.0065;
        const double gravitationalAcceleration = 9.80665;
        const double gasConstantAir = 287.05287;
        var baseTerm = 1.0 - ((lapseRate * clampedAltitude) / seaLevelTemperature);
        return seaLevelPressure * Math.Pow(baseTerm, gravitationalAcceleration / (gasConstantAir * lapseRate));
    }

    private async Task<ReviewBundleDescriptor> GenerateQuickNaca0012BundleAsync(
        ReviewBundleGenerationRequest request,
        CancellationToken cancellationToken,
        IProgress<ReviewGenerationProgress>? progress = null)
    {
        var bundleDirectory = Path.Combine(
            bundleRoot,
            "naca0012-quick-review",
            $"alpha-{FormatToken(request.AngleOfAttackDegrees)}",
            CreateVariantToken(request));
        Directory.CreateDirectory(bundleDirectory);

        var bundlePath = Path.Combine(bundleDirectory, "review-bundle.json");
        if (!request.ForceRegenerate && File.Exists(bundlePath))
        {
            var existing = new FileInfo(bundlePath);
            return new ReviewBundleDescriptor(
                ToRelativePath(bundlePath),
                "NACA 0012 Quick Review",
                bundlePath,
                Generated: false,
                existing.Length,
                existing.LastWriteTimeUtc);
        }

        var geometryPath = Path.Combine(
            repoRoot,
            "tests",
            "CustomFoilSolver.Geometry.Tests",
            "Fixtures",
            "Geometry",
            "Corpus",
            "naca0012.dat");
        var geometryText = await File.ReadAllTextAsync(geometryPath, cancellationToken);
        var medium = WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air);
        var freestream = new FreestreamDefinition(speedMetersPerSecond: 35.0, angleOfAttackDegrees: request.AngleOfAttackDegrees);
        ReportProgress(progress, 0.05, "Quick Review", "Preparing the built-in NACA 0012 quick-review case.");
        logger.LogInformation("Generating quick NACA0012 review bundle at alpha {Alpha} into {BundlePath}.", request.AngleOfAttackDegrees, bundlePath);
        var stopwatch = Stopwatch.StartNew();
        var referenceChord = 1.0;
        var referenceReynoldsNumber = medium.DensityKilogramsPerCubicMeter
            * freestream.SpeedMetersPerSecond
            * referenceChord
            / medium.DynamicViscosityPascalSeconds;
        var meshOverrides = MergeMeshOverrides(
            baseOverrides: null,
            request with
            {
                TargetSurfacePointsPerBody = request.TargetSurfacePointsPerBody ?? 300,
                MaximumBackgroundIntervalsPerAxis = request.MaximumBackgroundIntervalsPerAxis ?? 56,
                GlobalTargetCellSizeInReferenceChords = request.GlobalTargetCellSizeInReferenceChords ?? 0.16,
                MaximumLocalRefinementDepth = request.MaximumLocalRefinementDepth ?? 5,
                WakeLengthInReferenceChords = request.WakeLengthInReferenceChords ?? 4.5,
                WakeHalfWidthInReferenceChords = request.WakeHalfWidthInReferenceChords ?? 0.12,
                BoundaryLayerRefinementBands = request.BoundaryLayerRefinementBands ?? [
                    new MeshDistanceRefinementBand(0.015, 5),
                    new MeshDistanceRefinementBand(0.05, 4),
                    new MeshDistanceRefinementBand(0.12, 3),
                ],
                WakeRefinementBands = request.WakeRefinementBands ?? [
                    new MeshDistanceRefinementBand(1.3, 4),
                    new MeshDistanceRefinementBand(2.0, 3),
                    new MeshDistanceRefinementBand(4.5, 2),
                ],
                WakeSpreadAngleDegrees = request.WakeSpreadAngleDegrees ?? 6.0,
                WakeAngleOfAttackMinimumDegrees = request.WakeAngleOfAttackMinimumDegrees ?? request.AngleOfAttackDegrees,
                WakeAngleOfAttackMaximumDegrees = request.WakeAngleOfAttackMaximumDegrees ?? request.AngleOfAttackDegrees,
                FarfieldRadiusInReferenceChords = request.FarfieldRadiusInReferenceChords ?? 6.0,
                UpstreamFarfieldExtentInReferenceChords = request.UpstreamFarfieldExtentInReferenceChords ?? 0.5,
                DownstreamFarfieldExtentInReferenceChords = request.DownstreamFarfieldExtentInReferenceChords ?? 3.0,
                LateralFarfieldExtentInReferenceChords = request.LateralFarfieldExtentInReferenceChords ?? 2.5,
                WallLayerCount = request.WallLayerCount ?? 16,
                LayerGrowthFactor = request.LayerGrowthFactor ?? 1.15,
                NearBodyRefinementBandThicknessInReferenceChords = request.NearBodyRefinementBandThicknessInReferenceChords ?? 0.16,
                NearBodyTargetCellSizeInReferenceChords = request.NearBodyTargetCellSizeInReferenceChords ?? 0.006,
                NearBodyGlobalXAxisBandThicknessInReferenceChords = request.NearBodyGlobalXAxisBandThicknessInReferenceChords ?? 0.22,
                NearBodyGlobalYAxisBandThicknessInReferenceChords = request.NearBodyGlobalYAxisBandThicknessInReferenceChords ?? 0.14,
                NearBodyGlobalXAxisTargetCellSizeInReferenceChords = request.NearBodyGlobalXAxisTargetCellSizeInReferenceChords ?? 0.014,
                NearBodyGlobalYAxisTargetCellSizeInReferenceChords = request.NearBodyGlobalYAxisTargetCellSizeInReferenceChords ?? 0.009,
                BodyIntersectingCellMaximumSizeRatio = request.BodyIntersectingCellMaximumSizeRatio ?? 1.25,
                LeadingEdgeRefinementRadiusInReferenceChords = request.LeadingEdgeRefinementRadiusInReferenceChords ?? 0.055,
                TrailingEdgeRefinementRadiusInReferenceChords = request.TrailingEdgeRefinementRadiusInReferenceChords ?? 0.03,
            });
        var operatingPointHint = new MeshOperatingPointHint(
            referenceReynoldsNumber,
            TargetWallYPlus: 1.0,
            Notes: "Quick interactive NACA 0012 review bundle.");

        var geometryResult = geometryImporter.Import(
            new GeometryImportRequest(
                physicalReferenceChord: referenceChord,
                [new GeometryElementInput("main", geometryText, "naca0012.dat")],
                sectionName: "NACA 0012 Quick Review"));
        if (!geometryResult.Accepted || geometryResult.Geometry is null)
        {
            throw new InvalidOperationException("Quick-review geometry import failed for NACA 0012.");
        }
        ReportProgress(progress, 0.09, "Geometry Import", "Imported the NACA 0012 profile.");
        logger.LogInformation("Imported quick-review geometry in {ElapsedMs} ms.", stopwatch.ElapsedMilliseconds);
        if (request.MeshPreviewOnly)
        {
            return await GenerateSquarePreviewBundleAsync(
                bundlePath,
                "NACA 0012 Quick Review",
                "naca0012-quick-review",
                request.AngleOfAttackDegrees,
                geometryResult.Geometry,
                MeshGenerationPreset.SolverDefault,
                meshOverrides,
                operatingPointHint,
                cancellationToken,
                progress);
        }

        var meshResult = sectionMesher.Generate(
            new MeshGenerationRequest(
                geometryResult.Geometry,
                MeshGenerationPreset.SolverDefault,
                meshOverrides,
                operatingPointHint,
                request.AngleOfAttackDegrees),
            cancellationToken,
            RelayMeshProgress(progress, 0.14, 0.84));
        if (meshResult.Mesh is null)
        {
            var detail = FormatMeshFailure(meshResult);
            logger.LogWarning("Quick-review mesh generation failed: {Detail}", detail);
            throw new InvalidOperationException($"Quick-review mesh generation failed for NACA 0012: {detail}");
        }
        ReportProgress(
            progress,
            0.85,
            "Mesh Ready",
            $"Meshing finished with {meshResult.Mesh.Cells.Count} cells and {meshResult.Mesh.Faces.Count} faces.",
            meshResult.Mesh.Cells.Count);
        logger.LogInformation("Generated quick-review mesh in {ElapsedMs} ms with {CellCount} cells and {FaceCount} faces.", stopwatch.ElapsedMilliseconds, meshResult.Mesh.Cells.Count, meshResult.Mesh.Faces.Count);

        var preflight = SimulationCase.TryCreate(meshResult.Mesh, medium, freestream);
        if (!preflight.Accepted || preflight.Case is null)
        {
            throw new InvalidOperationException("Quick-review simulation-case preflight failed for NACA 0012.");
        }

        var topology = ControlVolumeMesh.FromSolverMesh(meshResult.Mesh, cancellationToken);
        var options = new TurbulentFlowSolverOptions(
            IterationCount: request.IterationCap ?? 3,
            RelaxationFactor: null,
            WarmStartIterations: 1);
        ReportProgress(progress, 0.88, "Simulation Setup", "Building the quick-review control-volume topology.", meshResult.Mesh.Cells.Count);
        logger.LogInformation("Built quick-review topology in {ElapsedMs} ms.", stopwatch.ElapsedMilliseconds);
        ReportProgress(progress, 0.93, "Warm Start", "Running the steady warm-start before the turbulent solve.", meshResult.Mesh.Cells.Count);
        _ = steadyFlowSolver.Run(
            preflight.Case,
            topology,
            new SteadyFlowSolverOptions(
                IterationCount: Math.Max(options.WarmStartIterations, 1),
                RelaxationFactor: LowMachFlowModel.Phase3Baseline.DefaultRelaxationFactor),
            cancellationToken);

        ReportProgress(progress, 0.97, "Flow Solve", "Running the quick-review flow solve.", meshResult.Mesh.Cells.Count);
        var solveState = turbulentFlowSolver.Run(
            TurbulentRunRequest.Create(preflight.Case, TurbulenceModelKind.StandardKOmega),
            topology,
            options,
            cancellationToken);
        var outputs = turbulentFlowSolver.CreateSingleRunResult(solveState);
        logger.LogInformation("Completed quick-review solve in {ElapsedMs} ms with status {Status}.", stopwatch.ElapsedMilliseconds, solveState.Status);
        var bundle = reviewBundleProjector.Project(
            solveState,
            outputs,
            referencePoint: null,
            caseId: "naca0012-quick-review",
            displayName: "NACA 0012 Quick Review");

        await File.WriteAllTextAsync(
            bundlePath,
            JsonSerializer.Serialize(bundle, SerializerOptions),
            cancellationToken);
        ReportProgress(progress, 1.0, "Complete", "The quick-review bundle is ready.", meshResult.Mesh.Cells.Count);
        logger.LogInformation("Wrote quick-review bundle in {ElapsedMs} ms.", stopwatch.ElapsedMilliseconds);

        var fileInfo = new FileInfo(bundlePath);
        return new ReviewBundleDescriptor(
            ToRelativePath(bundlePath),
            "NACA 0012 Quick Review",
            bundlePath,
            Generated: true,
            fileInfo.Length,
            fileInfo.LastWriteTimeUtc);
    }

    private static IProgress<MeshGenerationProgress>? RelayMeshProgress(
        IProgress<ReviewGenerationProgress>? progress,
        double minimumFraction,
        double maximumFraction)
    {
        if (progress is null)
        {
            return null;
        }

        return new Progress<MeshGenerationProgress>(update =>
        {
            var mappedFraction = minimumFraction + ((maximumFraction - minimumFraction) * update.FractionComplete);
            progress.Report(new ReviewGenerationProgress(
                mappedFraction,
                $"Meshing / {update.Stage}",
                update.Message,
                update.CurrentCellCount));
        });
    }

    private static void ReportProgress(
        IProgress<ReviewGenerationProgress>? progress,
        double fractionComplete,
        string stage,
        string message,
        int? currentCellCount = null)
    {
        progress?.Report(new ReviewGenerationProgress(fractionComplete, stage, message, currentCellCount));
    }

    private async Task<ReviewBundleDescriptor> GenerateSquarePreviewBundleAsync(
        string bundlePath,
        string displayName,
        string caseId,
        double angleOfAttackDegrees,
        SectionGeometry geometry,
        MeshGenerationPreset preset,
        MeshGenerationOverrides? meshOverrides,
        MeshOperatingPointHint? operatingPointHint,
        CancellationToken cancellationToken,
        IProgress<ReviewGenerationProgress>? progress)
    {
        ReportProgress(progress, 0.12, "Square Preview", "Sampling the foil surface for the square-leaf preview.");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, preset, meshOverrides);
        var sizing = MeshSizingField.Compose(surfaces, preset, meshOverrides, operatingPointHint);
        var recipe = MeshRecipeMetadata.ForAcceptedMesh(
            preset,
            sizing.Recipe.WallSpacing,
            sizing.Recipe.ReferenceChord,
            warningsIssued: false,
            overrideSummary: sizing.Recipe.OverrideSummary,
            refinement: MeshRefinementRecipe.Empty,
            referenceConventions: MeshReferenceConventions.FromGeometryReference(
                geometry.ReferenceMetadata ?? throw new InvalidOperationException("Square preview generation requires geometry reference metadata.")));

        ReportProgress(progress, 0.18, "Square Preview", "Building the rectangular farfield box.");
        var domain = new FarfieldDomainBuilder().Build(surfaces, sizing);
        var backgroundGrid = new CartesianBackgroundGridBuilder().Build(surfaces, sizing, domain);
        ReportProgress(
            progress,
            0.28,
            "Square Preview",
            $"Built the global square grid with {backgroundGrid.Cells.Count} cells.",
            backgroundGrid.Cells.Count);
        var refinedGrid = adaptiveCartesianGridRefiner.Refine(
            backgroundGrid,
            surfaces,
            sizing,
            angleOfAttackDegrees,
            cancellationToken);
        ReportProgress(
            progress,
            0.76,
            "Square Preview",
            $"Recursive refinement produced {refinedGrid.Cells.Count} square leaf cells.",
            refinedGrid.Cells.Count);
        var previewMesh = squareLeafPreviewMeshBuilder.Build(refinedGrid, surfaces, recipe, cancellationToken);
        ReportProgress(
            progress,
            0.90,
            "Square Preview",
            $"Projected the square-leaf preview mesh with {previewMesh.Cells.Count} cells and {previewMesh.Faces.Count} faces.",
            previewMesh.Cells.Count);

        var previewBundle = reviewBundleProjector.ProjectMeshPreview(
            previewMesh,
            surfaces,
            angleOfAttackDegrees,
            caseId,
            displayName,
            refinedGrid,
            warnings: []);
        await File.WriteAllTextAsync(
            bundlePath,
            JsonSerializer.Serialize(previewBundle, SerializerOptions),
            cancellationToken);
        ReportProgress(progress, 1.0, "Complete", $"Square-leaf mesh preview ready for {displayName}.", previewMesh.Cells.Count);

        var previewInfo = new FileInfo(bundlePath);
        return new ReviewBundleDescriptor(
            ToRelativePath(bundlePath),
            displayName,
            bundlePath,
            Generated: true,
            previewInfo.Length,
            previewInfo.LastWriteTimeUtc);
    }

    private static TurbulentFlowSolverOptions ResolveOptions(
        SingleCaseSolveRequest baseRequest,
        int? iterationCap)
    {
        var options = baseRequest.SolverOptions ?? new TurbulentFlowSolverOptions();
        if (iterationCap is not int cappedIterationCount)
        {
            return options;
        }

        return new TurbulentFlowSolverOptions(
            IterationCount: cappedIterationCount,
            RelaxationFactor: options.RelaxationFactor,
            WarmStartIterations: options.WarmStartIterations,
            TerminationCriteria: options.TerminationCriteria,
            NumericalControls: options.NumericalControls);
    }

    private static MeshGenerationOverrides? MergeMeshOverrides(
        MeshGenerationOverrides? baseOverrides,
        ReviewBundleGenerationRequest request)
    {
        if (baseOverrides is null
            && request.TargetSurfacePointsPerBody is null
            && request.MaximumBackgroundIntervalsPerAxis is null
            && request.GlobalTargetCellSizeInReferenceChords is null
            && request.MaximumLocalRefinementDepth is null
            && request.WallLayerCount is null
            && request.LayerGrowthFactor is null
            && request.WakeLengthInReferenceChords is null
            && request.WakeHalfWidthInReferenceChords is null
            && request.BoundaryLayerRefinementBands is null
            && request.WakeRefinementBands is null
            && request.WakeSpreadAngleDegrees is null
            && request.WakeAngleOfAttackMinimumDegrees is null
            && request.WakeAngleOfAttackMaximumDegrees is null
            && request.FarfieldRadiusInReferenceChords is null
            && request.UpstreamFarfieldExtentInReferenceChords is null
            && request.DownstreamFarfieldExtentInReferenceChords is null
            && request.LateralFarfieldExtentInReferenceChords is null
            && request.NearBodyRefinementBandThicknessInReferenceChords is null
            && request.NearBodyTargetCellSizeInReferenceChords is null
            && request.NearBodyGlobalXAxisBandThicknessInReferenceChords is null
            && request.NearBodyGlobalYAxisBandThicknessInReferenceChords is null
            && request.NearBodyGlobalXAxisTargetCellSizeInReferenceChords is null
            && request.NearBodyGlobalYAxisTargetCellSizeInReferenceChords is null
            && request.BodyIntersectingCellMaximumSizeRatio is null
            && request.LeadingEdgeRefinementRadiusInReferenceChords is null
            && request.TrailingEdgeRefinementRadiusInReferenceChords is null)
        {
            return null;
        }

        return new MeshGenerationOverrides(
            TargetSurfacePointsPerBody: request.TargetSurfacePointsPerBody ?? baseOverrides?.TargetSurfacePointsPerBody,
            MaximumBackgroundIntervalsPerAxis: request.MaximumBackgroundIntervalsPerAxis ?? baseOverrides?.MaximumBackgroundIntervalsPerAxis,
            TopologyKind: baseOverrides?.TopologyKind,
            FirstLayerHeight: baseOverrides?.FirstLayerHeight,
            LayerGrowthFactor: request.LayerGrowthFactor ?? baseOverrides?.LayerGrowthFactor,
            WallLayerCount: request.WallLayerCount ?? baseOverrides?.WallLayerCount,
            WakeLengthInReferenceChords: request.WakeLengthInReferenceChords ?? baseOverrides?.WakeLengthInReferenceChords,
            WakeHalfWidthInReferenceChords: request.WakeHalfWidthInReferenceChords ?? baseOverrides?.WakeHalfWidthInReferenceChords,
            WakeTargetCellSizeInReferenceChords: baseOverrides?.WakeTargetCellSizeInReferenceChords,
            FarfieldRadiusInReferenceChords: request.FarfieldRadiusInReferenceChords ?? baseOverrides?.FarfieldRadiusInReferenceChords,
            UpstreamFarfieldExtentInReferenceChords: request.UpstreamFarfieldExtentInReferenceChords ?? baseOverrides?.UpstreamFarfieldExtentInReferenceChords,
            DownstreamFarfieldExtentInReferenceChords: request.DownstreamFarfieldExtentInReferenceChords ?? baseOverrides?.DownstreamFarfieldExtentInReferenceChords,
            LateralFarfieldExtentInReferenceChords: request.LateralFarfieldExtentInReferenceChords ?? baseOverrides?.LateralFarfieldExtentInReferenceChords,
            NearBodyRefinementBandThicknessInReferenceChords: request.NearBodyRefinementBandThicknessInReferenceChords ?? baseOverrides?.NearBodyRefinementBandThicknessInReferenceChords,
            NearBodyTargetCellSizeInReferenceChords: request.NearBodyTargetCellSizeInReferenceChords ?? baseOverrides?.NearBodyTargetCellSizeInReferenceChords,
            NearBodyGlobalXAxisBandThicknessInReferenceChords: request.NearBodyGlobalXAxisBandThicknessInReferenceChords ?? baseOverrides?.NearBodyGlobalXAxisBandThicknessInReferenceChords,
            NearBodyGlobalYAxisBandThicknessInReferenceChords: request.NearBodyGlobalYAxisBandThicknessInReferenceChords ?? baseOverrides?.NearBodyGlobalYAxisBandThicknessInReferenceChords,
            NearBodyGlobalXAxisTargetCellSizeInReferenceChords: request.NearBodyGlobalXAxisTargetCellSizeInReferenceChords ?? baseOverrides?.NearBodyGlobalXAxisTargetCellSizeInReferenceChords,
            NearBodyGlobalYAxisTargetCellSizeInReferenceChords: request.NearBodyGlobalYAxisTargetCellSizeInReferenceChords ?? baseOverrides?.NearBodyGlobalYAxisTargetCellSizeInReferenceChords,
            BodyIntersectingCellMaximumSizeRatio: request.BodyIntersectingCellMaximumSizeRatio ?? baseOverrides?.BodyIntersectingCellMaximumSizeRatio,
            LeadingEdgeRefinementRadiusInReferenceChords: request.LeadingEdgeRefinementRadiusInReferenceChords ?? baseOverrides?.LeadingEdgeRefinementRadiusInReferenceChords,
            TrailingEdgeRefinementRadiusInReferenceChords: request.TrailingEdgeRefinementRadiusInReferenceChords ?? baseOverrides?.TrailingEdgeRefinementRadiusInReferenceChords,
            GlobalTargetCellSizeInReferenceChords: request.GlobalTargetCellSizeInReferenceChords ?? baseOverrides?.GlobalTargetCellSizeInReferenceChords,
            MaximumLocalRefinementDepth: request.MaximumLocalRefinementDepth ?? baseOverrides?.MaximumLocalRefinementDepth,
            BoundaryLayerRefinementBands: request.BoundaryLayerRefinementBands ?? baseOverrides?.BoundaryLayerRefinementBands,
            WakeRefinementBands: request.WakeRefinementBands ?? baseOverrides?.WakeRefinementBands,
            WakeSpreadAngleDegrees: request.WakeSpreadAngleDegrees ?? baseOverrides?.WakeSpreadAngleDegrees,
            WakeAngleOfAttackMinimumDegrees: request.WakeAngleOfAttackMinimumDegrees ?? baseOverrides?.WakeAngleOfAttackMinimumDegrees,
            WakeAngleOfAttackMaximumDegrees: request.WakeAngleOfAttackMaximumDegrees ?? baseOverrides?.WakeAngleOfAttackMaximumDegrees);
    }

    private string ToRelativePath(string fullPath)
    {
        return Path.GetRelativePath(bundleRoot, fullPath).Replace('\\', '/');
    }

    private static string CreateVariantToken(ReviewBundleGenerationRequest request)
    {
        var parts = new List<string>();

        if (request.MeshPreviewOnly)
        {
            parts.Add("sqv2");
        }

        if (request.TargetSurfacePointsPerBody is int surfacePoints)
        {
            parts.Add($"sp-{surfacePoints}");
        }

        if (request.MaximumBackgroundIntervalsPerAxis is int backgroundIntervals)
        {
            parts.Add($"bg-{backgroundIntervals}");
        }

        if (request.GlobalTargetCellSizeInReferenceChords is double globalTargetCellSize)
        {
            parts.Add($"gc-{FormatToken(globalTargetCellSize)}");
        }

        if (request.MaximumLocalRefinementDepth is int maximumLocalRefinementDepth)
        {
            parts.Add($"rd-{maximumLocalRefinementDepth}");
        }

        if (request.WallLayerCount is int wallLayerCount)
        {
            parts.Add($"wl-{wallLayerCount}");
        }

        if (request.LayerGrowthFactor is double layerGrowthFactor)
        {
            parts.Add($"lg-{FormatToken(layerGrowthFactor)}");
        }

        if (request.WakeLengthInReferenceChords is double wakeLength)
        {
            parts.Add($"wake-{FormatToken(wakeLength)}");
        }

        if (request.WakeHalfWidthInReferenceChords is double wakeHalfWidth)
        {
            parts.Add($"wh-{FormatToken(wakeHalfWidth)}");
        }

        if (request.WakeSpreadAngleDegrees is double wakeSpreadAngleDegrees)
        {
            parts.Add($"ws-{FormatToken(wakeSpreadAngleDegrees)}");
        }

        if (request.BoundaryLayerRefinementBands is { Count: > 0 } boundaryBands)
        {
            parts.Add($"bl-{CreateBandToken(boundaryBands)}");
        }

        if (request.WakeRefinementBands is { Count: > 0 } wakeBands)
        {
            parts.Add($"wb-{CreateBandToken(wakeBands)}");
        }

        if (request.FarfieldRadiusInReferenceChords is double farfieldRadius)
        {
            parts.Add($"ff-{FormatToken(farfieldRadius)}");
        }

        if (request.UpstreamFarfieldExtentInReferenceChords is double upstreamExtent)
        {
            parts.Add($"fu-{FormatToken(upstreamExtent)}");
        }

        if (request.DownstreamFarfieldExtentInReferenceChords is double downstreamExtent)
        {
            parts.Add($"fd-{FormatToken(downstreamExtent)}");
        }

        if (request.LateralFarfieldExtentInReferenceChords is double lateralExtent)
        {
            parts.Add($"fl-{FormatToken(lateralExtent)}");
        }

        if (request.NearBodyRefinementBandThicknessInReferenceChords is double nearBodyBand)
        {
            parts.Add($"nb-{FormatToken(nearBodyBand)}");
        }

        if (request.NearBodyTargetCellSizeInReferenceChords is double nearBodyCell)
        {
            parts.Add($"ns-{FormatToken(nearBodyCell)}");
        }

        if (request.NearBodyGlobalXAxisBandThicknessInReferenceChords is double xBand)
        {
            parts.Add($"xb-{FormatToken(xBand)}");
        }

        if (request.NearBodyGlobalYAxisBandThicknessInReferenceChords is double yBand)
        {
            parts.Add($"yb-{FormatToken(yBand)}");
        }

        if (request.NearBodyGlobalXAxisTargetCellSizeInReferenceChords is double xCell)
        {
            parts.Add($"dx-{FormatToken(xCell)}");
        }

        if (request.NearBodyGlobalYAxisTargetCellSizeInReferenceChords is double yCell)
        {
            parts.Add($"dy-{FormatToken(yCell)}");
        }

        if (request.BodyIntersectingCellMaximumSizeRatio is double bodyRatio)
        {
            parts.Add($"br-{FormatToken(bodyRatio)}");
        }

        if (request.LeadingEdgeRefinementRadiusInReferenceChords is double leadingEdgeRadius)
        {
            parts.Add($"le-{FormatToken(leadingEdgeRadius)}");
        }

        if (request.TrailingEdgeRefinementRadiusInReferenceChords is double trailingEdgeRadius)
        {
            parts.Add($"te-{FormatToken(trailingEdgeRadius)}");
        }

        if (request.MeshPreviewOnly)
        {
            parts.Add("mesh-preview");
        }

        return parts.Count == 0
            ? "default"
            : string.Join("_", parts);
    }

    private static IReadOnlyList<string> CollectMeshWarnings(MeshGenerationResult meshResult)
    {
        return meshResult.Diagnostics.Events
            .Concat(meshResult.Diagnostics.Errors)
            .Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}")
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static string BuildThumbnailSvg(IReadOnlyList<(double X, double Y)[]> loops)
    {
        const double width = 92.0;
        const double height = 30.0;
        const double paddingX = 6.0;
        const double paddingY = 5.0;

        var points = loops.SelectMany(loop => loop).ToArray();
        if (points.Length == 0)
        {
            return $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 {width} {height}'></svg>";
        }

        var minX = points.Min(point => point.X);
        var maxX = points.Max(point => point.X);
        var minY = points.Min(point => point.Y);
        var maxY = points.Max(point => point.Y);
        var spanX = Math.Max(maxX - minX, 1.0e-9);
        var spanY = Math.Max(maxY - minY, 1.0e-9);
        var scale = Math.Min((width - (2.0 * paddingX)) / spanX, (height - (2.0 * paddingY)) / spanY);

        string MapLoop((double X, double Y)[] loop)
        {
            return string.Join(
                " ",
                loop.Select(point =>
                {
                    var x = paddingX + ((point.X - minX) * scale);
                    var y = height - (paddingY + ((point.Y - minY) * scale));
                    return string.Create(CultureInfo.InvariantCulture, $"{x:0.###},{y:0.###}");
                }));
        }

        var polylines = string.Join(
            string.Empty,
            loops
                .Where(loop => loop.Length > 1)
                .Select(loop => $"<polyline points='{MapLoop(loop)}' fill='none' stroke='#0d3b4d' stroke-width='1.5' stroke-linejoin='round' stroke-linecap='round' />"));

        return string.Create(
            CultureInfo.InvariantCulture,
            $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 {width} {height}'><rect x='0.5' y='0.5' width='{width - 1.0:0.###}' height='{height - 1.0:0.###}' rx='8' fill='#fffdfa' stroke='#d9cfbb' /><path d='M 6 {height / 2.0:0.###} H {width - 6.0:0.###}' stroke='rgba(43,39,32,0.12)' stroke-width='1' />{polylines}</svg>");
    }

    private static IReadOnlyList<ReviewProfilePreviewPoint> ResamplePreviewLoop(
        IReadOnlyList<SectionPoint> loop,
        int sampleCount)
    {
        if (loop.Count == 0)
        {
            return [];
        }

        if (loop.Count == 1 || sampleCount <= loop.Count)
        {
            return loop
                .Select(point => new ReviewProfilePreviewPoint(point.X, point.Y))
                .ToArray();
        }

        var uniquePoints = loop.Count > 1 && PointsAreNear(loop[0], loop[^1])
            ? loop.Take(loop.Count - 1).ToArray()
            : loop.ToArray();
        if (uniquePoints.Length < 2)
        {
            return uniquePoints
                .Select(point => new ReviewProfilePreviewPoint(point.X, point.Y))
                .ToArray();
        }

        var segmentLengths = new double[uniquePoints.Length];
        var perimeter = 0.0;
        for (var index = 0; index < uniquePoints.Length; index++)
        {
            var nextIndex = (index + 1) % uniquePoints.Length;
            var dx = uniquePoints[nextIndex].X - uniquePoints[index].X;
            var dy = uniquePoints[nextIndex].Y - uniquePoints[index].Y;
            var length = Math.Sqrt((dx * dx) + (dy * dy));
            segmentLengths[index] = length;
            perimeter += length;
        }

        if (perimeter <= 1.0e-12)
        {
            return uniquePoints
                .Select(point => new ReviewProfilePreviewPoint(point.X, point.Y))
                .ToArray();
        }

        var samples = new ReviewProfilePreviewPoint[sampleCount];
        var step = perimeter / sampleCount;
        var segmentIndex = 0;
        var segmentStart = 0.0;

        for (var sampleIndex = 0; sampleIndex < sampleCount; sampleIndex++)
        {
            var targetDistance = sampleIndex * step;
            while (segmentIndex < segmentLengths.Length - 1
                && segmentStart + segmentLengths[segmentIndex] < targetDistance)
            {
                segmentStart += segmentLengths[segmentIndex];
                segmentIndex++;
            }

            var startPoint = uniquePoints[segmentIndex];
            var endPoint = uniquePoints[(segmentIndex + 1) % uniquePoints.Length];
            var segmentLength = Math.Max(segmentLengths[segmentIndex], 1.0e-12);
            var localRatio = Math.Clamp((targetDistance - segmentStart) / segmentLength, 0.0, 1.0);
            samples[sampleIndex] = new ReviewProfilePreviewPoint(
                startPoint.X + ((endPoint.X - startPoint.X) * localRatio),
                startPoint.Y + ((endPoint.Y - startPoint.Y) * localRatio));
        }

        return samples;
    }

    private static bool PointsAreNear(SectionPoint left, SectionPoint right)
    {
        return Math.Abs(left.X - right.X) <= 1.0e-12
            && Math.Abs(left.Y - right.Y) <= 1.0e-12;
    }

    private static string SanitizeSegment(string value)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var buffer = value
            .Select(character => invalidCharacters.Contains(character) ? '-' : character)
            .ToArray();
        return new string(buffer);
    }

    private static string FormatBundleListDisplayName(string fullPath)
    {
        var directoryName = Path.GetFileName(Path.GetDirectoryName(fullPath) ?? fullPath);
        if (directoryName.Contains("sqv2", StringComparison.OrdinalIgnoreCase))
        {
            return $"[square-v2] {directoryName}";
        }

        if (directoryName.Contains("mesh-preview", StringComparison.OrdinalIgnoreCase))
        {
            return $"[legacy-preview] {directoryName}";
        }

        return directoryName;
    }

    private static string FormatToken(double value)
    {
        var text = value.ToString("0.###", CultureInfo.InvariantCulture);
        return text
            .Replace("-", "m", StringComparison.Ordinal)
            .Replace(".", "p", StringComparison.Ordinal);
    }

    private static string CreateBandToken(IReadOnlyList<MeshDistanceRefinementBand> bands)
    {
        var serialized = string.Join(
            ";",
            bands
                .OrderBy(band => band.DistanceInReferenceChords)
                .ThenBy(band => band.RefinementLevel)
                .Select(band => string.Create(
                    CultureInfo.InvariantCulture,
                    $"{band.DistanceInReferenceChords:0.###}:{band.RefinementLevel}")));

        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(serialized));
        return Convert.ToHexString(bytes)[..10].ToLowerInvariant();
    }

    private static string FormatMeshFailure(MeshGenerationResult meshResult)
    {
        var diagnostics = meshResult.Diagnostics.Errors.Count > 0
            ? meshResult.Diagnostics.Errors
            : meshResult.Diagnostics.Events;
        if (diagnostics.Count == 0)
        {
            return "No mesh diagnostics were recorded.";
        }

        return string.Join(
            " | ",
            diagnostics.Select(diagnostic => $"{diagnostic.Code}: {diagnostic.Message}"));
    }
}
