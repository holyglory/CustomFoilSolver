using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Results;

namespace CustomFoilSolver.Contracts;

public abstract record SingleCaseSolveResult
{
    public sealed record GeometryRejected(GeometryImportResult Geometry) : SingleCaseSolveResult
    {
        public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));
    }

    public sealed record MeshRejected(
        GeometryImportResult Geometry,
        MeshGenerationResult Mesh) : SingleCaseSolveResult
    {
        public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));

        public MeshGenerationResult Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));
    }

    public sealed record CaseRejected(
        GeometryImportResult Geometry,
        MeshGenerationResult Mesh,
        SimulationCasePreflightResult Preflight) : SingleCaseSolveResult
    {
        public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));

        public MeshGenerationResult Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));

        public SimulationCasePreflightResult Preflight { get; } = Preflight ?? throw new ArgumentNullException(nameof(Preflight));
    }

    public sealed record Completed(
        SolveTerminalStatus Status,
        SingleRunResult? Outputs,
        IReadOnlyList<CaseValidationDiagnostic> Warnings,
        SingleRunOutcome? AdvancedDetail) : SingleCaseSolveResult
    {
        public SolveTerminalStatus Status { get; } = Enum.IsDefined(Status)
            ? Status
            : throw new ArgumentOutOfRangeException(nameof(Status), "Solve status must be a known enum value.");

        public SingleRunResult? Outputs { get; } = Status switch
        {
            SolveTerminalStatus.Converged => Outputs,
            _ => Outputs,
        };

        public IReadOnlyList<CaseValidationDiagnostic> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));

        public SingleRunOutcome? AdvancedDetail { get; } = AdvancedDetail;
    }
}
