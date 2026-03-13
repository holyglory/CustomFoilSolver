using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Progress;
using CustomFoilSolver.Services;

namespace CustomFoilSolver.Benchmarks;

public sealed class BenchmarkRunner
{
    private readonly CustomFoilSolverFacade solverFacade;
    private readonly BenchmarkCatalog catalog;

    public BenchmarkRunner(
        CustomFoilSolverFacade solverFacade,
        BenchmarkCatalog? catalog = null)
    {
        this.solverFacade = solverFacade ?? throw new ArgumentNullException(nameof(solverFacade));
        this.catalog = catalog ?? new BenchmarkCatalog();
    }

    public BenchmarkCaseRunResult RunCase(
        string caseId,
        IProgress<SolverProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        cancellationToken.ThrowIfCancellationRequested();

        var benchmarkCase = catalog.GetCase(caseId);
        var referenceData = catalog.LoadReferenceData(benchmarkCase);
        var medium = WorkingMediumDefinition.FromPreset(benchmarkCase.MediumPreset);
        var conditions = benchmarkCase.ConditionMapping.Resolve(medium);
        var setupRequest = catalog.CreateSingleCaseRequest(
            benchmarkCase,
            benchmarkCase.AnglesOfAttackDegrees[0]);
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
            return new BenchmarkCaseRunResult(
                benchmarkCase,
                referenceData,
                conditions,
                Points: [],
                SetupFailure: meshResult is not null
                    ? new SingleCaseSolveResult.MeshRejected(geometryResult!, meshResult)
                    : new SingleCaseSolveResult.GeometryRejected(geometryResult!));
        }

        var referenceByAngle = referenceData.Points.ToDictionary(point => point.AngleOfAttackDegrees);
        var pointCount = benchmarkCase.AnglesOfAttackDegrees.Count;
        var solverOptions = new TurbulentFlowSolverOptions(
            IterationCount: benchmarkCase.IterationCap,
            RelaxationFactor: null,
            WarmStartIterations: 3);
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

            var pointReference = new PolarSweepPointReference(pointIndex, pointCount, angle);
            Report(
                progress,
                SolverProgressStage.ValidatingCase,
                3,
                $"Validating benchmark point {pointIndex + 1} of {pointCount} for '{benchmarkCase.CaseId}'.",
                pointReference,
                executionIndex: pointIndex,
                attemptNumber: 1);
            Report(
                progress,
                SolverProgressStage.Solving,
                4,
                $"Solving benchmark point {pointIndex + 1} of {pointCount} for '{benchmarkCase.CaseId}'.",
                pointReference,
                executionIndex: pointIndex,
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
                $"Assembled benchmark point {pointIndex + 1} of {pointCount} for '{benchmarkCase.CaseId}'.",
                pointReference,
                executionIndex: pointIndex,
                attemptNumber: 1);

            points.Add(CreatePointReview(referencePoint, conditions, benchmarkCase.Tolerances, execution));
        }

        return new BenchmarkCaseRunResult(
            benchmarkCase,
            referenceData,
            conditions,
            points);
    }

    internal static BenchmarkPointReview CreatePointReview(
        BenchmarkReferencePoint referencePoint,
        BenchmarkResolvedConditions conditions,
        BenchmarkMetricTolerances tolerances,
        PreparedBenchmarkPointExecution execution)
    {
        ArgumentNullException.ThrowIfNull(referencePoint);
        ArgumentNullException.ThrowIfNull(conditions);
        ArgumentNullException.ThrowIfNull(tolerances);
        ArgumentNullException.ThrowIfNull(execution);

        var actualStatus = GetObservedStatus(execution.Result);
        if (actualStatus != MapExpectedStatus(referencePoint.ExpectedRuntimeStatus))
        {
            return new BenchmarkPointReview(
                referencePoint,
                conditions,
                BenchmarkPointReviewStatus.RuntimeStatusProblem,
                $"Runtime finished as {actualStatus} but the benchmark expects {referencePoint.ExpectedRuntimeStatus}.",
                actualStatus,
                execution.Result,
                execution.Outcome,
                execution.ComparisonOutputs,
                CreateUnevaluatedMetricReview(referencePoint.Lift, tolerances.LiftAbs),
                CreateUnevaluatedMetricReview(referencePoint.Drag, tolerances.DragAbs),
                CreateUnevaluatedMetricReview(referencePoint.Cx, tolerances.CxAbs),
                CreateUnevaluatedMetricReview(referencePoint.Cy, tolerances.CyAbs));
        }

        if (execution.ComparisonOutputs is null)
        {
            return new BenchmarkPointReview(
                referencePoint,
                conditions,
                BenchmarkPointReviewStatus.RuntimeStatusProblem,
                "Runtime status matched the benchmark expectation, but no comparison outputs were available.",
                actualStatus,
                execution.Result,
                execution.Outcome,
                execution.ComparisonOutputs,
                CreateUnevaluatedMetricReview(referencePoint.Lift, tolerances.LiftAbs),
                CreateUnevaluatedMetricReview(referencePoint.Drag, tolerances.DragAbs),
                CreateUnevaluatedMetricReview(referencePoint.Cx, tolerances.CxAbs),
                CreateUnevaluatedMetricReview(referencePoint.Cy, tolerances.CyAbs));
        }

        var comparableOutputs = BenchmarkComparableOutputs.From(execution.ComparisonOutputs);
        var lift = CreateMetricReview(referencePoint.Lift, comparableOutputs.LiftCoefficient, tolerances.LiftAbs);
        var drag = CreateMetricReview(referencePoint.Drag, comparableOutputs.DragCoefficient, tolerances.DragAbs);
        var cx = CreateMetricReview(referencePoint.Cx, comparableOutputs.Cx, tolerances.CxAbs);
        var cy = CreateMetricReview(referencePoint.Cy, comparableOutputs.Cy, tolerances.CyAbs);
        var exceedsTolerance = lift.Exceeded || drag.Exceeded || cx.Exceeded || cy.Exceeded;

        return new BenchmarkPointReview(
            referencePoint,
            conditions,
            exceedsTolerance ? BenchmarkPointReviewStatus.ToleranceExceeded : BenchmarkPointReviewStatus.Passed,
            exceedsTolerance
                ? $"Benchmark drift exceeded tolerance at alpha={referencePoint.AngleOfAttackDegrees}."
                : "Runtime status matched the benchmark expectation and outputs stayed within declared tolerances.",
            actualStatus,
            execution.Result,
            execution.Outcome,
            execution.ComparisonOutputs,
            lift,
            drag,
            cx,
            cy);
    }

    private static BenchmarkMetricReview CreateMetricReview(
        double referenceValue,
        double runtimeValue,
        double allowedAbsoluteError)
    {
        var absoluteError = Math.Abs(runtimeValue - referenceValue);
        return new BenchmarkMetricReview(
            referenceValue,
            allowedAbsoluteError,
            runtimeValue,
            absoluteError,
            allowedAbsoluteError - absoluteError,
            Evaluated: true,
            Exceeded: absoluteError > allowedAbsoluteError);
    }

    private static BenchmarkMetricReview CreateUnevaluatedMetricReview(
        double referenceValue,
        double allowedAbsoluteError)
    {
        return new BenchmarkMetricReview(
            referenceValue,
            allowedAbsoluteError,
            RuntimeValue: null,
            AbsoluteError: null,
            RemainingMargin: null,
            Evaluated: false,
            Exceeded: false);
    }

    private readonly record struct BenchmarkComparableOutputs(
        double LiftCoefficient,
        double DragCoefficient,
        double Cx,
        double Cy)
    {
        public static BenchmarkComparableOutputs From(SingleRunResult outputs)
        {
            ArgumentNullException.ThrowIfNull(outputs);

            return new BenchmarkComparableOutputs(
                LiftCoefficient: outputs.Cy,
                DragCoefficient: outputs.Cx,
                Cx: outputs.Cx,
                Cy: outputs.Cy);
        }
    }

    private static BenchmarkObservedStatus MapExpectedStatus(SolveTerminalStatus status)
    {
        return status switch
        {
            SolveTerminalStatus.Converged => BenchmarkObservedStatus.Converged,
            SolveTerminalStatus.Stalled => BenchmarkObservedStatus.Stalled,
            SolveTerminalStatus.Diverged => BenchmarkObservedStatus.Diverged,
            SolveTerminalStatus.IterationLimitReached => BenchmarkObservedStatus.IterationLimitReached,
            _ => throw new NotSupportedException($"Unsupported benchmark terminal status '{status}'."),
        };
    }

    private static BenchmarkObservedStatus GetObservedStatus(SingleCaseSolveResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result switch
        {
            SingleCaseSolveResult.GeometryRejected => BenchmarkObservedStatus.GeometryRejected,
            SingleCaseSolveResult.MeshRejected => BenchmarkObservedStatus.MeshRejected,
            SingleCaseSolveResult.CaseRejected => BenchmarkObservedStatus.CaseRejected,
            SingleCaseSolveResult.Completed completed => MapExpectedStatus(completed.Status),
            _ => throw new NotSupportedException($"Unsupported benchmark result type '{result.GetType().Name}'."),
        };
    }

    private static void Report(
        IProgress<SolverProgress>? progress,
        SolverProgressStage stage,
        int completedMilestones,
        string message,
        PolarSweepPointReference point,
        int executionIndex,
        int attemptNumber)
    {
        progress?.Report(new SolverProgress(
            stage,
            completedMilestones,
            TotalMilestones: 5,
            message,
            point.PointIndex,
            point.PointCount,
            point.AngleOfAttackDegrees,
            executionIndex,
            attemptNumber));
    }
}
