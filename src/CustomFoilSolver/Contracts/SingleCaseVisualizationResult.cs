using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Results;

namespace CustomFoilSolver.Contracts;

public abstract record SingleCaseVisualizationResult
{
    public sealed record GeometryRejected(GeometryImportResult Geometry) : SingleCaseVisualizationResult
    {
        public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));
    }

    public sealed record MeshRejected(
        GeometryImportResult Geometry,
        MeshGenerationResult Mesh) : SingleCaseVisualizationResult
    {
        public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));

        public MeshGenerationResult Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));
    }

    public sealed record CaseRejected(
        GeometryImportResult Geometry,
        MeshGenerationResult Mesh,
        SimulationCasePreflightResult Preflight) : SingleCaseVisualizationResult
    {
        public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));

        public MeshGenerationResult Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));

        public SimulationCasePreflightResult Preflight { get; } = Preflight ?? throw new ArgumentNullException(nameof(Preflight));
    }

    public sealed record NotConverged(
        SolveTerminalStatus Status,
        VisualizationRealizedQuality Quality,
        IReadOnlyList<CaseValidationDiagnostic> Warnings,
        SingleRunOutcome AdvancedDetail) : SingleCaseVisualizationResult
    {
        public SolveTerminalStatus Status { get; } = Status != SolveTerminalStatus.Converged && Enum.IsDefined(Status)
            ? Status
            : throw new ArgumentOutOfRangeException(nameof(Status), "Non-converged visualization status must be a known non-converged enum value.");

        public VisualizationRealizedQuality Quality { get; } = Quality ?? throw new ArgumentNullException(nameof(Quality));

        public IReadOnlyList<CaseValidationDiagnostic> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));

        public SingleRunOutcome AdvancedDetail { get; } = AdvancedDetail ?? throw new ArgumentNullException(nameof(AdvancedDetail));
    }

    public sealed record Completed(
        FieldVisualizationData Visualization,
        VisualizationArtifacts Artifacts,
        VisualizationRealizedQuality Quality,
        SingleRunResult Outputs,
        IReadOnlyList<CaseValidationDiagnostic> Warnings,
        SingleRunOutcome AdvancedDetail) : SingleCaseVisualizationResult
    {
        public FieldVisualizationData Visualization { get; } = Visualization ?? throw new ArgumentNullException(nameof(Visualization));

        public VisualizationArtifacts Artifacts { get; } = Artifacts ?? throw new ArgumentNullException(nameof(Artifacts));

        public VisualizationRealizedQuality Quality { get; } = Quality ?? throw new ArgumentNullException(nameof(Quality));

        public SingleRunResult Outputs { get; } = Outputs ?? throw new ArgumentNullException(nameof(Outputs));

        public IReadOnlyList<CaseValidationDiagnostic> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));

        public SingleRunOutcome AdvancedDetail { get; } = AdvancedDetail ?? throw new ArgumentNullException(nameof(AdvancedDetail));
    }
}
