using System.Text.Json;
using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Surface;

namespace CustomFoilSolver.Tests;

public sealed class BenchmarkConvergenceReviewTests
{
    [Fact]
    public void Assessment_marks_runtime_status_drift_as_failed_and_exposes_angle_reason()
    {
        var result = CreateRuntimeDriftStudy();

        Assert.Equal(BenchmarkConvergenceVerdict.Failed, result.Verdict);
        Assert.Contains(result.Reasons, reason => reason.Code == BenchmarkConvergenceReasonCode.RuntimeStatusDrift);

        var driftingAngle = Assert.Single(result.Angles, angle => Math.Abs(angle.AngleOfAttackDegrees - 6.0) < 1.0e-9);
        Assert.False(driftingAngle.RuntimeStatusStable);
        Assert.Equal(BenchmarkConvergenceVerdict.Failed, driftingAngle.Verdict);
        Assert.Contains(driftingAngle.Reasons, reason => reason.Code == BenchmarkConvergenceReasonCode.RuntimeStatusDrift);
        Assert.Equal(
            new[] { BenchmarkObservedStatus.Converged, BenchmarkObservedStatus.Converged, BenchmarkObservedStatus.Stalled, BenchmarkObservedStatus.Converged },
            driftingAngle.RuntimeStatuses.Select(status => status.Status).ToArray());
    }

    [Fact]
    public void Assessment_marks_stable_nonconverged_family_as_inconclusive()
    {
        var result = CreateStableNonConvergedStudy();

        Assert.Equal(BenchmarkConvergenceVerdict.Inconclusive, result.Verdict);
        Assert.Contains(result.Reasons, reason => reason.Code == BenchmarkConvergenceReasonCode.RuntimeStatusNotConverged);
        Assert.All(result.Angles, angle =>
        {
            Assert.True(angle.RuntimeStatusStable);
            Assert.Equal(BenchmarkObservedStatus.Stalled, angle.StableRuntimeStatus);
            Assert.Equal(BenchmarkConvergenceVerdict.Inconclusive, angle.Verdict);
        });
    }

    [Fact]
    public void Artifact_writer_projects_ready_study_into_synchronized_files()
    {
        var result = CreateReadyStudy();
        var writer = new BenchmarkConvergenceArtifactWriter();
        var outputRoot = Path.Combine(
            Path.GetTempPath(),
            "CustomFoilSolver.BenchmarkConvergenceContracts",
            Guid.NewGuid().ToString("N"));

        var artifacts = writer.WriteStudyArtifacts(result, outputRoot);

        Assert.True(File.Exists(artifacts.JsonSummaryPath));
        Assert.True(File.Exists(artifacts.MarkdownReportPath));
        Assert.True(File.Exists(artifacts.CsvPath));
        Assert.Equal(4, artifacts.PlotPaths.Count);
        Assert.All(artifacts.PlotPaths, path => Assert.True(File.Exists(path)));
        Assert.Equal(result.Levels.Count, artifacts.LevelCount);
        Assert.Equal(result.Angles.Count, artifacts.AngleCount);

        var jsonRoot = JsonDocument.Parse(File.ReadAllText(artifacts.JsonSummaryPath)).RootElement;
        var markdown = File.ReadAllText(artifacts.MarkdownReportPath);
        var csv = File.ReadAllText(artifacts.CsvPath);

        Assert.Equal(result.Verdict.ToString(), jsonRoot.GetProperty("verdict").GetString());
        Assert.Equal(result.Angles.Count, jsonRoot.GetProperty("angles").GetArrayLength());
        Assert.Equal(result.Metrics.Count, jsonRoot.GetProperty("metrics").GetArrayLength());
        Assert.Contains("candidate for promotion", markdown, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Per-Angle Diagnostics", markdown, StringComparison.Ordinal);
        Assert.Contains("fineToExtraFineAbsDelta", csv, StringComparison.Ordinal);
        Assert.Contains("fineDeltaToToleranceRatio", csv, StringComparison.Ordinal);
    }

    [Fact]
    public void Assessment_allows_bounded_non_monotonic_late_delta_when_fine_grid_change_is_still_within_tolerance()
    {
        var result = CreateBoundedNonMonotonicReadyStudy();

        Assert.Equal(BenchmarkConvergenceVerdict.Ready, result.Verdict);
        Assert.All(result.Angles, angle =>
        {
            Assert.Equal(BenchmarkConvergenceVerdict.Ready, angle.Verdict);
            Assert.DoesNotContain(angle.Reasons, reason => reason.Code == BenchmarkConvergenceReasonCode.MetricTrendNotTightening);
            Assert.All(angle.Metrics, metric =>
            {
                Assert.Equal(BenchmarkConvergenceVerdict.Ready, metric.Verdict);
                Assert.True(metric.FineDeltaWithinReadyThreshold);
            });
        });
    }

    private static BenchmarkConvergenceStudyResult CreateReadyStudy()
    {
        return CreateStudy(
            expectedStatuses:
            [
                SolveTerminalStatus.Converged,
                SolveTerminalStatus.Converged,
            ],
            levels:
            [
                [Point(0.40, 0.030, 0.020, 0.40, SolveTerminalStatus.Converged), Point(0.70, 0.040, 0.030, 0.70, SolveTerminalStatus.Converged)],
                [Point(0.46, 0.024, 0.015, 0.46, SolveTerminalStatus.Converged), Point(0.80, 0.030, 0.020, 0.80, SolveTerminalStatus.Converged)],
                [Point(0.49, 0.021, 0.012, 0.49, SolveTerminalStatus.Converged), Point(0.85, 0.025, 0.016, 0.85, SolveTerminalStatus.Converged)],
                [Point(0.495, 0.0205, 0.0115, 0.495, SolveTerminalStatus.Converged), Point(0.86, 0.024, 0.015, 0.86, SolveTerminalStatus.Converged)],
            ]);
    }

    private static BenchmarkConvergenceStudyResult CreateStableNonConvergedStudy()
    {
        return CreateStudy(
            expectedStatuses:
            [
                SolveTerminalStatus.Stalled,
                SolveTerminalStatus.Stalled,
            ],
            levels:
            [
                [Point(0.40, 0.030, 0.020, 0.40, SolveTerminalStatus.Stalled), Point(0.70, 0.040, 0.030, 0.70, SolveTerminalStatus.Stalled)],
                [Point(0.46, 0.024, 0.015, 0.46, SolveTerminalStatus.Stalled), Point(0.80, 0.030, 0.020, 0.80, SolveTerminalStatus.Stalled)],
                [Point(0.49, 0.021, 0.012, 0.49, SolveTerminalStatus.Stalled), Point(0.85, 0.025, 0.016, 0.85, SolveTerminalStatus.Stalled)],
                [Point(0.495, 0.0205, 0.0115, 0.495, SolveTerminalStatus.Stalled), Point(0.86, 0.024, 0.015, 0.86, SolveTerminalStatus.Stalled)],
            ]);
    }

    private static BenchmarkConvergenceStudyResult CreateBoundedNonMonotonicReadyStudy()
    {
        return CreateStudy(
            expectedStatuses:
            [
                SolveTerminalStatus.Converged,
                SolveTerminalStatus.Converged,
            ],
            levels:
            [
                [Point(0.40, 0.030, 0.020, 0.40, SolveTerminalStatus.Converged), Point(0.70, 0.040, 0.030, 0.70, SolveTerminalStatus.Converged)],
                [Point(0.46, 0.024, 0.015, 0.46, SolveTerminalStatus.Converged), Point(0.80, 0.030, 0.020, 0.80, SolveTerminalStatus.Converged)],
                [Point(0.49, 0.021, 0.012, 0.49, SolveTerminalStatus.Converged), Point(0.85, 0.025, 0.016, 0.85, SolveTerminalStatus.Converged)],
                [Point(0.53, 0.023, 0.014, 0.53, SolveTerminalStatus.Converged), Point(0.885, 0.027, 0.018, 0.885, SolveTerminalStatus.Converged)],
            ]);
    }

    private static BenchmarkConvergenceStudyResult CreateRuntimeDriftStudy()
    {
        return CreateStudy(
            expectedStatuses:
            [
                SolveTerminalStatus.Converged,
                SolveTerminalStatus.Converged,
            ],
            levels:
            [
                [Point(0.40, 0.030, 0.020, 0.40, SolveTerminalStatus.Converged), Point(0.70, 0.040, 0.030, 0.70, SolveTerminalStatus.Converged)],
                [Point(0.46, 0.024, 0.015, 0.46, SolveTerminalStatus.Converged), Point(0.80, 0.030, 0.020, 0.80, SolveTerminalStatus.Converged)],
                [Point(0.49, 0.021, 0.012, 0.49, SolveTerminalStatus.Converged), Point(0.85, 0.025, 0.016, 0.85, SolveTerminalStatus.Stalled)],
                [Point(0.495, 0.0205, 0.0115, 0.495, SolveTerminalStatus.Converged), Point(0.86, 0.024, 0.015, 0.86, SolveTerminalStatus.Converged)],
            ]);
    }

    private static BenchmarkConvergenceStudyResult CreateStudy(
        IReadOnlyList<SolveTerminalStatus> expectedStatuses,
        IReadOnlyList<IReadOnlyList<SyntheticPoint>> levels)
    {
        var angles = new[] { 2.0, 6.0 };
        var tolerances = new BenchmarkMetricTolerances(0.10, 0.01, 0.01, 0.10);
        var benchmarkCase = new BenchmarkCaseDefinition(
            "synthetic-convergence",
            "Synthetic Convergence",
            "synthetic-geometry",
            MeshGenerationPreset.ValidationFarfield,
            WorkingMediumPreset.Air,
            TurbulenceModelKind.SstKOmega,
            "synthetic.json",
            new BenchmarkSource(
                BenchmarkSourceKind.WindTunnel,
                "synthetic-source",
                "Synthetic benchmark source",
                "https://example.invalid/synthetic-benchmark",
                "Synthetic convergence study data."),
            new BenchmarkConditionMapping(
                PublishedMachNumber: 0.15,
                PublishedReynoldsNumber: 6_000_000.0,
                RuntimeReferenceChordMeters: 1.0,
                SpeedPolicy: BenchmarkSpeedPolicy.MatchMach,
                ExplicitSpeedMetersPerSecond: null,
                MeshPresetRationale: "Synthetic test preset rationale.",
                Notes: "Synthetic convergence study conditions."),
            angles,
            IterationCap: 8,
            BenchmarkCandidateTuning.Default,
            new BenchmarkGatePolicy(
                BenchmarkGateMode.ReportOnly,
                BenchmarkGateReasonCode.AwaitingConvergenceEvidence,
                "Synthetic case remains report-only."),
            tolerances);
        var medium = WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air);
        var conditions = benchmarkCase.ConditionMapping.Resolve(medium);
        var referenceData = new BenchmarkReferenceData(
            benchmarkCase.CaseId,
            BenchmarkSourceKind.WindTunnel,
            BenchmarkGateMode.ReportOnly,
            angles.Select((angle, index) => new BenchmarkReferencePoint(
                    angle,
                    expectedStatuses[index],
                    levels[^1][index].Lift,
                    levels[^1][index].Drag,
                    levels[^1][index].Cx,
                    levels[^1][index].Cy,
                    $"Synthetic reference point {index + 1}.",
                    new BenchmarkPointSourceReference(
                        $"synthetic-{index + 1}",
                        "Synthetic point citation",
                        "https://example.invalid/synthetic-point",
                        "table 1",
                        "hand-authored",
                        "Synthetic benchmark point.")))
                .ToArray());
        const string familyFingerprint = "synthetic-family";
        var study = new BenchmarkConvergenceStudyDefinition(
            benchmarkCase.CaseId,
            benchmarkCase,
            angles,
            familyFingerprint,
            new[]
            {
                CreateLevelDefinition("coarse", 0, familyFingerprint, 180),
                CreateLevelDefinition("medium", 1, familyFingerprint, 240),
                CreateLevelDefinition("fine", 2, familyFingerprint, 320),
                CreateLevelDefinition("extra-fine", 3, familyFingerprint, 420),
            });

        var levelResults = study.Levels
            .Select((definition, levelIndex) =>
            {
                var pointReviews = referenceData.Points
                    .Select((referencePoint, pointIndex) => CreatePointReview(
                        referencePoint,
                        conditions,
                        levels[levelIndex][pointIndex] with { AngleOfAttackDegrees = referencePoint.AngleOfAttackDegrees },
                        tolerances))
                    .ToArray();
                var caseResult = new BenchmarkCaseRunResult(
                    benchmarkCase,
                    referenceData,
                    conditions,
                    pointReviews);

                return new BenchmarkConvergenceLevelResult(
                    definition,
                    familyFingerprint,
                    $"mesh-{definition.LevelId}",
                    1000 + (definition.RefinementRank * 100),
                    caseResult);
            })
            .ToArray();

        return new BenchmarkConvergenceStudyResult(study, levelResults);
    }

    private static BenchmarkConvergenceLevelDefinition CreateLevelDefinition(
        string levelId,
        int refinementRank,
        string familyFingerprint,
        int targetSurfacePointsPerBody)
    {
        return new BenchmarkConvergenceLevelDefinition(
            levelId,
            refinementRank,
            MeshGenerationPreset.ValidationFarfield,
            new MeshGenerationOverrides(
                TargetSurfacePointsPerBody: targetSurfacePointsPerBody,
                FirstLayerHeight: 0.0005 / (refinementRank + 1),
                WakeLengthInReferenceChords: 12.0 + (refinementRank * 4.0),
                FarfieldRadiusInReferenceChords: 18.0 + (refinementRank * 4.0)),
            MeshOperatingPointHint: null,
            SolverTuning: BenchmarkSolverTuning.Default,
            familyFingerprint,
            $"Synthetic level {levelId}.");
    }

    private static BenchmarkPointReview CreatePointReview(
        BenchmarkReferencePoint referencePoint,
        BenchmarkResolvedConditions conditions,
        SyntheticPoint point,
        BenchmarkMetricTolerances tolerances)
    {
        var comparisonOutputs = CreateOutputs(point);
        var outcome = CreateOutcome(point, comparisonOutputs, conditions);
        var result = new SingleCaseSolveResult.Completed(point.Status, comparisonOutputs, [], outcome);
        var actualStatus = MapObservedStatus(point.Status);
        var runtimeStatusProblem = point.Status != referencePoint.ExpectedRuntimeStatus;
        var lift = CreateMetricReview(referencePoint.Lift, comparisonOutputs.Lift, tolerances.LiftAbs);
        var drag = CreateMetricReview(referencePoint.Drag, comparisonOutputs.Drag, tolerances.DragAbs);
        var cx = CreateMetricReview(referencePoint.Cx, comparisonOutputs.Cx, tolerances.CxAbs);
        var cy = CreateMetricReview(referencePoint.Cy, comparisonOutputs.Cy, tolerances.CyAbs);
        var exceedsTolerance = lift.Exceeded || drag.Exceeded || cx.Exceeded || cy.Exceeded;

        return new BenchmarkPointReview(
            referencePoint,
            conditions,
            runtimeStatusProblem
                ? BenchmarkPointReviewStatus.RuntimeStatusProblem
                : exceedsTolerance
                    ? BenchmarkPointReviewStatus.ToleranceExceeded
                    : BenchmarkPointReviewStatus.Passed,
            runtimeStatusProblem
                ? $"Runtime terminated as {point.Status} but the benchmark expects {referencePoint.ExpectedRuntimeStatus}."
                : exceedsTolerance
                    ? $"Benchmark drift exceeded tolerance at alpha={referencePoint.AngleOfAttackDegrees}."
                    : "Synthetic point stayed within the declared tolerance envelope.",
            actualStatus,
            result,
            outcome,
            comparisonOutputs,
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

    private static SingleRunResult CreateOutputs(SyntheticPoint point)
    {
        return new SingleRunResult(
            point.Lift,
            point.Drag,
            point.Cx,
            point.Cy,
            ReferenceArea: 1.0,
            CpByBody:
            [
                new SurfacePressureSeries(
                    "main",
                    "Main",
                    0,
                    [new SurfacePressurePoint(0.0, 0.0, -0.5)])
            ],
            Warnings: [],
            new SingleRunMetadata(TurbulenceModelKind.SstKOmega, "synthetic-sst"));
    }

    private static SingleRunOutcome CreateOutcome(
        SyntheticPoint point,
        SingleRunResult outputs,
        BenchmarkResolvedConditions conditions)
    {
        return new SingleRunOutcome(
            point.Status,
            point.Status == SolveTerminalStatus.Converged ? outputs : null,
            new SingleRunEvidence(
                [
                    new SingleRunResidualSample(1, 1.0e-3, 8.0e-4, 0.0, 1.0e-3, 1.0e-3, 1.0, 1.225, 1.225)
                ],
                [
                    new SingleRunForceSample(1, outputs.Cx, outputs.Cy, outputs.Lift, outputs.Drag, outputs.Cx, outputs.Cy)
                ],
                new SingleRunTerminationEvidence(
                    point.Status,
                    "synthetic-stop",
                    ResidualWindow: 1,
                    ForceWindow: 1,
                    MinimumIterationsSatisfied: true,
                    ResidualImprovementRatio: 0.25,
                    MaximumRecentForceDelta: 1.0e-4,
                    RunawayGrowthRatio: null,
                    TriggerIteration: 1)),
            new SingleRunProvenance(
                new SingleRunMediumProvenance("Air", WorkingMediumPreset.Air, 1.225, 1.7894e-5, 340.0),
                new SingleRunOperatingConditionsProvenance(
                    conditions.SpeedMetersPerSecond,
                    point.AngleOfAttackDegrees,
                    conditions.AchievedMachNumber,
                    MachLimit: 0.30,
                    OperatingEnvelopeStatus.Accepted,
                    conditions.AchievedReynoldsNumber),
                new SingleRunMeshProvenance(
                    MeshGenerationPreset.ValidationFarfield,
                    ReferenceChord: 1.0,
                    WarningsIssued: false,
                    OverrideSummary: "Synthetic overrides.",
                    new SingleRunWallSpacingProvenance(
                        "synthetic-wall-spacing",
                        6_000_000.0,
                        1.0,
                        1.0e-4,
                        "Synthetic wall-spacing provenance.")),
                new SingleRunReferenceConventions(
                    ReferenceArea: 1.0,
                    UnitSpan: 1.0,
                    ChordSource: "synthetic",
                    AreaConvention: "chord x unit span",
                    AxisConvention: "freestream"),
                new SingleRunTurbulenceProvenance(TurbulenceModelKind.SstKOmega, "synthetic-sst"),
                IterationCap: 8),
            Warnings: []);
    }

    private static BenchmarkObservedStatus MapObservedStatus(SolveTerminalStatus status)
    {
        return status switch
        {
            SolveTerminalStatus.Converged => BenchmarkObservedStatus.Converged,
            SolveTerminalStatus.Stalled => BenchmarkObservedStatus.Stalled,
            SolveTerminalStatus.Diverged => BenchmarkObservedStatus.Diverged,
            SolveTerminalStatus.IterationLimitReached => BenchmarkObservedStatus.IterationLimitReached,
            _ => throw new NotSupportedException($"Unsupported synthetic status '{status}'."),
        };
    }

    private static SyntheticPoint Point(
        double lift,
        double drag,
        double cx,
        double cy,
        SolveTerminalStatus status)
    {
        return new SyntheticPoint(
            lift,
            drag,
            cx,
            cy,
            status,
            AngleOfAttackDegrees: 0.0);
    }

    private sealed record SyntheticPoint(
        double Lift,
        double Drag,
        double Cx,
        double Cy,
        SolveTerminalStatus Status,
        double AngleOfAttackDegrees);
}
