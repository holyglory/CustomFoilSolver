using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Benchmarks;

public sealed class BenchmarkConvergenceRunner
{
    private readonly CustomFoilSolverFacade solverFacade;
    private readonly BenchmarkCatalog catalog;

    public BenchmarkConvergenceRunner(
        CustomFoilSolverFacade solverFacade,
        BenchmarkCatalog? catalog = null)
    {
        this.solverFacade = solverFacade ?? throw new ArgumentNullException(nameof(solverFacade));
        this.catalog = catalog ?? new BenchmarkCatalog();
    }

    public BenchmarkConvergenceStudyResult RunStudy(
        string caseId,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        cancellationToken.ThrowIfCancellationRequested();

        var study = catalog.GetConvergenceStudy(caseId);
        var benchmarkCase = study.BenchmarkCase;
        var referenceData = catalog.LoadReferenceData(benchmarkCase);
        var resolvedRuntimeState = benchmarkCase.ConditionMapping.ResolveRuntimeState(
            WorkingMediumDefinition.FromPreset(benchmarkCase.MediumPreset));
        var medium = resolvedRuntimeState.Medium;
        var conditions = resolvedRuntimeState.Conditions;
        var levels = new List<BenchmarkConvergenceLevelResult>(study.Levels.Count);

        foreach (var level in study.Levels.OrderBy(level => level.RefinementRank))
        {
            cancellationToken.ThrowIfCancellationRequested();
            levels.Add(RunLevel(study, level, referenceData, conditions, medium, progress, cancellationToken));
        }

        return new BenchmarkConvergenceStudyResult(study, levels);
    }

    private BenchmarkConvergenceLevelResult RunLevel(
        BenchmarkConvergenceStudyDefinition study,
        BenchmarkConvergenceLevelDefinition level,
        BenchmarkReferenceData referenceData,
        BenchmarkResolvedConditions conditions,
        WorkingMediumDefinition medium,
        IProgress<SolverProgress>? progress,
        CancellationToken cancellationToken)
    {
        var setupRequest = catalog.CreateSingleCaseRequest(
            study.BenchmarkCase,
            study.AnglesOfAttackDegrees[0],
            level.MeshPreset,
            level.MeshOverrides,
            level.MeshOperatingPointHint);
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
            SingleCaseSolveResult setupFailure = meshResult is not null
                ? new SingleCaseSolveResult.MeshRejected(geometryResult!, meshResult)
                : new SingleCaseSolveResult.GeometryRejected(geometryResult!);
            return new BenchmarkConvergenceLevelResult(
                level,
                study.FamilyFingerprint,
                CreateSetupFailureFingerprint(study.FamilyFingerprint, level),
                CellCount: 0,
                new BenchmarkCaseRunResult(
                    study.BenchmarkCase,
                    referenceData,
                    conditions,
                    Points: [],
                    setupFailure));
        }

        var caseResult = RunPreparedCase(
            study.BenchmarkCase,
            referenceData,
            conditions,
            medium,
            prepared,
            level,
            progress,
            cancellationToken);
        return new BenchmarkConvergenceLevelResult(
            level,
            study.FamilyFingerprint,
            CreateMeshFingerprint(prepared, level),
            prepared.Topology.CellCount,
            caseResult);
    }

    private BenchmarkCaseRunResult RunPreparedCase(
        BenchmarkCaseDefinition benchmarkCase,
        BenchmarkReferenceData referenceData,
        BenchmarkResolvedConditions conditions,
        WorkingMediumDefinition medium,
        Pipeline.PreparedRunArtifacts prepared,
        BenchmarkConvergenceLevelDefinition level,
        IProgress<SolverProgress>? progress,
        CancellationToken cancellationToken)
    {
        var referenceByAngle = referenceData.Points.ToDictionary(point => point.AngleOfAttackDegrees);
        var pointCount = benchmarkCase.AnglesOfAttackDegrees.Count;
        var solverOptions = level.SolverTuning.CreateOptions(benchmarkCase.IterationCap);
        var points = new List<BenchmarkPointReview>(pointCount);

        for (var pointIndex = 0; pointIndex < pointCount; pointIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var angle = benchmarkCase.AnglesOfAttackDegrees[pointIndex];
            if (!referenceByAngle.TryGetValue(angle, out var referencePoint))
            {
                throw new InvalidOperationException(
                    $"Benchmark reference data for case '{benchmarkCase.CaseId}' is missing alpha={angle}.");
            }

            Report(
                progress,
                SolverProgressStage.ValidatingCase,
                3,
                $"Validating convergence level '{level.LevelId}' point {pointIndex + 1} of {pointCount} for '{benchmarkCase.CaseId}'.",
                pointIndex,
                pointCount,
                angle,
                executionIndex: level.RefinementRank,
                attemptNumber: 1);
            Report(
                progress,
                SolverProgressStage.Solving,
                4,
                $"Solving convergence level '{level.LevelId}' point {pointIndex + 1} of {pointCount} for '{benchmarkCase.CaseId}'.",
                pointIndex,
                pointCount,
                angle,
                executionIndex: level.RefinementRank,
                attemptNumber: 1);

            var execution = solverFacade.RunPreparedBenchmarkPoint(
                prepared,
                medium,
                conditions.SpeedMetersPerSecond,
                angle,
                benchmarkCase.ModelKind,
                initialization: null,
                solverOptions,
                cancellationToken);

            Report(
                progress,
                SolverProgressStage.AssemblingResult,
                5,
                $"Assembled convergence level '{level.LevelId}' point {pointIndex + 1} of {pointCount} for '{benchmarkCase.CaseId}'.",
                pointIndex,
                pointCount,
                angle,
                executionIndex: level.RefinementRank,
                attemptNumber: 1);

            points.Add(BenchmarkRunner.CreatePointReview(referencePoint, conditions, benchmarkCase.Tolerances, execution));
        }

        return new BenchmarkCaseRunResult(
            benchmarkCase,
            referenceData,
            conditions,
            points);
    }

    private static string CreateSetupFailureFingerprint(
        string familyFingerprint,
        BenchmarkConvergenceLevelDefinition level)
    {
        return BenchmarkConvergenceFingerprint.Create(
            familyFingerprint,
            level.LevelId,
            "setup-failure");
    }

    private static string CreateMeshFingerprint(
        Pipeline.PreparedRunArtifacts prepared,
        BenchmarkConvergenceLevelDefinition level)
    {
        var mesh = prepared.Mesh.Mesh ?? throw new InvalidOperationException("Accepted prepared runs must include a solver mesh.");
        var wallSpacing = mesh.Recipe.WallSpacing;
        return BenchmarkConvergenceFingerprint.Create(
            level.FamilyFingerprint,
            level.LevelId,
            mesh.Recipe.Preset.ToString(),
            mesh.Recipe.OverrideSummary,
            BenchmarkConvergenceFingerprint.FormatDouble(mesh.Recipe.ReferenceChord),
            BenchmarkConvergenceFingerprint.FormatDouble(wallSpacing.FirstLayerHeight),
            mesh.Recipe.Refinement.DeterministicSignature,
            prepared.Topology.CellCount.ToString(),
            prepared.Topology.FaceCount.ToString());
    }

    private static void Report(
        IProgress<SolverProgress>? progress,
        SolverProgressStage stage,
        int completedMilestones,
        string message,
        int? pointIndex = null,
        int? pointCount = null,
        double? angleOfAttackDegrees = null,
        int? executionIndex = null,
        int? attemptNumber = null)
    {
        progress?.Report(new SolverProgress(
            stage,
            completedMilestones,
            TotalMilestones: 5,
            message,
            pointIndex,
            pointCount,
            angleOfAttackDegrees,
            executionIndex,
            attemptNumber));
    }
}
