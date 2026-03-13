namespace CustomFoilSolver.Benchmarks;

public enum BenchmarkPromotionRole
{
    SingleElement,
    MultiElement,
}

public sealed record BenchmarkPromotionReplacement(
    string ReplacedCaseId,
    string Rationale,
    string Notes)
{
    public string ReplacedCaseId { get; } = string.IsNullOrWhiteSpace(ReplacedCaseId)
        ? throw new ArgumentException("Replaced case id is required.", nameof(ReplacedCaseId))
        : ReplacedCaseId;

    public string Rationale { get; } = string.IsNullOrWhiteSpace(Rationale)
        ? throw new ArgumentException("Replacement rationale is required.", nameof(Rationale))
        : Rationale;

    public string Notes { get; } = string.IsNullOrWhiteSpace(Notes)
        ? throw new ArgumentException("Replacement notes are required.", nameof(Notes))
        : Notes;
}

public sealed record BenchmarkPromotionTarget(
    BenchmarkPromotionRole Role,
    string DefaultCaseId,
    string SelectedCaseId,
    string SelectionRationale,
    BenchmarkPromotionReplacement? Replacement)
{
    public BenchmarkPromotionRole Role { get; } = Enum.IsDefined(Role)
        ? Role
        : throw new ArgumentOutOfRangeException(nameof(Role), "Promotion role must be a known enum value.");

    public string DefaultCaseId { get; } = string.IsNullOrWhiteSpace(DefaultCaseId)
        ? throw new ArgumentException("Default case id is required.", nameof(DefaultCaseId))
        : DefaultCaseId;

    public string SelectedCaseId { get; } = string.IsNullOrWhiteSpace(SelectedCaseId)
        ? throw new ArgumentException("Selected case id is required.", nameof(SelectedCaseId))
        : SelectedCaseId;

    public string SelectionRationale { get; } = string.IsNullOrWhiteSpace(SelectionRationale)
        ? throw new ArgumentException("Selection rationale is required.", nameof(SelectionRationale))
        : SelectionRationale;

    public BenchmarkPromotionReplacement? Replacement { get; } = Replacement;

    public bool UsesDefaultSelection => string.Equals(DefaultCaseId, SelectedCaseId, StringComparison.Ordinal);

    public void ValidateSelection(
        BenchmarkCaseDefinition defaultCase,
        BenchmarkPromotionRole defaultCaseRole,
        BenchmarkCaseDefinition selectedCase,
        BenchmarkPromotionRole selectedCaseRole)
    {
        ArgumentNullException.ThrowIfNull(defaultCase);
        ArgumentNullException.ThrowIfNull(selectedCase);

        if (defaultCaseRole != Role)
        {
            throw new InvalidOperationException(
                $"Promotion target '{Role}' default case '{defaultCase.CaseId}' does not match the declared role.");
        }

        if (selectedCaseRole != Role)
        {
            throw new InvalidOperationException(
                $"Promotion target '{Role}' selected case '{selectedCase.CaseId}' does not match the declared role.");
        }

        if (defaultCase.ReferenceSource.Kind != BenchmarkSourceKind.WindTunnel
            || selectedCase.ReferenceSource.Kind != BenchmarkSourceKind.WindTunnel)
        {
            throw new InvalidOperationException(
                $"Promotion target '{Role}' must keep public wind-tunnel pedigree for both default and selected cases.");
        }

        if (UsesDefaultSelection)
        {
            if (Replacement is not null)
            {
                throw new InvalidOperationException(
                    $"Promotion target '{Role}' cannot declare replacement metadata when the default case remains selected.");
            }

            return;
        }

        if (Replacement is null)
        {
            throw new InvalidOperationException(
                $"Promotion target '{Role}' selected case '{SelectedCaseId}' differs from the default but no replacement rationale was provided.");
        }

        if (!string.Equals(Replacement.ReplacedCaseId, DefaultCaseId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Promotion target '{Role}' replacement metadata must point back to the default case '{DefaultCaseId}'.");
        }
    }
}

internal sealed record BenchmarkPromotionTargetManifest(IReadOnlyList<BenchmarkPromotionTarget> Targets)
{
    public IReadOnlyList<BenchmarkPromotionTarget> Targets { get; } = Targets is { Count: > 0 }
        ? Targets
        : throw new ArgumentException("Promotion target manifest must contain at least one target.", nameof(Targets));
}
