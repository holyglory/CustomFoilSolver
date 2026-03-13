using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CustomFoilSolver.Meshing.Contracts;

namespace CustomFoilSolver.Benchmarks;

public sealed record BenchmarkConvergenceStudyDefinition(
    string CaseId,
    BenchmarkCaseDefinition BenchmarkCase,
    IReadOnlyList<double> AnglesOfAttackDegrees,
    string FamilyFingerprint,
    IReadOnlyList<BenchmarkConvergenceLevelDefinition> Levels)
{
    public string CaseId { get; } = string.IsNullOrWhiteSpace(CaseId)
        ? throw new ArgumentException("Benchmark convergence case id is required.", nameof(CaseId))
        : CaseId;

    public BenchmarkCaseDefinition BenchmarkCase { get; } = BenchmarkCase ?? throw new ArgumentNullException(nameof(BenchmarkCase));

    public IReadOnlyList<double> AnglesOfAttackDegrees { get; } = AnglesOfAttackDegrees is { Count: > 0 }
        ? AnglesOfAttackDegrees
        : throw new ArgumentException("Benchmark convergence studies must retain at least one angle of attack.", nameof(AnglesOfAttackDegrees));

    public string FamilyFingerprint { get; } = string.IsNullOrWhiteSpace(FamilyFingerprint)
        ? throw new ArgumentException("Benchmark convergence family fingerprint is required.", nameof(FamilyFingerprint))
        : FamilyFingerprint;

    public IReadOnlyList<BenchmarkConvergenceLevelDefinition> Levels { get; } = Levels is { Count: 4 }
        ? Levels
        : throw new ArgumentException("Benchmark convergence studies must declare exactly four levels.", nameof(Levels));
}

public sealed record BenchmarkConvergenceLevelDefinition(
    string LevelId,
    int RefinementRank,
    MeshGenerationPreset MeshPreset,
    MeshGenerationOverrides? MeshOverrides,
    MeshOperatingPointHint? MeshOperatingPointHint,
    BenchmarkSolverTuning? SolverTuning,
    string FamilyFingerprint,
    string Documentation)
{
    public string LevelId { get; } = string.IsNullOrWhiteSpace(LevelId)
        ? throw new ArgumentException("Benchmark convergence level id is required.", nameof(LevelId))
        : LevelId;

    public int RefinementRank { get; } = RefinementRank >= 0
        ? RefinementRank
        : throw new ArgumentOutOfRangeException(nameof(RefinementRank), "Benchmark convergence refinement rank must be zero or greater.");

    public MeshGenerationPreset MeshPreset { get; } = Enum.IsDefined(MeshPreset)
        ? MeshPreset
        : throw new ArgumentOutOfRangeException(nameof(MeshPreset), "Benchmark convergence mesh preset must be a known enum value.");

    public MeshGenerationOverrides? MeshOverrides { get; } = MeshOverrides;

    public MeshOperatingPointHint? MeshOperatingPointHint { get; } = MeshOperatingPointHint;

    public BenchmarkSolverTuning SolverTuning { get; } = SolverTuning ?? BenchmarkSolverTuning.Default;

    public string FamilyFingerprint { get; } = string.IsNullOrWhiteSpace(FamilyFingerprint)
        ? throw new ArgumentException("Benchmark convergence family fingerprint is required.", nameof(FamilyFingerprint))
        : FamilyFingerprint;

    public string Documentation { get; } = string.IsNullOrWhiteSpace(Documentation)
        ? throw new ArgumentException("Benchmark convergence level documentation is required.", nameof(Documentation))
        : Documentation;
}

internal static class BenchmarkConvergenceFingerprint
{
    public static string Create(params string[] parts)
    {
        var payload = string.Join("||", parts);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes);
    }

    public static string FormatDouble(double value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }
}
