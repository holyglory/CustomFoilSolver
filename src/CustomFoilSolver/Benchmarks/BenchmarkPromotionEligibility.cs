namespace CustomFoilSolver.Benchmarks;

public enum BenchmarkPromotionEligibilityStatus
{
    ReportOnly,
    ReadyButHeld,
    Eligible,
    MissingEvidence,
    StaleEvidence,
    EvidenceNotReady,
}

public sealed record BenchmarkConvergenceEvidenceEntry(
    string CaseId,
    BenchmarkConvergenceVerdict Verdict,
    string CaseFingerprint,
    string FamilyFingerprint,
    string Notes)
{
    public string CaseId { get; } = string.IsNullOrWhiteSpace(CaseId)
        ? throw new ArgumentException("Benchmark convergence evidence case id is required.", nameof(CaseId))
        : CaseId;

    public BenchmarkConvergenceVerdict Verdict { get; } = Enum.IsDefined(Verdict)
        ? Verdict
        : throw new ArgumentOutOfRangeException(nameof(Verdict), "Benchmark convergence evidence verdict must be a known enum value.");

    public string CaseFingerprint { get; } = string.IsNullOrWhiteSpace(CaseFingerprint)
        ? throw new ArgumentException("Benchmark convergence evidence case fingerprint is required.", nameof(CaseFingerprint))
        : CaseFingerprint;

    public string FamilyFingerprint { get; } = string.IsNullOrWhiteSpace(FamilyFingerprint)
        ? throw new ArgumentException("Benchmark convergence evidence family fingerprint is required.", nameof(FamilyFingerprint))
        : FamilyFingerprint;

    public string Notes { get; } = string.IsNullOrWhiteSpace(Notes)
        ? throw new ArgumentException("Benchmark convergence evidence notes are required.", nameof(Notes))
        : Notes;
}

internal sealed record BenchmarkConvergenceEvidenceManifest(IReadOnlyList<BenchmarkConvergenceEvidenceEntry> Cases)
{
    public IReadOnlyList<BenchmarkConvergenceEvidenceEntry> Cases { get; } = Cases ?? throw new ArgumentNullException(nameof(Cases));
}

public sealed record BenchmarkPromotionEligibility(
    string CaseId,
    BenchmarkGateMode GateMode,
    bool ConfigurationAccepted,
    bool BlockingEligible,
    BenchmarkPromotionEligibilityStatus Status,
    string Detail,
    BenchmarkConvergenceEvidenceEntry? Evidence)
{
    public string CaseId { get; } = string.IsNullOrWhiteSpace(CaseId)
        ? throw new ArgumentException("Benchmark promotion eligibility case id is required.", nameof(CaseId))
        : CaseId;

    public BenchmarkGateMode GateMode { get; } = Enum.IsDefined(GateMode)
        ? GateMode
        : throw new ArgumentOutOfRangeException(nameof(GateMode), "Benchmark gate mode must be a known enum value.");

    public bool ConfigurationAccepted { get; } = ConfigurationAccepted;

    public bool BlockingEligible { get; } = BlockingEligible;

    public BenchmarkPromotionEligibilityStatus Status { get; } = Enum.IsDefined(Status)
        ? Status
        : throw new ArgumentOutOfRangeException(nameof(Status), "Benchmark promotion eligibility status must be a known enum value.");

    public string Detail { get; } = string.IsNullOrWhiteSpace(Detail)
        ? throw new ArgumentException("Benchmark promotion eligibility detail is required.", nameof(Detail))
        : Detail;

    public BenchmarkConvergenceEvidenceEntry? Evidence { get; } = Evidence;

    public static BenchmarkPromotionEligibility Evaluate(
        BenchmarkCaseDefinition benchmarkCase,
        string caseFingerprint,
        string familyFingerprint,
        BenchmarkConvergenceEvidenceEntry? evidence)
    {
        ArgumentNullException.ThrowIfNull(benchmarkCase);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseFingerprint);
        ArgumentException.ThrowIfNullOrWhiteSpace(familyFingerprint);

        var fingerprintsMatch =
            evidence is not null
            && string.Equals(evidence.CaseFingerprint, caseFingerprint, StringComparison.Ordinal)
            && string.Equals(evidence.FamilyFingerprint, familyFingerprint, StringComparison.Ordinal);
        var readyEvidence = fingerprintsMatch && evidence!.Verdict == BenchmarkConvergenceVerdict.Ready;

        if (benchmarkCase.IsReportOnly)
        {
            if (readyEvidence && benchmarkCase.GatePolicy.ReasonCode == BenchmarkGateReasonCode.AwaitingPaired)
            {
                return new BenchmarkPromotionEligibility(
                    benchmarkCase.CaseId,
                    benchmarkCase.GateMode,
                    ConfigurationAccepted: true,
                    BlockingEligible: true,
                    BenchmarkPromotionEligibilityStatus.ReadyButHeld,
                    "Report-only configuration is valid, matching ready convergence evidence exists, and the lane is held only until its paired promotion target is also ready.",
                    evidence);
            }

            return new BenchmarkPromotionEligibility(
                benchmarkCase.CaseId,
                benchmarkCase.GateMode,
                ConfigurationAccepted: true,
                BlockingEligible: readyEvidence,
                BenchmarkPromotionEligibilityStatus.ReportOnly,
                readyEvidence
                    ? "Report-only configuration is valid, and matching ready convergence evidence exists for a future promotion review."
                    : "Report-only configuration is valid. Blocking promotion still requires matching ready convergence evidence.",
                evidence);
        }

        if (evidence is null)
        {
            return new BenchmarkPromotionEligibility(
                benchmarkCase.CaseId,
                benchmarkCase.GateMode,
                ConfigurationAccepted: false,
                BlockingEligible: false,
                BenchmarkPromotionEligibilityStatus.MissingEvidence,
                "Blocking benchmark cases require checked-in convergence evidence, but no matching evidence entry was found.",
                evidence);
        }

        if (!fingerprintsMatch)
        {
            return new BenchmarkPromotionEligibility(
                benchmarkCase.CaseId,
                benchmarkCase.GateMode,
                ConfigurationAccepted: false,
                BlockingEligible: false,
                BenchmarkPromotionEligibilityStatus.StaleEvidence,
                "Blocking benchmark cases require current convergence evidence, but the stored case or family fingerprint no longer matches the catalog definition.",
                evidence);
        }

        if (evidence.Verdict != BenchmarkConvergenceVerdict.Ready)
        {
            return new BenchmarkPromotionEligibility(
                benchmarkCase.CaseId,
                benchmarkCase.GateMode,
                ConfigurationAccepted: false,
                BlockingEligible: false,
                BenchmarkPromotionEligibilityStatus.EvidenceNotReady,
                $"Blocking benchmark cases require Ready convergence evidence, but the stored verdict is {evidence.Verdict}.",
                evidence);
        }

        return new BenchmarkPromotionEligibility(
            benchmarkCase.CaseId,
            benchmarkCase.GateMode,
            ConfigurationAccepted: true,
            BlockingEligible: true,
            BenchmarkPromotionEligibilityStatus.Eligible,
            "Blocking benchmark case has matching Ready convergence evidence.",
            evidence);
    }
}
