using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Sizing;

namespace CustomFoilSolver.Meshing.Tests.Contracts;

public sealed class MeshGenerationContractTests
{
    [Fact]
    public void MeshGenerationRequest_accepts_geometry_preset_overrides_and_operating_hint()
    {
        var section = CreateSectionGeometry();
        var overrides = new MeshGenerationOverrides(
            TargetSurfacePointsPerBody: 220,
            WakeLengthInReferenceChords: 18.0,
            FarfieldRadiusInReferenceChords: 40.0);
        var operatingPoint = new MeshOperatingPointHint(
            ReferenceReynoldsNumber: 2_500_000.0,
            TargetWallYPlus: 1.0,
            Notes: "Low-speed validation case");

        var request = new MeshGenerationRequest(
            section,
            MeshGenerationPreset.HighLiftGapAware,
            overrides,
            operatingPoint);

        Assert.Same(section, request.Section);
        Assert.Equal(MeshGenerationPreset.HighLiftGapAware, request.Preset);
        Assert.Same(overrides, request.Overrides);
        Assert.Same(operatingPoint, request.OperatingPointHint);
    }

    [Fact]
    public void MeshGenerationPreset_surface_is_small_and_supported()
    {
        var presets = Enum.GetValues<MeshGenerationPreset>();

        Assert.Equal(3, presets.Length);
        Assert.Contains(MeshGenerationPreset.SolverDefault, presets);
        Assert.Contains(MeshGenerationPreset.HighLiftGapAware, presets);
        Assert.Contains(MeshGenerationPreset.ValidationFarfield, presets);
    }

    [Fact]
    public void MeshGenerationOverrides_rejects_unsafe_override_inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshGenerationOverrides(TargetSurfacePointsPerBody: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshGenerationOverrides(MaximumBackgroundIntervalsPerAxis: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshGenerationOverrides(FirstLayerHeight: 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshGenerationOverrides(LayerGrowthFactor: 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshGenerationOverrides(WallLayerCount: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshGenerationOverrides(WakeLengthInReferenceChords: 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshGenerationOverrides(WakeHalfWidthInReferenceChords: 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshGenerationOverrides(WakeTargetCellSizeInReferenceChords: 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshGenerationOverrides(FarfieldRadiusInReferenceChords: 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshGenerationOverrides(NearBodyRefinementBandThicknessInReferenceChords: 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshGenerationOverrides(NearBodyTargetCellSizeInReferenceChords: 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshGenerationOverrides(LeadingEdgeRefinementRadiusInReferenceChords: 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MeshGenerationOverrides(TrailingEdgeRefinementRadiusInReferenceChords: 0.0));
    }

    [Fact]
    public void MeshGenerationResult_records_wall_spacing_assumption_that_was_used()
    {
        var metadata = MeshRecipeMetadata.ForAcceptedMesh(
            MeshGenerationPreset.SolverDefault,
            BoundaryLayerDefaults.ConservativeEnvelope,
            referenceChord: 1.5,
            warningsIssued: false,
            overrideSummary: "Preset only",
            referenceConventions: new MeshReferenceConventions(
                1.5,
                1.0,
                "ExplicitPhysicalChord",
                "ReferenceChordTimesUnitSpan",
                "CanonicalFreestreamPositiveX"));
        var mesh = new SolverMesh(
            Cells: [new SolverCell(0, [0, 1, 2], SolverCellType.Fluid)],
            Faces:
            [
                new SolverFace(
                    0,
                    Start: new SolverPoint(0.0, 0.0),
                    End: new SolverPoint(1.0, 0.0),
                    LeftCellId: 0,
                    RightCellId: null,
                    BoundarySegmentId: "farfield-bottom")
            ],
            Boundaries:
            [
                new SolverBoundarySegment(
                    SegmentId: "farfield-bottom",
                    BoundaryType: SolverBoundaryType.Farfield,
                    BodyId: null,
                    FaceIds: [0])
            ],
            BodyIdentities: [new SolverBodyIdentity("main", "Main element", 0)],
            Recipe: metadata);
        var diagnostics = MeshGenerationDiagnostics.Empty;

        var result = new MeshGenerationResult(true, mesh, metadata, diagnostics);

        Assert.True(result.Accepted);
        Assert.Same(mesh, result.Mesh);
        Assert.Equal(BoundaryLayerDefaults.ConservativeEnvelope.AssumptionId, result.Recipe.WallSpacing.AssumptionId);
        Assert.Equal(BoundaryLayerDefaults.ConservativeEnvelope.ReferenceReynoldsNumber, result.Recipe.WallSpacing.ReferenceReynoldsNumber);
        Assert.False(result.Diagnostics.HasErrors);
    }

    private static SectionGeometry CreateSectionGeometry()
    {
        return new SectionGeometry(
            "NACA0012",
            new CanonicalSectionFrame("CanonicalSection", "Leading edge at X=0 and chord aligned with +X."),
            [
                new SectionElement(
                    "main",
                    0,
                    "NACA0012",
                    [new SectionPoint(1.0, 0.0), new SectionPoint(0.0, 0.1), new SectionPoint(0.0, -0.1), new SectionPoint(1.0, 0.0)],
                    null)
            ],
            new GeometryReferenceMetadata(
                1.5,
                1.5,
                1.0,
                "ExplicitPhysicalChord",
                "ReferenceChordTimesUnitSpan",
                "CanonicalFreestreamPositiveX"),
            GeometryDiagnostics.Empty);
    }
}
