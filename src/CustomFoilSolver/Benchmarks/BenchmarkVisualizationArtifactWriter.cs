using System.Globalization;
using System.Text;
using System.Text.Json;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Numerics.Export;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;
using CustomFoilSolver.Visualization;

namespace CustomFoilSolver.Benchmarks;

public sealed class BenchmarkVisualizationArtifactWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
    };

    private readonly CustomFoilSolverFacade solverFacade;
    private readonly BenchmarkCatalog catalog;
    private readonly FieldGridSampler fieldGridSampler;
    private readonly VisualizationArtifactWriter visualizationArtifactWriter;
    private readonly MeshVisualizationArtifactWriter meshVisualizationArtifactWriter;

    public BenchmarkVisualizationArtifactWriter(
        CustomFoilSolverFacade solverFacade,
        BenchmarkCatalog? catalog = null,
        FieldGridSampler? fieldGridSampler = null,
        VisualizationArtifactWriter? visualizationArtifactWriter = null,
        MeshVisualizationArtifactWriter? meshVisualizationArtifactWriter = null)
    {
        this.solverFacade = solverFacade ?? throw new ArgumentNullException(nameof(solverFacade));
        this.catalog = catalog ?? new BenchmarkCatalog();
        this.fieldGridSampler = fieldGridSampler ?? new FieldGridSampler();
        this.visualizationArtifactWriter = visualizationArtifactWriter ?? new VisualizationArtifactWriter();
        this.meshVisualizationArtifactWriter = meshVisualizationArtifactWriter ?? new MeshVisualizationArtifactWriter();
    }

    public BenchmarkVisualizationArtifacts WriteCaseArtifacts(
        string caseId,
        string outputRoot,
        VisualizationRequestOptions? options = null,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRoot);
        cancellationToken.ThrowIfCancellationRequested();

        var benchmarkCase = catalog.GetCase(caseId);
        var referenceData = catalog.LoadReferenceData(benchmarkCase);
        var resolvedRuntimeState = benchmarkCase.ConditionMapping.ResolveRuntimeState(
            WorkingMediumDefinition.FromPreset(benchmarkCase.MediumPreset));
        var medium = resolvedRuntimeState.Medium;
        var conditions = resolvedRuntimeState.Conditions;
        var visualizationOptions = options ?? new VisualizationRequestOptions();
        var setupRequest = catalog.CreateSingleCaseRequest(benchmarkCase, benchmarkCase.AnglesOfAttackDegrees[0]);
        var prepared = solverFacade.Prepare(
            setupRequest.Geometry,
            setupRequest.MeshPreset,
            setupRequest.MeshOverrides,
            setupRequest.MeshOperatingPointHint,
            progress,
            cancellationToken,
            out var geometryResult,
            out var meshResult);

        if (prepared is null)
        {
            var failureType = meshResult is not null ? nameof(SingleCaseSolveResult.MeshRejected) : nameof(SingleCaseSolveResult.GeometryRejected);
            throw new InvalidOperationException($"Benchmark visualization setup failed for '{benchmarkCase.CaseId}' with '{failureType}'.");
        }

        var referenceByAngle = referenceData.Points.ToDictionary(point => point.AngleOfAttackDegrees);
        var caseDirectory = Path.Combine(outputRoot, benchmarkCase.CaseId);
        Directory.CreateDirectory(caseDirectory);
        var meshBundle = meshVisualizationArtifactWriter.Write(
            prepared.Mesh.Mesh!,
            prepared.Mesh,
            new MeshVisualizationRequestOptions(),
            caseDirectory,
            $"{benchmarkCase.CaseId}-mesh");

        var pointArtifacts = new List<BenchmarkVisualizationPointArtifacts>(benchmarkCase.AnglesOfAttackDegrees.Count);
        foreach (var (angle, pointIndex) in benchmarkCase.AnglesOfAttackDegrees.Select((angle, index) => (angle, index)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var pointReference = new PolarSweepPointReference(pointIndex, benchmarkCase.AnglesOfAttackDegrees.Count, angle);
            Report(progress, SolverProgressStage.ValidatingCase, 3, $"Preparing benchmark visualization point {pointIndex + 1} of {benchmarkCase.AnglesOfAttackDegrees.Count} for '{benchmarkCase.CaseId}'.", pointReference);
            var execution = solverFacade.RunPreparedBenchmarkPoint(
                prepared,
                medium,
                conditions.SpeedMetersPerSecond,
                angle,
                benchmarkCase.ModelKind,
                initialization: null,
                setupRequest.SolverOptions,
                cancellationToken);

            var pointReview = BenchmarkRunner.CreatePointReview(
                referenceByAngle[angle],
                conditions,
                benchmarkCase.Tolerances,
                execution);
            if (execution.SolveState is null)
            {
                throw new InvalidOperationException($"Benchmark visualization requires a completed solve state for '{benchmarkCase.CaseId}' at alpha={angle}.");
            }

            Report(progress, SolverProgressStage.AssemblingResult, 5, $"Writing benchmark visualization point {pointIndex + 1} of {benchmarkCase.AnglesOfAttackDegrees.Count} for '{benchmarkCase.CaseId}'.", pointReference);
            var snapshot = new FieldExportProjector().Project(execution.SolveState);
            var visualization = fieldGridSampler.Sample(snapshot, visualizationOptions, out var quality);
            var visualizationArtifacts = visualizationArtifactWriter.Write(
                visualization,
                caseDirectory,
                BuildPointArtifactId(benchmarkCase.CaseId, angle),
                quality);

            pointArtifacts.Add(new BenchmarkVisualizationPointArtifacts(
                angle,
                pointReview.Status,
                pointReview.ActualStatus,
                quality,
                visualizationArtifacts));
        }

        var jsonSummaryPath = Path.Combine(caseDirectory, $"{benchmarkCase.CaseId}-visualization-summary.json");
        var markdownReportPath = Path.Combine(caseDirectory, $"{benchmarkCase.CaseId}-visualization-report.md");
        var reviewFailedPointCount = pointArtifacts.Count(point => !point.Artifacts.Review.Passed);
        var artifacts = new BenchmarkVisualizationArtifacts(
            benchmarkCase.CaseId,
            benchmarkCase.DisplayName,
            caseDirectory,
            jsonSummaryPath,
            markdownReportPath,
            meshBundle.Artifacts,
            ReviewPassed: reviewFailedPointCount == 0,
            ReviewFailedPointCount: reviewFailedPointCount,
            pointArtifacts);

        File.WriteAllText(jsonSummaryPath, JsonSerializer.Serialize(ToSerializableSummary(benchmarkCase, conditions, artifacts), SerializerOptions));
        File.WriteAllText(markdownReportPath, BuildMarkdown(benchmarkCase, conditions, artifacts));

        return artifacts;
    }

    private static object ToSerializableSummary(
        BenchmarkCaseDefinition benchmarkCase,
        BenchmarkResolvedConditions conditions,
        BenchmarkVisualizationArtifacts artifacts)
    {
        return new
        {
            benchmarkCase.CaseId,
            benchmarkCase.DisplayName,
            benchmarkCase.GateMode,
            benchmarkCase.ReferenceSource.SourceId,
            reviewPassed = artifacts.ReviewPassed,
            reviewFailedPointCount = artifacts.ReviewFailedPointCount,
            conditions = new
            {
                conditions.SpeedMetersPerSecond,
                conditions.AchievedMachNumber,
                conditions.AchievedReynoldsNumber,
                conditions.DensityKilogramsPerCubicMeter,
                conditions.DynamicViscosityPascalSeconds,
                conditions.SpeedOfSoundMetersPerSecond,
                conditions.StaticPressurePascal,
                conditions.StaticTemperatureKelvin,
                conditions.MediumPropertyProvenance,
            },
            mesh = new
            {
                outputDirectory = Path.GetFileName(artifacts.MeshArtifacts.OutputDirectory),
                summary = Path.GetFileName(artifacts.MeshArtifacts.JsonSummaryPath),
                report = Path.GetFileName(artifacts.MeshArtifacts.MarkdownReportPath),
                fullDomain = Path.GetFileName(artifacts.MeshArtifacts.FullDomainSvgPath),
                nearBody = Path.GetFileName(artifacts.MeshArtifacts.NearBodySvgPath),
                boundaryLayer = Path.GetFileName(artifacts.MeshArtifacts.BoundaryLayerSvgPath),
                wakeGap = Path.GetFileName(artifacts.MeshArtifacts.WakeGapSvgPath),
                qualityOverlay = Path.GetFileName(artifacts.MeshArtifacts.QualityOverlaySvgPath),
            },
            points = artifacts.Points.Select(point => new
            {
                point.AngleOfAttackDegrees,
                point.Status,
                point.ActualStatus,
                outputDirectory = Path.GetFileName(point.Artifacts.OutputDirectory),
                files = new
                {
                    gridCsv = Path.GetFileName(point.Artifacts.GridCsvPath),
                    surfaceCsv = Path.GetFileName(point.Artifacts.SurfaceCsvPath),
                    pressureContour = Path.GetFileName(point.Artifacts.PressureContourPath),
                    pressureContourPng = Path.GetFileName(point.Artifacts.PressureContourPngPath),
                    speedContour = Path.GetFileName(point.Artifacts.SpeedContourPath),
                    speedContourPng = Path.GetFileName(point.Artifacts.SpeedContourPngPath),
                    turbulenceIntensityContour = Path.GetFileName(point.Artifacts.TurbulenceIntensityContourPath),
                    turbulenceIntensityContourPng = Path.GetFileName(point.Artifacts.TurbulenceIntensityContourPngPath),
                    cpPlot = Path.GetFileName(point.Artifacts.CpPlotPath),
                    wallShearPlot = Path.GetFileName(point.Artifacts.WallShearPlotPath),
                },
                quality = new
                {
                    point.Quality.Preset,
                    point.Quality.ColumnCount,
                    point.Quality.RowCount,
                    point.Quality.ArtifactStyleId,
                    point.Quality.OverridesApplied,
                },
                review = new
                {
                    point.Artifacts.Review.Passed,
                    point.Artifacts.Review.BodyVisibilityPassed,
                    point.Artifacts.Review.NearBodyCoveragePassed,
                    point.Artifacts.Review.NearBodyBodyWidthFraction,
                    point.Artifacts.Review.NearBodyBodyHeightFraction,
                    point.Artifacts.Review.NearBodyCoverageFraction,
                    issueCount = point.Artifacts.Review.Issues.Count,
                },
            }),
        };
    }

    private static string BuildMarkdown(
        BenchmarkCaseDefinition benchmarkCase,
        BenchmarkResolvedConditions conditions,
        BenchmarkVisualizationArtifacts artifacts)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"# Benchmark Visualization: {benchmarkCase.DisplayName}");
        builder.AppendLine();
        builder.AppendLine($"- Case ID: `{benchmarkCase.CaseId}`");
        builder.AppendLine($"- Gate Mode: `{benchmarkCase.GateMode}`");
        builder.AppendLine($"- Source: `{benchmarkCase.ReferenceSource.SourceId}`");
        builder.AppendLine($"- Speed / Mach / Reynolds: `{conditions.SpeedMetersPerSecond:G6}` m/s / `{conditions.AchievedMachNumber:G6}` / `{conditions.AchievedReynoldsNumber:G6}`");
        builder.AppendLine($"- Medium Provenance: {conditions.MediumPropertyProvenance}");
        builder.AppendLine($"- Visualization Review: `{(artifacts.ReviewPassed ? "Passed" : "NeedsAttention")}` with `{artifacts.ReviewFailedPointCount}` point bundles flagged");
        builder.AppendLine();
        builder.AppendLine("## Mesh Review");
        builder.AppendLine();
        builder.AppendLine($"- Full Domain SVG: `{Path.GetFileName(artifacts.MeshArtifacts.FullDomainSvgPath)}`");
        builder.AppendLine($"- Near Body SVG: `{Path.GetFileName(artifacts.MeshArtifacts.NearBodySvgPath)}`");
        builder.AppendLine($"- Boundary Layer SVG: `{Path.GetFileName(artifacts.MeshArtifacts.BoundaryLayerSvgPath)}`");
        builder.AppendLine($"- Wake / Gap SVG: `{Path.GetFileName(artifacts.MeshArtifacts.WakeGapSvgPath)}`");
        builder.AppendLine($"- Quality Overlay SVG: `{Path.GetFileName(artifacts.MeshArtifacts.QualityOverlaySvgPath)}`");
        builder.AppendLine();
        builder.AppendLine("## Point Bundles");
        builder.AppendLine();
        builder.AppendLine("| Alpha | Status | Actual Status | Review | Grid | Bundle Directory | Pressure SVG | Pressure PNG | Speed SVG | Speed PNG | TI SVG | TI PNG | Cp | Wall Shear |");
        builder.AppendLine("|------:|--------|---------------|--------|------|------------------|--------------|--------------|-----------|-----------|--------|--------|----|------------|");

        foreach (var point in artifacts.Points)
        {
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"| {point.AngleOfAttackDegrees:G} | {point.Status} | {point.ActualStatus} | {(point.Artifacts.Review.Passed ? "Pass" : "NeedsAttention")} ({point.Artifacts.Review.Issues.Count}) | {point.Quality.ColumnCount}x{point.Quality.RowCount} | {Path.GetFileName(point.Artifacts.OutputDirectory)} | {Path.GetFileName(point.Artifacts.PressureContourPath)} | {Path.GetFileName(point.Artifacts.PressureContourPngPath)} | {Path.GetFileName(point.Artifacts.SpeedContourPath)} | {Path.GetFileName(point.Artifacts.SpeedContourPngPath)} | {Path.GetFileName(point.Artifacts.TurbulenceIntensityContourPath)} | {Path.GetFileName(point.Artifacts.TurbulenceIntensityContourPngPath)} | {Path.GetFileName(point.Artifacts.CpPlotPath)} | {Path.GetFileName(point.Artifacts.WallShearPlotPath)} |"));
        }

        return builder.ToString();
    }

    private static string BuildPointArtifactId(string caseId, double angleOfAttackDegrees)
    {
        var sign = angleOfAttackDegrees < 0.0 ? "m" : "p";
        var magnitude = Math.Abs(angleOfAttackDegrees).ToString("0.###", CultureInfo.InvariantCulture).Replace(".", "p", StringComparison.Ordinal);
        return $"{caseId}-alpha-{sign}{magnitude}";
    }

    private static void Report(
        IProgress<SolverProgress>? progress,
        SolverProgressStage stage,
        int completedMilestones,
        string message,
        PolarSweepPointReference point)
    {
        progress?.Report(new SolverProgress(
            stage,
            completedMilestones,
            TotalMilestones: 5,
            message,
            point.PointIndex,
            point.PointCount,
            point.AngleOfAttackDegrees,
            SweepExecutionIndex: point.PointIndex,
            SweepAttemptNumber: 1));
    }
}
