using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Cases.Diagnostics;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Results;

namespace CustomFoilSolver.Contracts;

public sealed record FieldExportArtifacts(
    string OutputDirectory,
    string VtkPath,
    string CellCsvPath,
    string SurfaceCsvPath)
{
    public string OutputDirectory { get; } = string.IsNullOrWhiteSpace(OutputDirectory)
        ? throw new ArgumentException("Output directory is required.", nameof(OutputDirectory))
        : OutputDirectory;

    public string VtkPath { get; } = string.IsNullOrWhiteSpace(VtkPath)
        ? throw new ArgumentException("VTK path is required.", nameof(VtkPath))
        : VtkPath;

    public string CellCsvPath { get; } = string.IsNullOrWhiteSpace(CellCsvPath)
        ? throw new ArgumentException("Cell CSV path is required.", nameof(CellCsvPath))
        : CellCsvPath;

    public string SurfaceCsvPath { get; } = string.IsNullOrWhiteSpace(SurfaceCsvPath)
        ? throw new ArgumentException("Surface CSV path is required.", nameof(SurfaceCsvPath))
        : SurfaceCsvPath;
}

public abstract record FieldExportResult
{
    public sealed record GeometryRejected(GeometryImportResult Geometry) : FieldExportResult
    {
        public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));
    }

    public sealed record MeshRejected(
        GeometryImportResult Geometry,
        MeshGenerationResult Mesh) : FieldExportResult
    {
        public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));

        public MeshGenerationResult Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));
    }

    public sealed record CaseRejected(
        GeometryImportResult Geometry,
        MeshGenerationResult Mesh,
        SimulationCasePreflightResult Preflight) : FieldExportResult
    {
        public GeometryImportResult Geometry { get; } = Geometry ?? throw new ArgumentNullException(nameof(Geometry));

        public MeshGenerationResult Mesh { get; } = Mesh ?? throw new ArgumentNullException(nameof(Mesh));

        public SimulationCasePreflightResult Preflight { get; } = Preflight ?? throw new ArgumentNullException(nameof(Preflight));
    }

    public sealed record NotConverged(
        SolveTerminalStatus Status,
        IReadOnlyList<CaseValidationDiagnostic> Warnings,
        SingleRunOutcome AdvancedDetail) : FieldExportResult
    {
        public SolveTerminalStatus Status { get; } = Status != SolveTerminalStatus.Converged && Enum.IsDefined(Status)
            ? Status
            : throw new ArgumentOutOfRangeException(nameof(Status), "Non-converged export status must be a known non-converged enum value.");

        public IReadOnlyList<CaseValidationDiagnostic> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));

        public SingleRunOutcome AdvancedDetail { get; } = AdvancedDetail ?? throw new ArgumentNullException(nameof(AdvancedDetail));
    }

    public sealed record Completed(
        FieldExportArtifacts Artifacts,
        SingleRunResult Outputs,
        IReadOnlyList<CaseValidationDiagnostic> Warnings,
        SingleRunOutcome AdvancedDetail) : FieldExportResult
    {
        public FieldExportArtifacts Artifacts { get; } = Artifacts ?? throw new ArgumentNullException(nameof(Artifacts));

        public SingleRunResult Outputs { get; } = Outputs ?? throw new ArgumentNullException(nameof(Outputs));

        public IReadOnlyList<CaseValidationDiagnostic> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));

        public SingleRunOutcome AdvancedDetail { get; } = AdvancedDetail ?? throw new ArgumentNullException(nameof(AdvancedDetail));
    }
}
