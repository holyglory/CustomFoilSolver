using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Meshing.Contracts;

namespace CustomFoilSolver.Tests;

public sealed class BenchmarkPromotionEligibilityTests
{
    [Fact]
    public void Report_only_case_is_allowed_without_ready_evidence()
    {
        var benchmarkCase = CreateCase(BenchmarkGateMode.ReportOnly);

        var eligibility = BenchmarkPromotionEligibility.Evaluate(
            benchmarkCase,
            "case-fingerprint",
            "family-fingerprint",
            evidence: null);

        Assert.True(eligibility.ConfigurationAccepted);
        Assert.False(eligibility.BlockingEligible);
        Assert.Equal(BenchmarkPromotionEligibilityStatus.ReportOnly, eligibility.Status);
    }

    [Fact]
    public void Blocking_case_without_evidence_is_rejected()
    {
        var benchmarkCase = CreateCase(BenchmarkGateMode.Blocking);

        var eligibility = BenchmarkPromotionEligibility.Evaluate(
            benchmarkCase,
            "case-fingerprint",
            "family-fingerprint",
            evidence: null);

        Assert.False(eligibility.ConfigurationAccepted);
        Assert.False(eligibility.BlockingEligible);
        Assert.Equal(BenchmarkPromotionEligibilityStatus.MissingEvidence, eligibility.Status);
    }

    [Fact]
    public void Blocking_case_with_stale_fingerprint_is_rejected()
    {
        var benchmarkCase = CreateCase(BenchmarkGateMode.Blocking);
        var evidence = new BenchmarkConvergenceEvidenceEntry(
            benchmarkCase.CaseId,
            BenchmarkConvergenceVerdict.Ready,
            "stale-case-fingerprint",
            "stale-family-fingerprint",
            "Stale evidence.");

        var eligibility = BenchmarkPromotionEligibility.Evaluate(
            benchmarkCase,
            "case-fingerprint",
            "family-fingerprint",
            evidence);

        Assert.False(eligibility.ConfigurationAccepted);
        Assert.False(eligibility.BlockingEligible);
        Assert.Equal(BenchmarkPromotionEligibilityStatus.StaleEvidence, eligibility.Status);
    }

    [Fact]
    public void Blocking_case_with_non_ready_verdict_is_rejected()
    {
        var benchmarkCase = CreateCase(BenchmarkGateMode.Blocking);
        var evidence = new BenchmarkConvergenceEvidenceEntry(
            benchmarkCase.CaseId,
            BenchmarkConvergenceVerdict.Inconclusive,
            "case-fingerprint",
            "family-fingerprint",
            "Convergence evidence is not ready.");

        var eligibility = BenchmarkPromotionEligibility.Evaluate(
            benchmarkCase,
            "case-fingerprint",
            "family-fingerprint",
            evidence);

        Assert.False(eligibility.ConfigurationAccepted);
        Assert.False(eligibility.BlockingEligible);
        Assert.Equal(BenchmarkPromotionEligibilityStatus.EvidenceNotReady, eligibility.Status);
    }

    [Fact]
    public void Blocking_case_with_matching_ready_evidence_is_eligible()
    {
        var benchmarkCase = CreateCase(BenchmarkGateMode.Blocking);
        var evidence = new BenchmarkConvergenceEvidenceEntry(
            benchmarkCase.CaseId,
            BenchmarkConvergenceVerdict.Ready,
            "case-fingerprint",
            "family-fingerprint",
            "Ready evidence.");

        var eligibility = BenchmarkPromotionEligibility.Evaluate(
            benchmarkCase,
            "case-fingerprint",
            "family-fingerprint",
            evidence);

        Assert.True(eligibility.ConfigurationAccepted);
        Assert.True(eligibility.BlockingEligible);
        Assert.Equal(BenchmarkPromotionEligibilityStatus.Eligible, eligibility.Status);
    }

    [Fact]
    public void Report_only_case_with_ready_evidence_and_paired_hold_reason_is_ready_but_held()
    {
        var benchmarkCase = CreateCase(
            BenchmarkGateMode.ReportOnly,
            BenchmarkGateReasonCode.AwaitingPaired,
            "Single-element lane is ready, but the paired multi-element lane is not ready yet.");
        var evidence = new BenchmarkConvergenceEvidenceEntry(
            benchmarkCase.CaseId,
            BenchmarkConvergenceVerdict.Ready,
            "case-fingerprint",
            "family-fingerprint",
            "Ready evidence.");

        var eligibility = BenchmarkPromotionEligibility.Evaluate(
            benchmarkCase,
            "case-fingerprint",
            "family-fingerprint",
            evidence);

        Assert.True(eligibility.ConfigurationAccepted);
        Assert.True(eligibility.BlockingEligible);
        Assert.Equal(BenchmarkPromotionEligibilityStatus.ReadyButHeld, eligibility.Status);
        Assert.Contains("paired", eligibility.Detail, StringComparison.OrdinalIgnoreCase);
    }

    private static BenchmarkCaseDefinition CreateCase(
        BenchmarkGateMode gateMode,
        BenchmarkGateReasonCode? reasonCode = null,
        string? reason = null)
    {
        return new BenchmarkCaseDefinition(
            "synthetic-case",
            "Synthetic Case",
            "synthetic-geometry",
            MeshGenerationPreset.ValidationFarfield,
            WorkingMediumPreset.Air,
            TurbulenceModelKind.SstKOmega,
            "synthetic-reference.json",
            new BenchmarkSource(
                BenchmarkSourceKind.WindTunnel,
                "synthetic-source",
                "Synthetic source",
                "https://example.invalid/synthetic-source",
                "Synthetic source notes."),
            new BenchmarkConditionMapping(
                PublishedMachNumber: 0.15,
                PublishedReynoldsNumber: 6_000_000.0,
                RuntimeReferenceChordMeters: 1.0,
                SpeedPolicy: BenchmarkSpeedPolicy.MatchMach,
                ExplicitSpeedMetersPerSecond: null,
                MeshPresetRationale: "Synthetic preset rationale.",
                Notes: "Synthetic conditions."),
            [2.0, 6.0],
            IterationCap: 8,
            BenchmarkCandidateTuning.Default,
            new BenchmarkGatePolicy(
                gateMode,
                reasonCode ?? (gateMode == BenchmarkGateMode.Blocking
                    ? BenchmarkGateReasonCode.BlockingCriteriaSatisfied
                    : BenchmarkGateReasonCode.AwaitingConvergenceEvidence),
                reason ?? (gateMode == BenchmarkGateMode.Blocking
                    ? "Synthetic blocking gate."
                    : "Synthetic report-only gate.")),
            new BenchmarkMetricTolerances(0.1, 0.01, 0.01, 0.1));
    }
}
