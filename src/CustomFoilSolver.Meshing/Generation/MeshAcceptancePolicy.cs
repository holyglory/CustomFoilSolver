using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Diagnostics;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Generation;

public sealed class MeshAcceptancePolicy
{
    public MeshGenerationResult RejectUnsafeOverrides(
        MeshGenerationRequest request,
        SectionSurfaceDiscretization surfaces,
        ArgumentException exception)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(surfaces);
        ArgumentNullException.ThrowIfNull(exception);

        var wallSpacing = MeshSizingField.ResolveWallSpacing(
            surfaces.SectionReferenceChord,
            request.Overrides,
            request.OperatingPointHint);
        var diagnostics = new MeshGenerationDiagnostics(
            Events: [],
            Errors:
            [
                new MeshDiagnostic(
                    MeshDiagnosticCodes.UnsafeOverrideRejected,
                    MeshDiagnosticSeverity.Error,
                    exception.Message)
            ]);
        var recipe = MeshRecipeMetadata.ForAcceptedMesh(
            request.Preset,
            wallSpacing,
            surfaces.SectionReferenceChord,
            warningsIssued: false,
            overrideSummary: BuildOverrideSummary(request.Overrides),
            referenceConventions: MeshReferenceConventions.FromGeometryReference(
                request.Section.ReferenceMetadata ?? throw new InvalidOperationException("Mesh generation requires section reference metadata.")));

        return new MeshGenerationResult(
            Accepted: false,
            Mesh: null,
            Recipe: recipe,
            Diagnostics: diagnostics);
    }

    public MeshGenerationResult CreateResult(SolverMesh mesh, MeshQualityReport qualityReport)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(qualityReport);

        var recipe = mesh.Recipe with
        {
            WarningsIssued = qualityReport.Diagnostics.HasEvents,
        };
        var resultMesh = new SolverMesh(
            mesh.Cells,
            mesh.Faces,
            mesh.Boundaries,
            mesh.BodyIdentities,
            recipe);

        return new MeshGenerationResult(
            Accepted: qualityReport.Accepted,
            Mesh: resultMesh,
            Recipe: recipe,
            Diagnostics: qualityReport.Diagnostics);
    }

    private static string BuildOverrideSummary(MeshGenerationOverrides? overrides)
    {
        if (overrides is null)
        {
            return "Preset only";
        }

        var entries = new List<string>();
        Add(entries, nameof(MeshGenerationOverrides.TargetSurfacePointsPerBody), overrides.TargetSurfacePointsPerBody);
        Add(entries, nameof(MeshGenerationOverrides.MaximumBackgroundIntervalsPerAxis), overrides.MaximumBackgroundIntervalsPerAxis);
        Add(entries, nameof(MeshGenerationOverrides.TopologyKind), overrides.TopologyKind);
        Add(entries, nameof(MeshGenerationOverrides.FirstLayerHeight), overrides.FirstLayerHeight);
        Add(entries, nameof(MeshGenerationOverrides.LayerGrowthFactor), overrides.LayerGrowthFactor);
        Add(entries, nameof(MeshGenerationOverrides.WallLayerCount), overrides.WallLayerCount);
        Add(entries, nameof(MeshGenerationOverrides.WakeLengthInReferenceChords), overrides.WakeLengthInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.WakeHalfWidthInReferenceChords), overrides.WakeHalfWidthInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.WakeTargetCellSizeInReferenceChords), overrides.WakeTargetCellSizeInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.FarfieldRadiusInReferenceChords), overrides.FarfieldRadiusInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.NearBodyRefinementBandThicknessInReferenceChords), overrides.NearBodyRefinementBandThicknessInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.NearBodyTargetCellSizeInReferenceChords), overrides.NearBodyTargetCellSizeInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.NearBodyGlobalXAxisBandThicknessInReferenceChords), overrides.NearBodyGlobalXAxisBandThicknessInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.NearBodyGlobalYAxisBandThicknessInReferenceChords), overrides.NearBodyGlobalYAxisBandThicknessInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.NearBodyGlobalXAxisTargetCellSizeInReferenceChords), overrides.NearBodyGlobalXAxisTargetCellSizeInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.NearBodyGlobalYAxisTargetCellSizeInReferenceChords), overrides.NearBodyGlobalYAxisTargetCellSizeInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.BodyIntersectingCellMaximumSizeRatio), overrides.BodyIntersectingCellMaximumSizeRatio);
        Add(entries, nameof(MeshGenerationOverrides.LeadingEdgeRefinementRadiusInReferenceChords), overrides.LeadingEdgeRefinementRadiusInReferenceChords);
        Add(entries, nameof(MeshGenerationOverrides.TrailingEdgeRefinementRadiusInReferenceChords), overrides.TrailingEdgeRefinementRadiusInReferenceChords);

        return entries.Count == 0
            ? "Preset only"
            : string.Join("; ", entries);
    }

    private static void Add<T>(ICollection<string> entries, string name, T? value)
    {
        if (value is null)
        {
            return;
        }

        entries.Add($"{name}={value}");
    }
}
