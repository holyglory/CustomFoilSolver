using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Numerics.BoundaryConditions;
using CustomFoilSolver.Numerics.Fields;
using CustomFoilSolver.Numerics.Mesh;
using CustomFoilSolver.Numerics.Physics;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Surface;
using CustomFoilSolver.Numerics.Turbulence;
using CustomFoilSolver.Services;

var command = ValidationRunnerCommand.Parse(args);
switch (command)
{
    case ValidationStudyCommand study:
        await RunStudyAsync(study);
        break;
    case BenchmarkDebugPointCommand debugPoint:
        await RunDebugPointAsync(debugPoint);
        break;
    case MeshSvgCommand meshSvg:
        await MeshSvgExportService.RunAsync(meshSvg);
        break;
    default:
        throw new NotSupportedException($"Unsupported validation-runner command '{command.GetType().Name}'.");
}

static async Task RunStudyAsync(ValidationStudyCommand options)
{
    Directory.CreateDirectory(options.OutputRoot);

    var solver = new CustomFoilSolverFacade();
    var catalog = new BenchmarkCatalog();
    var benchmarkWriter = new BenchmarkArtifactWriter();
    var studyWriter = new ValidationStudyArtifactWriter();

    var cases = catalog.LoadCases()
        .Where(benchmarkCase => benchmarkCase.CaseId.StartsWith("uiuc-", StringComparison.Ordinal))
        .Where(benchmarkCase => options.SelectedCaseIds.Count == 0 || options.SelectedCaseIds.Contains(benchmarkCase.CaseId))
        .OrderBy(benchmarkCase => benchmarkCase.DisplayName, StringComparer.Ordinal)
        .ToArray();

    if (cases.Length == 0)
    {
        throw new InvalidOperationException("No UIUC validation cases were found in the benchmark catalog.");
    }

    Console.WriteLine($"Running {cases.Length} UIUC validation cases into '{options.OutputRoot}'.");
    var visualizationOptions = new VisualizationRequestOptions(
        VisualizationQualityPreset.DenseReview,
        options.ColumnCount,
        options.RowCount);
    var realizedQuality = visualizationOptions.ResolveRealizedQuality();
    var bundles = new List<ValidationStudyCaseBundle>(cases.Length);

    foreach (var benchmarkCase in cases)
    {
        Console.WriteLine($"- {benchmarkCase.CaseId}: solving and comparing against {benchmarkCase.ReferenceSource.SourceId}");
        var result = await solver.RunBenchmarkCaseAsync(benchmarkCase.CaseId);
        var comparisonArtifacts = benchmarkWriter.WriteCaseArtifacts(result, options.OutputRoot);

        Console.WriteLine($"  writing visualization bundles at {realizedQuality.ColumnCount}x{realizedQuality.RowCount}");
        var visualizationArtifacts = await solver.ExportBenchmarkVisualizationAsync(
            benchmarkCase.CaseId,
            options.OutputRoot,
            visualizationOptions);

        bundles.Add(new ValidationStudyCaseBundle(result, comparisonArtifacts, visualizationArtifacts));
    }

    var artifacts = studyWriter.Write(options.OutputRoot, bundles);
    Console.WriteLine();
    Console.WriteLine("Validation study complete.");
    Console.WriteLine($"Summary JSON: {artifacts.JsonSummaryPath}");
    Console.WriteLine($"Summary Markdown: {artifacts.MarkdownReportPath}");
    Console.WriteLine($"Summary CSV: {artifacts.CsvPath}");
    Console.WriteLine($"Workbook: {artifacts.WorkbookPath}");
}

static Task RunDebugPointAsync(BenchmarkDebugPointCommand options)
{
    Directory.CreateDirectory(options.OutputRoot);
    var outputDirectory = GetDebugOutputDirectory(options.OutputRoot, options.CaseId, options.AngleOfAttackDegrees);
    Directory.CreateDirectory(outputDirectory);

    try
    {
        var catalog = new BenchmarkCatalog();
        var benchmarkCase = catalog.GetCase(options.CaseId);
        var referenceData = catalog.LoadReferenceData(benchmarkCase);
        var referencePoint = referenceData.Points.Single(point => point.AngleOfAttackDegrees == options.AngleOfAttackDegrees);
        var baseRequest = catalog.CreateSingleCaseRequest(benchmarkCase, options.AngleOfAttackDegrees);
        var singleCaseRequest = new SingleCaseSolveRequest(
            baseRequest.Geometry,
            baseRequest.MeshPreset,
            ApplyDebugMeshOverrides(baseRequest.MeshOverrides, options),
            baseRequest.MeshOperatingPointHint,
            baseRequest.Medium,
            baseRequest.Freestream,
            baseRequest.ModelKind,
            baseRequest.Initialization,
            baseRequest.SolverOptions)
        {
            FlowRegime = baseRequest.FlowRegime,
            TransitionModel = baseRequest.TransitionModel,
        };
        var effectiveOptions = ResolveSolverOptions(singleCaseRequest.SolverOptions, options.IterationCap);
        if (options.PressureRelaxation is double
            || options.MomentumRelaxation is double
            || options.TurbulenceRelaxation is double
            || options.FlowPseudoTimeScale is double
            || options.TurbulencePseudoTimeScale is double
            || options.LinearSolverTolerance is double
            || options.LinearSolverMaximumIterations is int
            || options.PressureCorrectionTolerance is double
            || options.PressureCorrectionIterations is int
            || options.StartupFirstOrderIterations is int
            || options.EnableSecondOrderAfterStartup is bool)
        {
            var controls = effectiveOptions.NumericalControls;
            effectiveOptions = new TurbulentFlowSolverOptions(
                IterationCount: effectiveOptions.IterationCount,
                RelaxationFactor: effectiveOptions.RelaxationFactor,
                WarmStartIterations: effectiveOptions.WarmStartIterations,
                TerminationCriteria: effectiveOptions.TerminationCriteria,
                NumericalControls: new RansNumericalControls(
                    PressureRelaxation: options.PressureRelaxation ?? controls.PressureRelaxation,
                    MomentumRelaxation: options.MomentumRelaxation ?? controls.MomentumRelaxation,
                    TurbulenceRelaxation: options.TurbulenceRelaxation ?? controls.TurbulenceRelaxation,
                    FlowPseudoTimeScale: options.FlowPseudoTimeScale ?? controls.FlowPseudoTimeScale,
                    TurbulencePseudoTimeScale: options.TurbulencePseudoTimeScale ?? controls.TurbulencePseudoTimeScale,
                    LinearSolverTolerance: options.LinearSolverTolerance ?? controls.LinearSolverTolerance,
                    LinearSolverMaximumIterations: options.LinearSolverMaximumIterations ?? controls.LinearSolverMaximumIterations,
                    PressureCorrectionTolerance: options.PressureCorrectionTolerance ?? controls.PressureCorrectionTolerance,
                    MaximumPressureCorrectionIterations: options.PressureCorrectionIterations ?? controls.MaximumPressureCorrectionIterations,
                    StartupFirstOrderIterations: options.StartupFirstOrderIterations ?? controls.StartupFirstOrderIterations,
                    EnableSecondOrderAfterStartup: options.EnableSecondOrderAfterStartup ?? controls.EnableSecondOrderAfterStartup));
        }

        if (options.RelaxationFactor is double relaxationOverride)
        {
            effectiveOptions = new TurbulentFlowSolverOptions(
                IterationCount: effectiveOptions.IterationCount,
                RelaxationFactor: relaxationOverride,
                WarmStartIterations: effectiveOptions.WarmStartIterations,
                TerminationCriteria: effectiveOptions.TerminationCriteria,
                NumericalControls: effectiveOptions.NumericalControls);
        }

        if (options.WarmStartIterations is int warmStartOverride)
        {
            effectiveOptions = new TurbulentFlowSolverOptions(
                IterationCount: effectiveOptions.IterationCount,
                RelaxationFactor: effectiveOptions.RelaxationFactor,
                WarmStartIterations: warmStartOverride,
                TerminationCriteria: effectiveOptions.TerminationCriteria,
                NumericalControls: effectiveOptions.NumericalControls);
        }

        var geometryImporter = new GeometryImporter(new SeligParser());
        var sectionMesher = new SectionMesher();
        var steadySolver = new SteadyFlowSolver();
        var solver = new TurbulentFlowSolver();
        var forceIntegrator = new SurfaceForceIntegrator();

        var geometryResult = geometryImporter.Import(singleCaseRequest.Geometry);
        if (!geometryResult.Accepted || geometryResult.Geometry is null)
        {
            throw new InvalidOperationException($"Geometry import failed for benchmark case '{options.CaseId}'.");
        }

        var meshResult = sectionMesher.Generate(
            new MeshGenerationRequest(
                geometryResult.Geometry,
                singleCaseRequest.MeshPreset,
                singleCaseRequest.MeshOverrides,
                singleCaseRequest.MeshOperatingPointHint));
        if (meshResult.Mesh is null)
        {
            throw new InvalidOperationException($"Mesh generation failed for benchmark case '{options.CaseId}'.");
        }

        var preflight = SimulationCase.TryCreate(
            meshResult.Mesh,
            singleCaseRequest.Medium,
            singleCaseRequest.Freestream);
        if (!preflight.Accepted || preflight.Case is null)
        {
            throw new InvalidOperationException($"Simulation-case preflight failed for benchmark case '{options.CaseId}'.");
        }

        var topology = ControlVolumeMesh.FromSolverMesh(meshResult.Mesh);
        var warmStartIterations = Math.Max(effectiveOptions.WarmStartIterations, 1);
        var warmStartRelaxation = effectiveOptions.RelaxationFactor ?? LowMachFlowModel.Phase3Baseline.DefaultRelaxationFactor;
        var steadyBaseline = steadySolver.Run(
            preflight.Case,
            topology,
            new SteadyFlowSolverOptions(
                IterationCount: warmStartIterations,
                RelaxationFactor: 1.0,
                NumericalControls: ScaleControlsForWarmStart(
                    effectiveOptions.NumericalControls,
                    warmStartRelaxation)));
        var baselineWallDistance = WallDistanceField.Build(topology);
        var baselinePressure = BuildPressureSummary(
            steadyBaseline.Fields,
            steadyBaseline.FlowModel.HeatCapacityRatio,
            steadyBaseline.FreestreamBoundary.StaticPressure);
        var baselineForceSummary = TryIntegrateForceBreakdown(
            forceIntegrator,
            preflight.Case,
            topology,
            steadyBaseline.Fields,
            TurbulenceFieldState.Allocate(topology),
            baselineWallDistance,
            steadyBaseline.FlowModel,
            steadyBaseline.FreestreamBoundary);
        var runRequest = TurbulentRunRequest.Create(
            preflight.Case,
            singleCaseRequest.ModelKind,
            ResolveInitialization(singleCaseRequest, options),
            singleCaseRequest.FlowRegime,
            singleCaseRequest.TransitionModel);
        var solveState = solver.Run(runRequest, topology, effectiveOptions);
        var outcome = solver.CreateSingleRunOutcome(solveState);
        SingleRunResult? detailedOutputs = null;
        try
        {
            detailedOutputs = outcome.Outputs ?? solver.CreateSingleRunResult(solveState);
        }
        catch
        {
        }

        var wallDistances = solveState.WallDistance.DistanceToWall.ToArray();
        var runtimePressure = BuildPressureSummary(
            solveState.Fields,
            solveState.FlowModel.HeatCapacityRatio,
            solveState.FreestreamBoundary.StaticPressure);
        var runtimeForceSummary = TryIntegrateForceBreakdown(
            forceIntegrator,
            solveState.Case,
            solveState.Mesh,
            solveState.Fields,
            solveState.TurbulenceFields,
            solveState.WallDistance,
            solveState.FlowModel,
            solveState.FreestreamBoundary);
        var runtimeCellCenteredPressureForceSummary = TryIntegrateCellCenteredPressureBreakdown(
            solveState.Case,
            solveState.Mesh,
            solveState.Fields,
            solveState.FlowModel,
            solveState.FreestreamBoundary);
        var wallSurfaceBalance = BuildWallSurfaceBalance(topology);
        var warmStartResidual = steadyBaseline.IterationHistory.LastOrDefault();
        var debugArtifact = new
        {
            benchmarkCase.CaseId,
            benchmarkCase.DisplayName,
            AngleOfAttackDegrees = options.AngleOfAttackDegrees,
            ExpectedRuntimeStatus = referencePoint.ExpectedRuntimeStatus,
            RuntimeStatus = solveState.Status,
            Termination = solveState.TerminationEvidence,
            Reference = new
            {
                referencePoint.Lift,
                referencePoint.Drag,
                referencePoint.Cx,
                referencePoint.Cy,
                referencePoint.Notes,
            },
            Runtime = detailedOutputs is null ? null : new
            {
                detailedOutputs.Lift,
                detailedOutputs.Drag,
                detailedOutputs.Cx,
                detailedOutputs.Cy,
                detailedOutputs.ReferenceArea,
                CpByBody = detailedOutputs.CpByBody,
                Forces = runtimeForceSummary,
                CellCenteredPressureForces = runtimeCellCenteredPressureForceSummary,
            },
            WarmStart = new
            {
                steadyBaseline.IterationHistory.Count,
                Pressure = baselinePressure,
                LastResidual = warmStartResidual, Forces = baselineForceSummary,
            },
            Mesh = new
            {
                topology.CellCount,
                topology.FaceCount,
                topology.BoundaryZoneCount,
                meshResult.Recipe.ReferenceChord,
                RequestedOverrides = singleCaseRequest.MeshOverrides,
                meshResult.Recipe.OverrideSummary,
                meshResult.Recipe.WallSpacing,
            },
            WallSurfaceBalance = wallSurfaceBalance,
            WallDistance = new
            {
                Minimum = solveState.WallDistance.MinimumDistance,
                Maximum = wallDistances.Max(),
                Mean = wallDistances.Average(),
            },
            Turbulence = new
            {
                MaximumEddyViscosity = solveState.TurbulenceFields.EddyViscosity.Max(),
                MaximumSpecificDissipation = solveState.TurbulenceFields.SpecificDissipationRate.Max(),
                MaximumTurbulentKineticEnergy = solveState.TurbulenceFields.TurbulentKineticEnergy.Max(),
            },
            Pressure = runtimePressure,
            Solver = new
            {
                effectiveOptions.IterationCount,
                effectiveOptions.RelaxationFactor,
                effectiveOptions.WarmStartIterations,
                effectiveOptions.NumericalControls,
            },
            ResidualHistory = outcome.Evidence.ResidualHistory,
            ForceHistory = outcome.Evidence.ForceHistory,
            Warnings = outcome.Warnings,
        };

        var jsonPath = Path.Combine(outputDirectory, "debug-point.json");
        var markdownPath = Path.Combine(outputDirectory, "debug-point.md");

        File.WriteAllText(jsonPath, JsonSerializer.Serialize(debugArtifact, CreateDebugJsonOptions()));
        File.WriteAllText(markdownPath, BuildMarkdownSummary(benchmarkCase, referencePoint, meshResult.Recipe, singleCaseRequest.MeshOverrides, effectiveOptions, steadyBaseline, baselinePressure, baselineForceSummary, solveState, detailedOutputs, runtimePressure, runtimeForceSummary, runtimeCellCenteredPressureForceSummary, outputDirectory));

        Console.WriteLine($"Debug point artifact JSON: {jsonPath}");
        Console.WriteLine($"Debug point artifact Markdown: {markdownPath}");
    }
    catch (Exception exception)
    {
        var failureArtifact = new
        {
            options.CaseId,
            options.AngleOfAttackDegrees,
            options.IterationCap,
            options.SurfacePointsPerBody,
            options.WarmStartIterations,
            options.RelaxationFactor,
            options.PressureCorrectionIterations,
            options.MaximumBackgroundIntervalsPerAxis,
            options.TopologyKind,
            options.FirstLayerHeight,
            options.LayerGrowthFactor,
            options.WallLayerCount,
            options.WakeLengthInReferenceChords,
            options.FarfieldRadiusInReferenceChords,
            options.NearBodyRefinementBandThicknessInReferenceChords,
            options.NearBodyTargetCellSizeInReferenceChords,
            options.NearBodyGlobalXAxisBandThicknessInReferenceChords,
            options.NearBodyGlobalYAxisBandThicknessInReferenceChords,
            options.NearBodyGlobalXAxisTargetCellSizeInReferenceChords,
            options.NearBodyGlobalYAxisTargetCellSizeInReferenceChords,
            options.BodyIntersectingCellMaximumSizeRatio,
            options.LeadingEdgeRefinementRadiusInReferenceChords,
            options.TrailingEdgeRefinementRadiusInReferenceChords,
            options.TurbulenceIntensity,
            options.TurbulenceLengthScaleMeters,
            options.PressureRelaxation,
            options.MomentumRelaxation,
            options.TurbulenceRelaxation,
            options.FlowPseudoTimeScale,
            options.TurbulencePseudoTimeScale,
            options.LinearSolverTolerance,
            options.LinearSolverMaximumIterations,
            options.PressureCorrectionTolerance,
            options.StartupFirstOrderIterations,
            options.EnableSecondOrderAfterStartup,
            Failure = exception.ToString(),
        };
        var jsonPath = Path.Combine(outputDirectory, "debug-point.json");
        var markdownPath = Path.Combine(outputDirectory, "debug-point.md");
        File.WriteAllText(jsonPath, JsonSerializer.Serialize(failureArtifact, CreateDebugJsonOptions()));
        File.WriteAllText(
            markdownPath,
            "# benchmark debug point failure" + Environment.NewLine + Environment.NewLine + "```text" + Environment.NewLine + exception + Environment.NewLine + "```");
        Console.WriteLine($"Debug point failure artifact JSON: {jsonPath}");
        Console.WriteLine($"Debug point failure artifact Markdown: {markdownPath}");
    }
    return Task.CompletedTask;
}

static TurbulentFlowSolverOptions ResolveSolverOptions(TurbulentFlowSolverOptions? baseline, int? iterationCapOverride)
{
    var effective = baseline ?? new TurbulentFlowSolverOptions();
    return iterationCapOverride is null
        ? effective
        : new TurbulentFlowSolverOptions(
            IterationCount: iterationCapOverride.Value,
            RelaxationFactor: effective.RelaxationFactor,
            WarmStartIterations: effective.WarmStartIterations,
            TerminationCriteria: effective.TerminationCriteria,
            NumericalControls: effective.NumericalControls);
}

static RansNumericalControls ScaleControlsForWarmStart(
    RansNumericalControls controls,
    double warmStartScale)
{
    var scale = Math.Clamp(warmStartScale, 0.05, 1.0);
    return new RansNumericalControls(
        PressureRelaxation: Math.Clamp(controls.PressureRelaxation * scale, 0.05, 1.0),
        MomentumRelaxation: Math.Clamp(controls.MomentumRelaxation * scale, 0.05, 1.0),
        TurbulenceRelaxation: Math.Clamp(controls.TurbulenceRelaxation * scale, 0.05, 1.0),
        FlowPseudoTimeScale: controls.FlowPseudoTimeScale,
        TurbulencePseudoTimeScale: controls.TurbulencePseudoTimeScale,
        LinearSolverTolerance: controls.LinearSolverTolerance,
        LinearSolverMaximumIterations: controls.LinearSolverMaximumIterations,
        PressureCorrectionTolerance: controls.PressureCorrectionTolerance,
        MaximumPressureCorrectionIterations: controls.MaximumPressureCorrectionIterations,
        StartupFirstOrderIterations: controls.StartupFirstOrderIterations,
        EnableSecondOrderAfterStartup: controls.EnableSecondOrderAfterStartup);
}

static MeshGenerationOverrides? ApplyDebugMeshOverrides(
    MeshGenerationOverrides? baseline,
    BenchmarkDebugPointCommand options)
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

static string GetDebugOutputDirectory(string outputRoot, string caseId, double angleOfAttackDegrees)
{
    var safeAngle = angleOfAttackDegrees.ToString("0.###", CultureInfo.InvariantCulture).Replace('-', 'm').Replace('.', 'p');
    return Path.Combine(outputRoot, $"{caseId}-alpha-{safeAngle}");
}

static JsonSerializerOptions CreateDebugJsonOptions()
{
    return new JsonSerializerOptions
    {
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };
}

static string BuildMarkdownSummary(
    BenchmarkCaseDefinition benchmarkCase,
    BenchmarkReferencePoint referencePoint,
    MeshRecipeMetadata meshRecipe,
    MeshGenerationOverrides? meshOverrides,
    TurbulentFlowSolverOptions solverOptions,
    SteadySolveState steadyBaseline,
    DebugPressureSummary baselinePressure,
    SurfaceForceBreakdownSummary? baselineForceSummary,
    TurbulentSolveState solveState,
    SingleRunResult? outputs,
    DebugPressureSummary runtimePressure,
    SurfaceForceBreakdownSummary? runtimeForceSummary,
    SurfaceForceBreakdownSummary? runtimeCellCenteredPressureForceSummary,
    string outputDirectory)
{
    var builder = new StringBuilder();
    builder.AppendLine($"# {benchmarkCase.CaseId} debug point");
    builder.AppendLine();
    builder.AppendLine($"- case: `{benchmarkCase.DisplayName}`");
    builder.AppendLine($"- alpha: `{referencePoint.AngleOfAttackDegrees}`");
    builder.AppendLine($"- expected status: `{referencePoint.ExpectedRuntimeStatus}`");
    builder.AppendLine($"- runtime status: `{solveState.Status}`");
    builder.AppendLine($"- termination reason: `{solveState.TerminationEvidence.ReasonCode}`");
    builder.AppendLine($"- mesh override summary: `{meshRecipe.OverrideSummary}`");
    builder.AppendLine($"- wall-spacing assumption: `{meshRecipe.WallSpacing.AssumptionId}`");
    builder.AppendLine($"- wall first layer / target y+: `{meshRecipe.WallSpacing.FirstLayerHeight}` / `{meshRecipe.WallSpacing.TargetWallYPlus}`");
    if (meshOverrides is not null)
    {
        builder.AppendLine($"- requested topology override: `{meshOverrides.TopologyKind?.ToString() ?? "baseline"}`");
        builder.AppendLine($"- requested background intervals / surface points: `{meshOverrides.MaximumBackgroundIntervalsPerAxis?.ToString() ?? "baseline"}` / `{meshOverrides.TargetSurfacePointsPerBody?.ToString() ?? "baseline"}`");
        builder.AppendLine($"- requested wall-layer count: `{meshOverrides.WallLayerCount?.ToString() ?? "baseline"}`");
        builder.AppendLine($"- requested layer growth factor: `{meshOverrides.LayerGrowthFactor?.ToString() ?? "baseline"}`");
        builder.AppendLine($"- requested near-body band / target cell size: `{meshOverrides.NearBodyRefinementBandThicknessInReferenceChords?.ToString() ?? "baseline"}` / `{meshOverrides.NearBodyTargetCellSizeInReferenceChords?.ToString() ?? "baseline"}`");
        builder.AppendLine($"- requested global near-body x band / x cell size: `{meshOverrides.NearBodyGlobalXAxisBandThicknessInReferenceChords?.ToString() ?? "baseline"}` / `{meshOverrides.NearBodyGlobalXAxisTargetCellSizeInReferenceChords?.ToString() ?? "baseline"}`");
        builder.AppendLine($"- requested global near-body y band / y cell size: `{meshOverrides.NearBodyGlobalYAxisBandThicknessInReferenceChords?.ToString() ?? "baseline"}` / `{meshOverrides.NearBodyGlobalYAxisTargetCellSizeInReferenceChords?.ToString() ?? "baseline"}`");
        builder.AppendLine($"- requested body-cut-cell comparable size ratio: `{meshOverrides.BodyIntersectingCellMaximumSizeRatio?.ToString() ?? "baseline"}`");
        builder.AppendLine($"- requested LE / TE refinement radii: `{meshOverrides.LeadingEdgeRefinementRadiusInReferenceChords?.ToString() ?? "baseline"}` / `{meshOverrides.TrailingEdgeRefinementRadiusInReferenceChords?.ToString() ?? "baseline"}`");
        builder.AppendLine($"- requested wake length / farfield radius: `{meshOverrides.WakeLengthInReferenceChords?.ToString() ?? "baseline"}` / `{meshOverrides.FarfieldRadiusInReferenceChords?.ToString() ?? "baseline"}`");
    }

    builder.AppendLine($"- warm-start iterations: `{steadyBaseline.IterationHistory.Count}`");
    builder.AppendLine($"- iteration cap / relaxation factor: `{solverOptions.IterationCount}` / `{solverOptions.RelaxationFactor?.ToString() ?? "baseline"}`");
    builder.AppendLine($"- turbulence intensity / length scale: `{solveState.Request.Initialization.TurbulenceIntensity}` / `{solveState.Request.Initialization.LengthScaleMeters}`");
    builder.AppendLine($"- pressure / momentum / turbulence relaxation: `{solverOptions.NumericalControls.PressureRelaxation}` / `{solverOptions.NumericalControls.MomentumRelaxation}` / `{solverOptions.NumericalControls.TurbulenceRelaxation}`");
    builder.AppendLine($"- flow / turbulence pseudo-time scales: `{solverOptions.NumericalControls.FlowPseudoTimeScale}` / `{solverOptions.NumericalControls.TurbulencePseudoTimeScale}`");
    builder.AppendLine($"- pressure-correction tolerance / max sweeps: `{solverOptions.NumericalControls.PressureCorrectionTolerance}` / `{solverOptions.NumericalControls.MaximumPressureCorrectionIterations}`");
    builder.AppendLine($"- startup first-order iterations / second-order enabled: `{solverOptions.NumericalControls.StartupFirstOrderIterations}` / `{solverOptions.NumericalControls.EnableSecondOrderAfterStartup}`");
    builder.AppendLine($"- wall distance min/max: `{solveState.WallDistance.MinimumDistance}` / `{solveState.WallDistance.DistanceToWall.Max()}`");
    builder.AppendLine($"- max mu_t: `{solveState.TurbulenceFields.EddyViscosity.Max()}`");
    builder.AppendLine($"- warm-start pressure gauge min/max: `{baselinePressure.MinimumGaugePressure}` / `{baselinePressure.MaximumGaugePressure}`");
    builder.AppendLine($"- runtime pressure gauge min/max: `{runtimePressure.MinimumGaugePressure}` / `{runtimePressure.MaximumGaugePressure}`");
    builder.AppendLine($"- runtime pressure-floor active cells: `{solveState.IterationHistory.LastOrDefault()?.PressureFloorActiveCellCount ?? 0}`");
    builder.AppendLine($"- runtime pressure-floor hits this run: `{solveState.IterationHistory.Sum(sample => sample.PressureFloorHitCount)}`");
    foreach (var surfaceBalance in BuildWallSurfaceBalance(solveState.Mesh))
    {
        builder.AppendLine($"- wall surface `{surfaceBalance.BodyId}` normal balance: `({surfaceBalance.NormalBalanceX}, {surfaceBalance.NormalBalanceY})`, relative `{surfaceBalance.RelativeNormalBalance}`");
    }

    var warmStartResidual = steadyBaseline.IterationHistory.LastOrDefault();
    if (warmStartResidual is not null)
    {
        builder.AppendLine($"- warm-start max mass residual: `{warmStartResidual.MaximumMassResidual}`");
        builder.AppendLine($"- warm-start max pressure correction: `{warmStartResidual.MaximumPressureCorrection}`");
    }

    if (baselineForceSummary is not null)
    {
        builder.AppendLine($"- warm-start total force X/Y: `{baselineForceSummary.TotalForceX}` / `{baselineForceSummary.TotalForceY}`");
        builder.AppendLine($"- warm-start pressure force X/Y: `{baselineForceSummary.PressureForceX}` / `{baselineForceSummary.PressureForceY}`");
        builder.AppendLine($"- warm-start shear force X/Y: `{baselineForceSummary.ShearForceX}` / `{baselineForceSummary.ShearForceY}`");
        builder.AppendLine($"- warm-start pressure lift/drag: `{baselineForceSummary.PressureLift}` / `{baselineForceSummary.PressureDrag}`");
        builder.AppendLine($"- warm-start shear lift/drag: `{baselineForceSummary.ShearLift}` / `{baselineForceSummary.ShearDrag}`");
        builder.AppendLine($"- warm-start total lift/drag: `{baselineForceSummary.TotalLift}` / `{baselineForceSummary.TotalDrag}`");
        builder.AppendLine($"- warm-start pressure Cx/Cy: `{baselineForceSummary.PressureCx}` / `{baselineForceSummary.PressureCy}`");
        builder.AppendLine($"- warm-start shear Cx/Cy: `{baselineForceSummary.ShearCx}` / `{baselineForceSummary.ShearCy}`");
        builder.AppendLine($"- warm-start total Cx/Cy: `{baselineForceSummary.TotalCx}` / `{baselineForceSummary.TotalCy}`");
    }

    if (outputs is not null)
    {
        builder.AppendLine($"- runtime lift/drag: `{outputs.Lift}` / `{outputs.Drag}`");
        builder.AppendLine($"- runtime Cx/Cy: `{outputs.Cx}` / `{outputs.Cy}`");
        builder.AppendLine($"- reference lift/drag: `{referencePoint.Lift}` / `{referencePoint.Drag}`");
        builder.AppendLine($"- reference Cx/Cy: `{referencePoint.Cx}` / `{referencePoint.Cy}`");
    }

    if (runtimeForceSummary is not null)
    {
        builder.AppendLine($"- runtime total force X/Y: `{runtimeForceSummary.TotalForceX}` / `{runtimeForceSummary.TotalForceY}`");
        builder.AppendLine($"- runtime pressure force X/Y: `{runtimeForceSummary.PressureForceX}` / `{runtimeForceSummary.PressureForceY}`");
        builder.AppendLine($"- runtime shear force X/Y: `{runtimeForceSummary.ShearForceX}` / `{runtimeForceSummary.ShearForceY}`");
        builder.AppendLine($"- runtime pressure lift/drag: `{runtimeForceSummary.PressureLift}` / `{runtimeForceSummary.PressureDrag}`");
        builder.AppendLine($"- runtime shear lift/drag: `{runtimeForceSummary.ShearLift}` / `{runtimeForceSummary.ShearDrag}`");
        builder.AppendLine($"- runtime total lift/drag: `{runtimeForceSummary.TotalLift}` / `{runtimeForceSummary.TotalDrag}`");
        builder.AppendLine($"- runtime pressure Cx/Cy: `{runtimeForceSummary.PressureCx}` / `{runtimeForceSummary.PressureCy}`");
        builder.AppendLine($"- runtime shear Cx/Cy: `{runtimeForceSummary.ShearCx}` / `{runtimeForceSummary.ShearCy}`");
        builder.AppendLine($"- runtime total Cx/Cy: `{runtimeForceSummary.TotalCx}` / `{runtimeForceSummary.TotalCy}`");
    }

    if (runtimeCellCenteredPressureForceSummary is not null)
    {
        builder.AppendLine($"- runtime cell-centered pressure force X/Y: `{runtimeCellCenteredPressureForceSummary.PressureForceX}` / `{runtimeCellCenteredPressureForceSummary.PressureForceY}`");
        builder.AppendLine($"- runtime cell-centered pressure lift/drag: `{runtimeCellCenteredPressureForceSummary.PressureLift}` / `{runtimeCellCenteredPressureForceSummary.PressureDrag}`");
        builder.AppendLine($"- runtime cell-centered pressure Cx/Cy: `{runtimeCellCenteredPressureForceSummary.PressureCx}` / `{runtimeCellCenteredPressureForceSummary.PressureCy}`");
    }

    builder.AppendLine();
    builder.AppendLine($"Artifacts written to `{outputDirectory}`.");
    return builder.ToString();
}

static SurfaceForceBreakdownSummary? TryIntegrateForceBreakdown(
    SurfaceForceIntegrator forceIntegrator,
    SimulationCase simulationCase,
    ControlVolumeMesh mesh,
    FlowFieldState fields,
    TurbulenceFieldState turbulenceFields,
    WallDistanceField wallDistance,
    LowMachFlowModel flowModel,
    FreestreamBoundaryCondition freestreamBoundary)
{
    try
    {
        return forceIntegrator.IntegrateBreakdown(
            simulationCase,
            mesh,
            fields,
            turbulenceFields,
            wallDistance,
            flowModel,
            freestreamBoundary);
    }
    catch
    {
        return null;
    }
}

static SurfaceForceBreakdownSummary? TryIntegrateCellCenteredPressureBreakdown(
    SimulationCase simulationCase,
    ControlVolumeMesh mesh,
    FlowFieldState fields,
    LowMachFlowModel flowModel,
    FreestreamBoundaryCondition freestreamBoundary)
{
    try
    {
        var pressureForceX = 0.0;
        var pressureForceY = 0.0;
        var freestreamStaticPressure = freestreamBoundary.StaticPressure;
        for (var faceIndex = 0; faceIndex < mesh.FaceCount; faceIndex++)
        {
            var zoneIndex = mesh.FaceBoundaryZoneIndices[faceIndex];
            if (zoneIndex < 0)
            {
                continue;
            }

            var zone = mesh.BoundaryZones[zoneIndex];
            if (zone.BoundaryType != SolverBoundaryType.Wall)
            {
                continue;
            }

            var cellIndex = mesh.FaceLeftCellIndices[faceIndex];
            var wallStaticPressure = ComputeStaticPressure(fields, cellIndex, flowModel.HeatCapacityRatio);
            var pressureForce = (wallStaticPressure - freestreamStaticPressure) * mesh.FaceLength[faceIndex];
            pressureForceX += pressureForce * mesh.FaceNormalX[faceIndex];
            pressureForceY += pressureForce * mesh.FaceNormalY[faceIndex];
        }

        var dragAxis = simulationCase.Freestream.Direction;
        var liftAxisX = -dragAxis.Y;
        var liftAxisY = dragAxis.X;
        var pressureLift = (pressureForceX * liftAxisX) + (pressureForceY * liftAxisY);
        var pressureDrag = (pressureForceX * dragAxis.X) + (pressureForceY * dragAxis.Y);
        var dynamicPressure = 0.5
            * freestreamBoundary.Density
            * freestreamBoundary.SpeedMetersPerSecond
            * freestreamBoundary.SpeedMetersPerSecond;
        var referenceArea = simulationCase.Mesh.Recipe.ReferenceChord;
        var denominator = dynamicPressure * referenceArea;

        return new SurfaceForceBreakdownSummary(
            PressureForceX: pressureForceX,
            PressureForceY: pressureForceY,
            ShearForceX: 0.0,
            ShearForceY: 0.0,
            TotalForceX: pressureForceX,
            TotalForceY: pressureForceY,
            PressureLift: pressureLift,
            PressureDrag: pressureDrag,
            ShearLift: 0.0,
            ShearDrag: 0.0,
            TotalLift: pressureLift,
            TotalDrag: pressureDrag,
            PressureCx: pressureDrag / denominator,
            PressureCy: pressureLift / denominator,
            ShearCx: 0.0,
            ShearCy: 0.0,
            TotalCx: pressureDrag / denominator,
            TotalCy: pressureLift / denominator,
            ReferenceArea: referenceArea,
            DynamicPressure: dynamicPressure);
    }
    catch
    {
        return null;
    }
}

static TurbulenceInitializationPolicy? ResolveInitialization(
    SingleCaseSolveRequest singleCaseRequest,
    BenchmarkDebugPointCommand options)
{
    if (options.TurbulenceIntensity is null && options.TurbulenceLengthScaleMeters is null)
    {
        return singleCaseRequest.Initialization;
    }

    var baselineInitialization = singleCaseRequest.Initialization
        ?? TurbulenceInitializationPolicy.CreateDocumentedDefault(singleCaseRequest.Geometry.PhysicalReferenceChord);

    return TurbulenceInitializationPolicy.Explicit(
        options.TurbulenceIntensity ?? baselineInitialization.TurbulenceIntensity,
        options.TurbulenceLengthScaleMeters ?? baselineInitialization.LengthScaleMeters);
}

static DebugPressureSummary BuildPressureSummary(
    FlowFieldState fields,
    double heatCapacityRatio,
    double referenceStaticPressure)
{
    var minimumStaticPressure = double.PositiveInfinity;
    var maximumStaticPressure = double.NegativeInfinity;
    var minimumGaugePressure = double.PositiveInfinity;
    var maximumGaugePressure = double.NegativeInfinity;
    var gaugePressureFloor = -0.80 * referenceStaticPressure;
    var cellCountAtPressureFloor = 0;

    for (var cellIndex = 0; cellIndex < fields.CellCount; cellIndex++)
    {
        var staticPressure = ComputeStaticPressure(fields, cellIndex, heatCapacityRatio);
        var gaugePressure = staticPressure - referenceStaticPressure;
        minimumStaticPressure = Math.Min(minimumStaticPressure, staticPressure);
        maximumStaticPressure = Math.Max(maximumStaticPressure, staticPressure);
        minimumGaugePressure = Math.Min(minimumGaugePressure, gaugePressure);
        maximumGaugePressure = Math.Max(maximumGaugePressure, gaugePressure);
        if (gaugePressure <= gaugePressureFloor + 1.0e-9)
        {
            cellCountAtPressureFloor++;
        }
    }

    return new DebugPressureSummary(
        minimumStaticPressure,
        maximumStaticPressure,
        minimumGaugePressure,
        maximumGaugePressure,
        referenceStaticPressure,
        gaugePressureFloor,
        cellCountAtPressureFloor);
}

static double ComputeStaticPressure(FlowFieldState fields, int cellIndex, double heatCapacityRatio)
{
    var density = fields.Density[cellIndex];
    var velocityX = fields.GetVelocityX(cellIndex);
    var velocityY = fields.GetVelocityY(cellIndex);
    var kineticEnergy = 0.5 * density * ((velocityX * velocityX) + (velocityY * velocityY));
    var internalEnergy = Math.Max(fields.TotalEnergy[cellIndex] - kineticEnergy, 0.0);
    return Math.Max((heatCapacityRatio - 1.0) * internalEnergy, 1.0e-9);
}

static IReadOnlyList<WallSurfaceBalanceSummary> BuildWallSurfaceBalance(ControlVolumeMesh mesh)
{
    return mesh.GetWallSurfaces()
        .Select(surface =>
        {
            var balanceX = 0.0;
            var balanceY = 0.0;
            var perimeter = 0.0;
            foreach (var faceIndex in surface.OrderedFaceIndices)
            {
                var faceLength = mesh.FaceLength[faceIndex];
                balanceX += mesh.FaceNormalX[faceIndex] * faceLength;
                balanceY += mesh.FaceNormalY[faceIndex] * faceLength;
                perimeter += faceLength;
            }

            return new WallSurfaceBalanceSummary(
                surface.BodyId,
                surface.DisplayName,
                surface.InputOrder,
                surface.OrderedFaceIndices.Count,
                balanceX,
                balanceY,
                perimeter,
                Math.Sqrt((balanceX * balanceX) + (balanceY * balanceY)) / Math.Max(perimeter, 1.0e-9));
        })
        .ToArray();
}

internal abstract record ValidationRunnerCommand
{
    public static ValidationRunnerCommand Parse(string[] args)
    {
        if (args.Length > 0 && string.Equals(args[0], "mesh-svg", StringComparison.OrdinalIgnoreCase))
        {
            return MeshSvgCommand.Parse(args[1..]);
        }

        if (args.Length > 0 && string.Equals(args[0], "debug-point", StringComparison.OrdinalIgnoreCase))
        {
            return BenchmarkDebugPointCommand.Parse(args[1..]);
        }

        if (args.Length > 0 && string.Equals(args[0], "study", StringComparison.OrdinalIgnoreCase))
        {
            return ValidationStudyCommand.Parse(args[1..]);
        }

        return ValidationStudyCommand.Parse(args);
    }
}

internal sealed record ValidationStudyCommand(
    string OutputRoot,
    int ColumnCount,
    int RowCount,
    IReadOnlySet<string> SelectedCaseIds) : ValidationRunnerCommand
{
    public static new ValidationStudyCommand Parse(string[] args)
    {
        var outputRoot = Path.Combine(Environment.CurrentDirectory, "artifacts", "validation-study", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        var columnCount = 320;
        var rowCount = 240;
        var selectedCaseIds = new SortedSet<string>(StringComparer.Ordinal);

        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--output" when index + 1 < args.Length: outputRoot = Path.GetFullPath(args[++index]); break;
                case "--columns" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedColumns): columnCount = parsedColumns; break;
                case "--rows" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedRows): rowCount = parsedRows; break;
                case "--case" when index + 1 < args.Length: selectedCaseIds.Add(args[++index]); break;
                default: throw new ArgumentException("Unsupported study argument '" + args[index] + "'. Supported arguments are --output, --columns, --rows, and --case.");
            }
        }

        return new ValidationStudyCommand(outputRoot, columnCount, rowCount, selectedCaseIds);
    }
}

internal sealed record BenchmarkDebugPointCommand(
    string CaseId,
    double AngleOfAttackDegrees,
    string OutputRoot,
    int? IterationCap,
    int? SurfacePointsPerBody,
    int? MaximumBackgroundIntervalsPerAxis,
    int? WarmStartIterations,
    double? RelaxationFactor,
    int? PressureCorrectionIterations,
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
    double? TrailingEdgeRefinementRadiusInReferenceChords,
    double? TurbulenceIntensity,
    double? TurbulenceLengthScaleMeters,
    double? PressureRelaxation,
    double? MomentumRelaxation,
    double? TurbulenceRelaxation,
    double? FlowPseudoTimeScale,
    double? TurbulencePseudoTimeScale,
    double? LinearSolverTolerance,
    int? LinearSolverMaximumIterations,
    double? PressureCorrectionTolerance,
    int? StartupFirstOrderIterations,
    bool? EnableSecondOrderAfterStartup) : ValidationRunnerCommand
{
    public static new BenchmarkDebugPointCommand Parse(string[] args)
    {
        string? caseId = null;
        double? angleOfAttack = null;
        var outputRoot = Path.Combine(Environment.CurrentDirectory, "artifacts", "benchmark-debug", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        int? iterationCap = null;
        int? surfacePointsPerBody = null;
        int? maximumBackgroundIntervalsPerAxis = null;
        int? warmStartIterations = null;
        double? relaxationFactor = null;
        int? pressureCorrectionIterations = null;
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
        double? turbulenceIntensity = null;
        double? turbulenceLengthScaleMeters = null;
        double? pressureRelaxation = null;
        double? momentumRelaxation = null;
        double? turbulenceRelaxation = null;
        double? flowPseudoTimeScale = null;
        double? turbulencePseudoTimeScale = null;
        double? linearSolverTolerance = null;
        int? linearSolverMaximumIterations = null;
        double? pressureCorrectionTolerance = null;
        int? startupFirstOrderIterations = null;
        bool? enableSecondOrderAfterStartup = null;

        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--case" when index + 1 < args.Length: caseId = args[++index]; break;
                case "--alpha" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedAlpha): angleOfAttack = parsedAlpha; break;
                case "--output" when index + 1 < args.Length: outputRoot = Path.GetFullPath(args[++index]); break;
                case "--iteration-cap" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedIterationCap): iterationCap = parsedIterationCap; break;
                case "--surface-points" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedSurfacePoints): surfacePointsPerBody = parsedSurfacePoints; break;
                case "--max-background-intervals" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedMaximumBackgroundIntervals): maximumBackgroundIntervalsPerAxis = parsedMaximumBackgroundIntervals; break;
                case "--warm-start-iterations" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedWarmStartIterations): warmStartIterations = parsedWarmStartIterations; break;
                case "--relaxation-factor" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedRelaxationFactor): relaxationFactor = parsedRelaxationFactor; break;
                case "--pressure-relaxation" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedPressureRelaxation): pressureRelaxation = parsedPressureRelaxation; break;
                case "--momentum-relaxation" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedMomentumRelaxation): momentumRelaxation = parsedMomentumRelaxation; break;
                case "--turbulence-relaxation" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedTurbulenceRelaxation): turbulenceRelaxation = parsedTurbulenceRelaxation; break;
                case "--flow-pseudotime-scale" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedFlowPseudoTimeScale): flowPseudoTimeScale = parsedFlowPseudoTimeScale; break;
                case "--turbulence-pseudotime-scale" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedTurbulencePseudoTimeScale): turbulencePseudoTimeScale = parsedTurbulencePseudoTimeScale; break;
                case "--linear-solver-tolerance" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedLinearSolverTolerance): linearSolverTolerance = parsedLinearSolverTolerance; break;
                case "--linear-solver-iterations" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedLinearSolverMaximumIterations): linearSolverMaximumIterations = parsedLinearSolverMaximumIterations; break;
                case "--pressure-correction-tolerance" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedPressureCorrectionTolerance): pressureCorrectionTolerance = parsedPressureCorrectionTolerance; break;
                case "--pressure-correction-iterations" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedPressureCorrectionIterations): pressureCorrectionIterations = parsedPressureCorrectionIterations; break;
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
                case "--turbulence-intensity" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedTurbulenceIntensity): turbulenceIntensity = parsedTurbulenceIntensity; break;
                case "--turbulence-length-scale" when index + 1 < args.Length && double.TryParse(args[++index], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsedTurbulenceLengthScale): turbulenceLengthScaleMeters = parsedTurbulenceLengthScale; break;
                case "--startup-first-order-iterations" when index + 1 < args.Length && int.TryParse(args[++index], out var parsedStartupIterations): startupFirstOrderIterations = parsedStartupIterations; break;
                case "--disable-second-order": enableSecondOrderAfterStartup = false; break;
                case "--enable-second-order": enableSecondOrderAfterStartup = true; break;
                default: throw new ArgumentException("Unsupported debug-point argument '" + args[index] + "'. Supported arguments are --case, --alpha, --output, --iteration-cap, --surface-points, --max-background-intervals, --warm-start-iterations, --relaxation-factor, --pressure-relaxation, --momentum-relaxation, --turbulence-relaxation, --flow-pseudotime-scale, --turbulence-pseudotime-scale, --linear-solver-tolerance, --linear-solver-iterations, --pressure-correction-tolerance, --pressure-correction-iterations, --topology, --first-layer-height, --layer-growth-factor, --wall-layer-count, --wake-length, --farfield-radius, --near-body-band, --near-body-target-cell-size, --near-body-global-x-band, --near-body-global-y-band, --near-body-global-x-cell-size, --near-body-global-y-cell-size, --body-cut-cell-ratio, --leading-edge-radius, --trailing-edge-radius, --turbulence-intensity, --turbulence-length-scale, --startup-first-order-iterations, --disable-second-order, and --enable-second-order.");
            }
        }

        if (string.IsNullOrWhiteSpace(caseId) || angleOfAttack is null)
        {
            throw new ArgumentException("Debug-point mode requires --case <id> and --alpha <degrees>.");
        }

        return new BenchmarkDebugPointCommand(
            caseId,
            angleOfAttack.Value,
            outputRoot,
            iterationCap,
            surfacePointsPerBody,
            maximumBackgroundIntervalsPerAxis,
            warmStartIterations,
            relaxationFactor,
            pressureCorrectionIterations,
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
            trailingEdgeRefinementRadiusInReferenceChords,
            turbulenceIntensity,
            turbulenceLengthScaleMeters,
            pressureRelaxation,
            momentumRelaxation,
            turbulenceRelaxation,
            flowPseudoTimeScale,
            turbulencePseudoTimeScale,
            linearSolverTolerance,
            linearSolverMaximumIterations,
            pressureCorrectionTolerance,
            startupFirstOrderIterations,
            enableSecondOrderAfterStartup);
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
}

internal sealed record DebugPressureSummary(
    double MinimumStaticPressure,
    double MaximumStaticPressure,
    double MinimumGaugePressure,
    double MaximumGaugePressure,
    double ReferenceStaticPressure,
    double GaugePressureFloor,
    int CellCountAtPressureFloor);

internal sealed record WallSurfaceBalanceSummary(
    string BodyId,
    string DisplayName,
    int InputOrder,
    int FaceCount,
    double NormalBalanceX,
    double NormalBalanceY,
    double Perimeter,
    double RelativeNormalBalance);
