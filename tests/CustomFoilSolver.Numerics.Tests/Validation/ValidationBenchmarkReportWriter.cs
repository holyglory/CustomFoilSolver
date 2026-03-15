using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Tests.TestSupport;
using SourceBenchmarkSourceKind = CustomFoilSolver.Benchmarks.BenchmarkSourceKind;
using SourceBenchmarkSpeedPolicy = CustomFoilSolver.Benchmarks.BenchmarkSpeedPolicy;

namespace CustomFoilSolver.Numerics.Tests.Validation;

internal sealed record ValidationBenchmarkArtifacts(
    string JsonSummaryPath,
    string MarkdownReportPath,
    string CsvPath,
    string PairedPolarPlotPath,
    int PointCount);

internal sealed class ValidationBenchmarkReportWriter
{
    private readonly ValidationBenchmarkPlotWriter plotWriter;
    private readonly BenchmarkArtifactWriter benchmarkArtifactWriter;

    public ValidationBenchmarkReportWriter(ValidationBenchmarkPlotWriter plotWriter)
    {
        this.plotWriter = plotWriter ?? throw new ArgumentNullException(nameof(plotWriter));
        benchmarkArtifactWriter = new BenchmarkArtifactWriter();
    }

    public ValidationBenchmarkArtifacts WriteCaseArtifacts(ValidationBenchmarkCaseResult result, string outputRoot)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRoot);

        var caseDirectory = Path.Combine(outputRoot, result.BenchmarkCase.CaseId);
        Directory.CreateDirectory(caseDirectory);

        var plotPath = plotWriter.WritePairedPolarPlot(result, caseDirectory);
        var projected = benchmarkArtifactWriter.WriteCaseArtifacts(
            ToBenchmarkCaseRunResult(result),
            outputRoot,
            plotPath);

        return new ValidationBenchmarkArtifacts(
            projected.JsonSummaryPath,
            projected.MarkdownReportPath,
            projected.CsvPath,
            projected.PairedPolarPlotPath!,
            projected.PointCount);
    }

    private static BenchmarkCaseRunResult ToBenchmarkCaseRunResult(ValidationBenchmarkCaseResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var benchmarkCase = new BenchmarkCaseDefinition(
            result.BenchmarkCase.CaseId,
            result.BenchmarkCase.DisplayName,
            result.BenchmarkCase.GeometryCase,
            result.BenchmarkCase.MeshPreset,
            result.BenchmarkCase.MediumPreset,
            result.BenchmarkCase.ModelKind,
            result.BenchmarkCase.ReferenceDataPath,
            new BenchmarkSource(
                MapSourceKind(result.BenchmarkCase.ReferenceSource.Kind),
                result.BenchmarkCase.ReferenceSource.SourceId,
                result.BenchmarkCase.ReferenceSource.Citation,
                result.BenchmarkCase.ReferenceSource.SourceUrl,
                result.BenchmarkCase.ReferenceSource.Notes),
            new BenchmarkConditionMapping(
                result.BenchmarkCase.ConditionMapping.PublishedMachNumber,
                result.BenchmarkCase.ConditionMapping.PublishedReynoldsNumber,
                result.BenchmarkCase.ConditionMapping.RuntimeReferenceChordMeters,
                MapSpeedPolicy(result.BenchmarkCase.ConditionMapping.SpeedPolicy),
                result.BenchmarkCase.ConditionMapping.ExplicitSpeedMetersPerSecond,
                result.BenchmarkCase.ConditionMapping.MeshPresetRationale,
                result.BenchmarkCase.ConditionMapping.Notes,
                result.BenchmarkCase.ConditionMapping.StaticPressurePascal,
                result.BenchmarkCase.ConditionMapping.StaticTemperatureKelvin,
                result.BenchmarkCase.ConditionMapping.DensityKilogramsPerCubicMeter,
                result.BenchmarkCase.ConditionMapping.DynamicViscosityPascalSeconds,
                result.BenchmarkCase.ConditionMapping.SpeedOfSoundMetersPerSecond,
                result.BenchmarkCase.ConditionMapping.RuntimeMediumProvenance),
            result.BenchmarkCase.AnglesOfAttackDegrees.ToArray(),
            result.BenchmarkCase.IterationCap,
            result.BenchmarkCase.CandidateTuning,
            new BenchmarkGatePolicy(
                MapGateMode(result.BenchmarkCase.GateMode),
                MapGateReasonCode(result.BenchmarkCase.GateReasonCode),
                result.BenchmarkCase.GateReason),
            new BenchmarkMetricTolerances(
                result.BenchmarkCase.Tolerances.LiftAbs,
                result.BenchmarkCase.Tolerances.DragAbs,
                result.BenchmarkCase.Tolerances.CxAbs,
                result.BenchmarkCase.Tolerances.CyAbs));

        var referenceData = new BenchmarkReferenceData(
            result.ReferenceData.CaseId,
            MapSourceKind(result.ReferenceData.SelectedSourceKind),
            MapGateMode(result.ReferenceData.GateMode),
            result.ReferenceData.Points
                .Select(ToReferencePoint)
                .ToArray());

        var representativeConditions = result.Points[0].Conditions;
        var conditions = new BenchmarkResolvedConditions(
            representativeConditions.SpeedMetersPerSecond,
            representativeConditions.AchievedMachNumber,
            representativeConditions.AchievedReynoldsNumber,
            representativeConditions.ReferenceChordMeters,
            representativeConditions.PublishedMachNumber,
            representativeConditions.PublishedReynoldsNumber,
            representativeConditions.DensityKilogramsPerCubicMeter,
            representativeConditions.DynamicViscosityPascalSeconds,
            representativeConditions.SpeedOfSoundMetersPerSecond,
            representativeConditions.StaticPressurePascal,
            representativeConditions.StaticTemperatureKelvin,
            representativeConditions.MediumPropertyProvenance,
            MapSpeedPolicy(representativeConditions.SpeedPolicy));

        var points = result.Points
            .Select(point => new BenchmarkPointReview(
                ToReferencePoint(point.Reference),
                new BenchmarkResolvedConditions(
                    point.Conditions.SpeedMetersPerSecond,
                    point.Conditions.AchievedMachNumber,
                    point.Conditions.AchievedReynoldsNumber,
                    point.Conditions.ReferenceChordMeters,
                    point.Conditions.PublishedMachNumber,
                    point.Conditions.PublishedReynoldsNumber,
                    point.Conditions.DensityKilogramsPerCubicMeter,
                    point.Conditions.DynamicViscosityPascalSeconds,
                    point.Conditions.SpeedOfSoundMetersPerSecond,
                    point.Conditions.StaticPressurePascal,
                    point.Conditions.StaticTemperatureKelvin,
                    point.Conditions.MediumPropertyProvenance,
                    MapSpeedPolicy(point.Conditions.SpeedPolicy)),
                MapPointStatus(point.Status),
                point.StatusDetail,
                MapObservedStatus(point.Outcome.Status),
                new SingleCaseSolveResult.Completed(
                    point.Outcome.Status,
                    point.Outcome.Outputs,
                    point.Outcome.Warnings,
                    point.Outcome),
                point.Outcome,
                point.ComparisonOutputs,
                ToMetricReview(point.Reference.Lift, point.Tolerances.LiftAbs, point.ComparisonOutputs?.Cy, point.Metrics?.LiftAbsError, point.ToleranceMargins?.Lift.RemainingAbs, point.ToleranceMargins?.Lift.Exceeded ?? false),
                ToMetricReview(point.Reference.Drag, point.Tolerances.DragAbs, point.ComparisonOutputs?.Cx, point.Metrics?.DragAbsError, point.ToleranceMargins?.Drag.RemainingAbs, point.ToleranceMargins?.Drag.Exceeded ?? false),
                ToMetricReview(point.Reference.Cx, point.Tolerances.CxAbs, point.ComparisonOutputs?.Cx, point.Metrics?.CxAbsError, point.ToleranceMargins?.Cx.RemainingAbs, point.ToleranceMargins?.Cx.Exceeded ?? false),
                ToMetricReview(point.Reference.Cy, point.Tolerances.CyAbs, point.ComparisonOutputs?.Cy, point.Metrics?.CyAbsError, point.ToleranceMargins?.Cy.RemainingAbs, point.ToleranceMargins?.Cy.Exceeded ?? false)))
            .ToArray();

        return new BenchmarkCaseRunResult(
            benchmarkCase,
            referenceData,
            conditions,
            points);
    }

    private static BenchmarkReferencePoint ToReferencePoint(ValidationReferencePoint referencePoint)
    {
        return new BenchmarkReferencePoint(
            referencePoint.AngleOfAttackDegrees,
            referencePoint.ExpectedRuntimeStatus,
            referencePoint.Lift,
            referencePoint.Drag,
            referencePoint.Cx,
            referencePoint.Cy,
            referencePoint.Notes,
            new BenchmarkPointSourceReference(
                referencePoint.SourceReference.SourceId,
                referencePoint.SourceReference.Citation,
                referencePoint.SourceReference.SourceUrl,
                referencePoint.SourceReference.ExtractedFrom,
                referencePoint.SourceReference.ExtractionMethod,
                referencePoint.SourceReference.Notes));
    }

    private static BenchmarkMetricReview ToMetricReview(
        double referenceValue,
        double allowedAbsoluteError,
        double? runtimeValue,
        double? absoluteError,
        double? remainingMargin,
        bool exceeded)
    {
        return new BenchmarkMetricReview(
            referenceValue,
            allowedAbsoluteError,
            runtimeValue,
            absoluteError,
            remainingMargin,
            Evaluated: runtimeValue is not null,
            Exceeded: runtimeValue is not null && exceeded);
    }

    private static BenchmarkPointReviewStatus MapPointStatus(ValidationComparisonStatus status)
    {
        return status switch
        {
            ValidationComparisonStatus.Passed => BenchmarkPointReviewStatus.Passed,
            ValidationComparisonStatus.RuntimeStatusProblem => BenchmarkPointReviewStatus.RuntimeStatusProblem,
            ValidationComparisonStatus.ToleranceExceeded => BenchmarkPointReviewStatus.ToleranceExceeded,
            _ => throw new NotSupportedException($"Unsupported validation comparison status '{status}'."),
        };
    }

    private static BenchmarkObservedStatus MapObservedStatus(SolveTerminalStatus status)
    {
        return status switch
        {
            SolveTerminalStatus.Converged => BenchmarkObservedStatus.Converged,
            SolveTerminalStatus.Stalled => BenchmarkObservedStatus.Stalled,
            SolveTerminalStatus.Diverged => BenchmarkObservedStatus.Diverged,
            SolveTerminalStatus.IterationLimitReached => BenchmarkObservedStatus.IterationLimitReached,
            _ => throw new NotSupportedException($"Unsupported solve status '{status}'."),
        };
    }

    private static BenchmarkGateMode MapGateMode(ValidationBenchmarkGateMode gateMode)
    {
        return gateMode switch
        {
            ValidationBenchmarkGateMode.Blocking => BenchmarkGateMode.Blocking,
            ValidationBenchmarkGateMode.ReportOnly => BenchmarkGateMode.ReportOnly,
            _ => throw new NotSupportedException($"Unsupported validation gate mode '{gateMode}'."),
        };
    }

    private static BenchmarkGateReasonCode MapGateReasonCode(ValidationBenchmarkGateReasonCode reasonCode)
    {
        return reasonCode switch
        {
            ValidationBenchmarkGateReasonCode.BlockingCriteriaSatisfied => BenchmarkGateReasonCode.BlockingCriteriaSatisfied,
            ValidationBenchmarkGateReasonCode.AwaitingPaired => BenchmarkGateReasonCode.AwaitingPaired,
            ValidationBenchmarkGateReasonCode.AwaitingConvergenceEvidence => BenchmarkGateReasonCode.AwaitingConvergenceEvidence,
            ValidationBenchmarkGateReasonCode.AwaitingSolverFidelity => BenchmarkGateReasonCode.AwaitingSolverFidelity,
            ValidationBenchmarkGateReasonCode.PublicReferenceDrift => BenchmarkGateReasonCode.PublicReferenceDrift,
            _ => throw new NotSupportedException($"Unsupported validation gate reason code '{reasonCode}'."),
        };
    }

    private static SourceBenchmarkSourceKind MapSourceKind(TestSupport.BenchmarkSourceKind sourceKind)
    {
        return sourceKind switch
        {
            TestSupport.BenchmarkSourceKind.WindTunnel => SourceBenchmarkSourceKind.WindTunnel,
            TestSupport.BenchmarkSourceKind.XFoil => SourceBenchmarkSourceKind.XFoil,
            _ => throw new NotSupportedException($"Unsupported validation benchmark source kind '{sourceKind}'."),
        };
    }

    private static SourceBenchmarkSpeedPolicy MapSpeedPolicy(TestSupport.BenchmarkSpeedPolicy speedPolicy)
    {
        return speedPolicy switch
        {
            TestSupport.BenchmarkSpeedPolicy.MatchMach => SourceBenchmarkSpeedPolicy.MatchMach,
            TestSupport.BenchmarkSpeedPolicy.MatchReynolds => SourceBenchmarkSpeedPolicy.MatchReynolds,
            TestSupport.BenchmarkSpeedPolicy.ExplicitSpeed => SourceBenchmarkSpeedPolicy.ExplicitSpeed,
            _ => throw new NotSupportedException($"Unsupported validation benchmark speed policy '{speedPolicy}'."),
        };
    }
}
