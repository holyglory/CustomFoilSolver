using System.Text.Json;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Diagnostics;
using CustomFoilSolver.Meshing.Cartesian;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Tests.Generation;

public sealed class SectionMesherTests
{
    [Fact]
    public void Generate_returns_deterministic_cartesian_single_element_solver_mesh_with_rectangular_farfield_boundaries()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var request = new MeshGenerationRequest(geometry, MeshGenerationPreset.SolverDefault);
        var mesher = new SectionMesher();

        var first = mesher.Generate(request);
        var second = mesher.Generate(request);

        Assert.True(first.Accepted, FormatDiagnostics(first));
        Assert.NotNull(first.Mesh);
        Assert.Equal(FormatMesh(first.Mesh!), FormatMesh(second.Mesh!));
        Assert.Equal(first.Recipe.Preset, second.Recipe.Preset);
        Assert.Equal(first.Recipe.ReferenceChord, second.Recipe.ReferenceChord);
        Assert.Equal(first.Recipe.Refinement.DeterministicSignature, second.Recipe.Refinement.DeterministicSignature);
        Assert.False(first.Diagnostics.HasErrors);

        var mesh = first.Mesh!;
        Assert.True(mesh.Cells.Count > 0);
        Assert.Contains(mesh.Cells, cell => cell.CellType == SolverCellType.CutCell);
        Assert.DoesNotContain(mesh.Cells, cell => cell.CellType == SolverCellType.BoundaryLayer);
        Assert.Contains(mesh.Cells, cell => cell.CellType == SolverCellType.Fluid);
        Assert.Contains(mesh.Boundaries, boundary => boundary.BoundaryType == SolverBoundaryType.Wall && boundary.BodyId == "main");
        Assert.Contains(mesh.Boundaries, boundary => boundary.BoundaryType == SolverBoundaryType.Farfield);
        AssertHasNoUnmatchedInteriorFaces(mesh);
        AssertFarfieldBoundariesFormAxisAlignedRectangle(mesh);
        Assert.Single(first.Recipe.Refinement.WakeRegions);
        Assert.Empty(first.Recipe.Refinement.GapRegions);

        Assert.Single(mesh.BodyIdentities);
        Assert.Equal("main", mesh.BodyIdentities[0].BodyId);
        Assert.Equal(mesh.Recipe.Refinement.DeterministicSignature, first.Recipe.Refinement.DeterministicSignature);
    }

    [Fact]
    public void Generate_allows_forcing_legacy_cartesian_cut_cell_meshing_for_single_element_regression_checks()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var request = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(TopologyKind: MeshTopologyKind.CartesianCutCell));
        var mesher = new SectionMesher();

        var result = mesher.Generate(request);

        Assert.True(result.Accepted);
        Assert.NotNull(result.Mesh);
        Assert.Contains(result.Mesh!.Cells, cell => cell.CellType == SolverCellType.CutCell);
    }

    [Fact]
    public void Generate_keeps_symmetric_single_element_cartesian_mesh_mirrored_about_centerline()
    {
        var geometry = ImportAcceptedCase("naca0012-tmr-single");
        var request = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(TopologyKind: MeshTopologyKind.CartesianCutCell));
        var mesher = new SectionMesher();

        var result = mesher.Generate(request);

        Assert.True(result.Accepted, FormatDiagnostics(result));
        Assert.NotNull(result.Mesh);
        AssertFarfieldBoundariesFormAxisAlignedRectangle(result.Mesh!);
        AssertMeshIsSymmetricAboutHorizontalCenterline(result.Mesh!, tolerance: 1.0e-6);
    }

    [Fact]
    public void Generate_preserves_multi_element_body_identity_and_gap_channel_deterministically()
    {
        var geometry = ImportAcceptedCase("synthetic-two-element");
        var request = new MeshGenerationRequest(geometry, MeshGenerationPreset.HighLiftGapAware);
        var mesher = new SectionMesher();

        var first = mesher.Generate(request);
        var second = mesher.Generate(request);

        Assert.True(first.Accepted, FormatDiagnostics(first));
        Assert.NotNull(first.Mesh);
        Assert.Equal(FormatMesh(first.Mesh!), FormatMesh(second.Mesh!));
        Assert.Equal(first.Recipe.Refinement.DeterministicSignature, second.Recipe.Refinement.DeterministicSignature);

        var mesh = first.Mesh!;
        Assert.Equal(["main", "flap"], mesh.BodyIdentities.Select(body => body.BodyId).ToArray());
        Assert.Equal(2, mesh.Boundaries.Count(boundary => boundary.BoundaryType == SolverBoundaryType.Wall));
        Assert.Equal(2, first.Recipe.Refinement.WakeRegions.Count);
        Assert.Single(first.Recipe.Refinement.GapRegions);

        var gapRule = first.Recipe.Refinement.GapRegions[0];
        Assert.Equal("main", gapRule.BodyId);
        Assert.Equal("flap", gapRule.RelatedBodyId);
        Assert.True(gapRule.MinimumClearance > 0.0);
        Assert.Equal(first.Recipe.WarningsIssued, first.Diagnostics.HasEvents);
        Assert.Equal(first.Recipe, first.Mesh!.Recipe);
        Assert.Contains(first.Diagnostics.Events, diagnostic => diagnostic.Code == MeshDiagnosticCodes.MetricMinimumSignedCellArea);
        Assert.Contains(first.Diagnostics.Events, diagnostic => diagnostic.Code == MeshDiagnosticCodes.MetricWakeCoverage);
    }

    [Fact]
    public void Generate_keeps_nasa_three_element_fixture_deterministic_with_distinct_bodies()
    {
        var geometry = ImportAcceptedCase("nasa-tmr-three-element");
        var request = new MeshGenerationRequest(geometry, MeshGenerationPreset.HighLiftGapAware);
        var mesher = new SectionMesher();

        var first = mesher.Generate(request);
        var second = mesher.Generate(request);

        Assert.True(first.Accepted, FormatDiagnostics(first));
        Assert.NotNull(first.Mesh);
        Assert.Equal(FormatMesh(first.Mesh!), FormatMesh(second.Mesh!));
        Assert.Equal(["slat", "main", "flap"], first.Mesh!.BodyIdentities.Select(body => body.BodyId).ToArray());
        Assert.Equal(3, first.Recipe.Refinement.WakeRegions.Count);
        Assert.True(first.Recipe.Refinement.GapRegions.Count >= 2);
    }

    [Fact]
    public void Generate_rejects_unsafe_override_combinations_before_mesh_construction()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var request = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(UpstreamFarfieldExtentInReferenceChords: 0.5));
        var mesher = new SectionMesher();

        var result = mesher.Generate(request);

        Assert.False(result.Accepted);
        Assert.Null(result.Mesh);
        Assert.Equal(MeshGenerationPreset.SolverDefault, result.Recipe.Preset);
        Assert.Contains(result.Diagnostics.Errors, diagnostic => diagnostic.Code == MeshDiagnosticCodes.UnsafeOverrideRejected);
        Assert.Contains(
            result.Diagnostics.Errors,
            diagnostic => diagnostic.Message.Contains("Upstream farfield extent overrides", StringComparison.Ordinal));
        Assert.Empty(result.Recipe.Refinement.WakeRegions);
        Assert.Empty(result.Recipe.Refinement.GapRegions);
    }

    [Fact]
    public void Generate_accepts_uiuc_clarky_with_benchmark_operating_point_hint()
    {
        var geometry = ImportAcceptedCase("uiuc-clarky");
        var request = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            OperatingPointHint: new MeshOperatingPointHint(
                ReferenceReynoldsNumber: 200000.0,
                TargetWallYPlus: 1.0,
                Notes: "UIUC study hint"));
        var mesher = new SectionMesher();

        var result = mesher.Generate(request);

        Assert.True(result.Accepted, FormatDiagnostics(result));
        AssertHasNoUnmatchedInteriorFaces(result.Mesh!);
    }

    [Fact]
    public void Generate_accepts_uiuc_clarky_with_finer_uiuc_study_mesh_tuning()
    {
        var geometry = ImportAcceptedCase("uiuc-clarky");
        var request = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            Overrides: new MeshGenerationOverrides(
                TargetSurfacePointsPerBody: 260,
                WakeLengthInReferenceChords: 18.0,
                FarfieldRadiusInReferenceChords: 24.0),
            OperatingPointHint: new MeshOperatingPointHint(
                ReferenceReynoldsNumber: 200000.0,
                TargetWallYPlus: 1.0,
                Notes: "UIUC study hint"));
        var mesher = new SectionMesher();

        var result = mesher.Generate(request);

        Assert.True(result.Accepted, FormatDiagnostics(result));
        AssertHasNoUnmatchedInteriorFaces(result.Mesh!);
    }

    [Fact]
    public void Generate_accepts_uiuc_s1210_with_uiuc_study_mesh_tuning()
    {
        var geometry = ImportAcceptedCase("uiuc-s1210");
        var request = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            Overrides: new MeshGenerationOverrides(
                TargetSurfacePointsPerBody: 260,
                WakeLengthInReferenceChords: 18.0,
                FarfieldRadiusInReferenceChords: 24.0),
            OperatingPointHint: new MeshOperatingPointHint(
                ReferenceReynoldsNumber: 200900.0,
                TargetWallYPlus: 1.0,
                Notes: "UIUC study hint"));
        var mesher = new SectionMesher();

        var result = mesher.Generate(request);

        Assert.True(result.Accepted, FormatDiagnostics(result));
        AssertHasNoUnmatchedInteriorFaces(result.Mesh!);
    }

    [Fact]
    public void Generate_cut_cell_mesh_respects_finer_near_body_targets_on_large_farfield_domains()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var mesher = new SectionMesher();
        var coarseRequest = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            Overrides: new MeshGenerationOverrides(
                TopologyKind: MeshTopologyKind.CartesianCutCell,
                TargetSurfacePointsPerBody: 260,
                MaximumBackgroundIntervalsPerAxis: 96,
                FarfieldRadiusInReferenceChords: 24.0,
                NearBodyTargetCellSizeInReferenceChords: 0.02));
        var fineRequest = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            Overrides: new MeshGenerationOverrides(
                TopologyKind: MeshTopologyKind.CartesianCutCell,
                TargetSurfacePointsPerBody: 260,
                MaximumBackgroundIntervalsPerAxis: 96,
                FarfieldRadiusInReferenceChords: 24.0,
                NearBodyTargetCellSizeInReferenceChords: 0.005));

        var coarseResult = mesher.Generate(coarseRequest);
        var fineResult = mesher.Generate(fineRequest);

        Assert.True(coarseResult.Accepted, FormatDiagnostics(coarseResult));
        Assert.True(fineResult.Accepted, FormatDiagnostics(fineResult));
        Assert.NotNull(coarseResult.Mesh);
        Assert.NotNull(fineResult.Mesh);

        var coarseEnvelope = ComputeWallAdjacentCellSpanEnvelope(coarseResult.Mesh!);
        var fineEnvelope = ComputeWallAdjacentCellSpanEnvelope(fineResult.Mesh!);

        Assert.True(
            fineEnvelope.MaxWidth < coarseEnvelope.MaxWidth || fineEnvelope.MaxHeight < coarseEnvelope.MaxHeight,
            $"Expected finer near-body target to tighten wall-adjacent spans, but coarse envelope was ({coarseEnvelope.MaxWidth:G6}, {coarseEnvelope.MaxHeight:G6}) and fine envelope was ({fineEnvelope.MaxWidth:G6}, {fineEnvelope.MaxHeight:G6}).");
    }

    [Fact]
    public void Generate_cut_cell_mesh_respects_finer_global_axis_targets_near_the_body()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var mesher = new SectionMesher();
        var coarseRequest = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            Overrides: new MeshGenerationOverrides(
                TopologyKind: MeshTopologyKind.CartesianCutCell));
        var fineRequest = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            Overrides: new MeshGenerationOverrides(
                TopologyKind: MeshTopologyKind.CartesianCutCell,
                TargetSurfacePointsPerBody: 260,
                MaximumBackgroundIntervalsPerAxis: 112,
                FarfieldRadiusInReferenceChords: 20.0,
                NearBodyGlobalXAxisBandThicknessInReferenceChords: 0.24,
                NearBodyGlobalYAxisBandThicknessInReferenceChords: 0.20,
                NearBodyGlobalXAxisTargetCellSizeInReferenceChords: 0.010,
                NearBodyGlobalYAxisTargetCellSizeInReferenceChords: 0.0095,
                BodyIntersectingCellMaximumSizeRatio: 1.90));

        var coarseResult = mesher.Generate(coarseRequest);
        var fineResult = mesher.Generate(fineRequest);

        Assert.True(coarseResult.Accepted, FormatDiagnostics(coarseResult));
        Assert.True(fineResult.Accepted, FormatDiagnostics(fineResult));
        Assert.NotNull(coarseResult.Mesh);
        Assert.NotNull(fineResult.Mesh);

        var coarseEnvelope = ComputeWallAdjacentCellSpanEnvelope(coarseResult.Mesh!);
        var fineEnvelope = ComputeWallAdjacentCellSpanEnvelope(fineResult.Mesh!);

        Assert.True(
            fineEnvelope.MaxWidth < coarseEnvelope.MaxWidth,
            $"Expected tighter global x-axis refinement to reduce maximum wall-adjacent cell width, but coarse width was {coarseEnvelope.MaxWidth:G6} and fine width was {fineEnvelope.MaxWidth:G6}.");
        Assert.True(
            fineEnvelope.MaxHeight < coarseEnvelope.MaxHeight,
            $"Expected tighter global y-axis refinement to reduce maximum wall-adjacent cell height, but coarse height was {coarseEnvelope.MaxHeight:G6} and fine height was {fineEnvelope.MaxHeight:G6}.");
    }

    [Fact]
    public void Generate_cut_cell_mesh_keeps_wall_adjacent_cells_within_requested_comparable_size_ratio()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var request = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            Overrides: new MeshGenerationOverrides(
                TopologyKind: MeshTopologyKind.CartesianCutCell,
                TargetSurfacePointsPerBody: 260,
                MaximumBackgroundIntervalsPerAxis: 112,
                FarfieldRadiusInReferenceChords: 20.0,
                NearBodyGlobalXAxisBandThicknessInReferenceChords: 0.24,
                NearBodyGlobalYAxisBandThicknessInReferenceChords: 0.20,
                NearBodyGlobalXAxisTargetCellSizeInReferenceChords: 0.010,
                NearBodyGlobalYAxisTargetCellSizeInReferenceChords: 0.0095,
                BodyIntersectingCellMaximumSizeRatio: 1.90));
        var mesher = new SectionMesher();

        var result = mesher.Generate(request);

        Assert.True(result.Accepted, FormatDiagnostics(result));
        Assert.NotNull(result.Mesh);

        var envelope = ComputeWallAdjacentCellSpanEnvelope(result.Mesh!);
        var referenceChord = result.Recipe.ReferenceChord;
        var allowedMaximumWidth = referenceChord * request.Overrides!.NearBodyGlobalXAxisTargetCellSizeInReferenceChords!.Value * request.Overrides.BodyIntersectingCellMaximumSizeRatio!.Value * 1.12;
        var allowedMaximumHeight = referenceChord * request.Overrides.NearBodyGlobalYAxisTargetCellSizeInReferenceChords!.Value * request.Overrides.BodyIntersectingCellMaximumSizeRatio!.Value * 1.12;

        Assert.True(
            envelope.MaxWidth <= allowedMaximumWidth,
            $"Expected wall-adjacent maximum width <= {allowedMaximumWidth:G6}, but observed {envelope.MaxWidth:G6}.");
        Assert.True(
            envelope.MaxHeight <= allowedMaximumHeight,
            $"Expected wall-adjacent maximum height <= {allowedMaximumHeight:G6}, but observed {envelope.MaxHeight:G6}.");
    }

    [Fact]
    public void Generate_cut_cell_mesh_keeps_naca0012_review_defaults_wall_adjacent_cells_tight_and_comparable()
    {
        var geometry = ImportAcceptedCase("naca0012-tmr-single");
        var request = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            Overrides: new MeshGenerationOverrides(
                TopologyKind: MeshTopologyKind.CartesianCutCell,
                TargetSurfacePointsPerBody: 64,
                MaximumBackgroundIntervalsPerAxis: 56,
                WallLayerCount: 16,
                LayerGrowthFactor: 1.15,
                WakeLengthInReferenceChords: 4.5,
                FarfieldRadiusInReferenceChords: 8.0,
                UpstreamFarfieldExtentInReferenceChords: 3.5,
                DownstreamFarfieldExtentInReferenceChords: 7.0,
                LateralFarfieldExtentInReferenceChords: 4.5,
                NearBodyRefinementBandThicknessInReferenceChords: 0.16,
                NearBodyTargetCellSizeInReferenceChords: 0.006,
                NearBodyGlobalXAxisBandThicknessInReferenceChords: 0.22,
                NearBodyGlobalYAxisBandThicknessInReferenceChords: 0.14,
                NearBodyGlobalXAxisTargetCellSizeInReferenceChords: 0.014,
                NearBodyGlobalYAxisTargetCellSizeInReferenceChords: 0.009,
                BodyIntersectingCellMaximumSizeRatio: 1.25,
                LeadingEdgeRefinementRadiusInReferenceChords: 0.055,
                TrailingEdgeRefinementRadiusInReferenceChords: 0.03));
        var mesher = new SectionMesher();

        var result = mesher.Generate(request);

        Assert.True(result.Accepted, FormatDiagnostics(result));
        Assert.NotNull(result.Mesh);

        var envelope = ComputeWallAdjacentCellSpanEnvelope(result.Mesh!);
        Assert.True(envelope.MaxWidth <= 0.030, $"Expected wall-adjacent width <= 0.030, but observed {envelope.MaxWidth:G6}.");
        Assert.True(envelope.MaxHeight <= 0.018, $"Expected wall-adjacent height <= 0.018, but observed {envelope.MaxHeight:G6}.");
    }

    [Fact]
    public void Generate_cut_cell_mesh_keeps_horizontal_and_vertical_guides_clear_of_surface_extrema()
    {
        var geometry = ImportAcceptedCase("naca0012-tmr-single");
        var overrides = new MeshGenerationOverrides(
            TopologyKind: MeshTopologyKind.CartesianCutCell,
            TargetSurfacePointsPerBody: 64,
            MaximumBackgroundIntervalsPerAxis: 56,
            WallLayerCount: 16,
            LayerGrowthFactor: 1.15,
            NearBodyRefinementBandThicknessInReferenceChords: 0.16,
            NearBodyTargetCellSizeInReferenceChords: 0.006,
            NearBodyGlobalXAxisBandThicknessInReferenceChords: 0.22,
            NearBodyGlobalYAxisBandThicknessInReferenceChords: 0.14,
            NearBodyGlobalXAxisTargetCellSizeInReferenceChords: 0.014,
            NearBodyGlobalYAxisTargetCellSizeInReferenceChords: 0.009,
            BodyIntersectingCellMaximumSizeRatio: 1.25,
            LeadingEdgeRefinementRadiusInReferenceChords: 0.055,
            TrailingEdgeRefinementRadiusInReferenceChords: 0.03);
        var request = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            overrides);
        var mesher = new SectionMesher();

        var result = mesher.Generate(request);

        Assert.True(result.Accepted, FormatDiagnostics(result));
        Assert.NotNull(result.Mesh);

        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault, overrides);
        var chain = Assert.Single(surfaces.Chains);
        var bounds = GetBounds(chain);
        var nonWallFaceIds = result.Mesh!.Boundaries
            .Where(boundary => boundary.BoundaryType != SolverBoundaryType.Wall)
            .SelectMany(boundary => boundary.FaceIds)
            .Distinct()
            .ToHashSet();
        var axisTolerance = 5.0e-6;
        var horizontalLevels = result.Mesh.Faces
            .Where(face => nonWallFaceIds.Contains(face.Id))
            .Where(face => NearlyEqual(face.Start.Y, face.End.Y, axisTolerance))
            .Select(face => face.Start.Y)
            .Distinct()
            .ToArray();
        var verticalLevels = result.Mesh.Faces
            .Where(face => nonWallFaceIds.Contains(face.Id))
            .Where(face => NearlyEqual(face.Start.X, face.End.X, axisTolerance))
            .Select(face => face.Start.X)
            .Distinct()
            .ToArray();

        Assert.DoesNotContain(horizontalLevels, y => NearlyEqual(y, bounds.MinY, axisTolerance));
        Assert.DoesNotContain(horizontalLevels, y => NearlyEqual(y, bounds.MaxY, axisTolerance));
        Assert.DoesNotContain(verticalLevels, x => NearlyEqual(x, chain.LeadingEdge.X, axisTolerance));
        Assert.DoesNotContain(verticalLevels, x => NearlyEqual(x, chain.TrailingEdgeMidpoint.X, axisTolerance));
    }

    [Fact]
    public void Generate_cut_cell_mesh_increasing_wall_layers_increases_near_foil_mesh_density()
    {
        var geometry = ImportAcceptedCase("naca0012-tmr-single");
        var lowRequest = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(
                TopologyKind: MeshTopologyKind.CartesianCutCell,
                WallLayerCount: 6,
                LayerGrowthFactor: 1.15,
                NearBodyRefinementBandThicknessInReferenceChords: 0.16,
                NearBodyTargetCellSizeInReferenceChords: 0.006,
                NearBodyGlobalYAxisBandThicknessInReferenceChords: 0.14,
                NearBodyGlobalYAxisTargetCellSizeInReferenceChords: 0.009));
        var highRequest = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            new MeshGenerationOverrides(
                TopologyKind: MeshTopologyKind.CartesianCutCell,
                WallLayerCount: 22,
                LayerGrowthFactor: 1.10,
                NearBodyRefinementBandThicknessInReferenceChords: 0.16,
                NearBodyTargetCellSizeInReferenceChords: 0.006,
                NearBodyGlobalYAxisBandThicknessInReferenceChords: 0.14,
                NearBodyGlobalYAxisTargetCellSizeInReferenceChords: 0.009));
        var mesher = new SectionMesher();

        var lowResult = mesher.Generate(lowRequest);
        var highResult = mesher.Generate(highRequest);

        Assert.True(lowResult.Accepted, FormatDiagnostics(lowResult));
        Assert.True(highResult.Accepted, FormatDiagnostics(highResult));

        Assert.True(
            highResult.Mesh!.Cells.Count > lowResult.Mesh!.Cells.Count,
            $"Expected more wall layers to increase the near-foil mesh density, but low-layer mesh had {lowResult.Mesh!.Cells.Count} cells and high-layer mesh had {highResult.Mesh!.Cells.Count}.");
    }

    [Fact]
    public void Generate_cut_cell_mesh_respects_explicit_rectangular_farfield_extent_overrides()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var request = new MeshGenerationRequest(
            geometry,
            MeshGenerationPreset.SolverDefault,
            Overrides: new MeshGenerationOverrides(
                TopologyKind: MeshTopologyKind.CartesianCutCell,
                WakeLengthInReferenceChords: 6.0,
                FarfieldRadiusInReferenceChords: 8.0,
                UpstreamFarfieldExtentInReferenceChords: 4.0,
                DownstreamFarfieldExtentInReferenceChords: 8.0,
                LateralFarfieldExtentInReferenceChords: 5.0));
        var mesher = new SectionMesher();

        var result = mesher.Generate(request);

        Assert.True(result.Accepted, FormatDiagnostics(result));
        Assert.NotNull(result.Mesh);
        AssertFarfieldBoundariesFormAxisAlignedRectangle(result.Mesh!);

        var (farfieldMinX, farfieldMaxX, farfieldMinY, farfieldMaxY) = ComputeFarfieldBounds(result.Mesh!);
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault, request.Overrides);
        var sizing = MeshSizingField.Compose(surfaces, MeshGenerationPreset.SolverDefault, request.Overrides);
        var expectedDomain = new FarfieldDomainBuilder().Build(surfaces, sizing);

        Assert.Equal(expectedDomain.MinX, farfieldMinX, 3);
        Assert.Equal(expectedDomain.MaxX, farfieldMaxX, 3);
        Assert.Equal(expectedDomain.MinY, farfieldMinY, 3);
        Assert.Equal(expectedDomain.MaxY, farfieldMaxY, 3);
    }

    private static void AssertHasNoUnmatchedInteriorFaces(SolverMesh mesh)
    {
        Assert.DoesNotContain(
            mesh.Faces,
            face => face.RightCellId is null && string.IsNullOrWhiteSpace(face.BoundarySegmentId));
    }

    private static double ComputeMinimumCellSpan(SolverMesh mesh)
    {
        var facesById = mesh.Faces.ToDictionary(face => face.Id);
        return mesh.Cells
            .Select(cell =>
            {
                var faces = cell.FaceIds.Select(faceId => facesById[faceId]).ToArray();
                var minX = faces.Min(face => Math.Min(face.Start.X, face.End.X));
                var maxX = faces.Max(face => Math.Max(face.Start.X, face.End.X));
                var minY = faces.Min(face => Math.Min(face.Start.Y, face.End.Y));
                var maxY = faces.Max(face => Math.Max(face.Start.Y, face.End.Y));
                return Math.Min(maxX - minX, maxY - minY);
            })
            .Min();
    }

    private static (double MinX, double MaxX, double MinY, double MaxY) ComputeFarfieldBounds(SolverMesh mesh)
    {
        var facesById = mesh.Faces.ToDictionary(face => face.Id);
        var farfieldFaces = mesh.Boundaries
            .Where(boundary => boundary.BoundaryType == SolverBoundaryType.Farfield)
            .SelectMany(boundary => boundary.FaceIds)
            .Distinct()
            .Select(faceId => facesById[faceId])
            .ToArray();

        Assert.NotEmpty(farfieldFaces);
        return (
            farfieldFaces.Min(face => Math.Min(face.Start.X, face.End.X)),
            farfieldFaces.Max(face => Math.Max(face.Start.X, face.End.X)),
            farfieldFaces.Min(face => Math.Min(face.Start.Y, face.End.Y)),
            farfieldFaces.Max(face => Math.Max(face.Start.Y, face.End.Y)));
    }

    private static WallAdjacentCellSpanEnvelope ComputeWallAdjacentCellSpanEnvelope(SolverMesh mesh)
    {
        var facesById = mesh.Faces.ToDictionary(face => face.Id);
        var cellsById = mesh.Cells.ToDictionary(cell => cell.Id);
        var wallAdjacentCells = mesh.Boundaries
            .Where(boundary => boundary.BoundaryType == SolverBoundaryType.Wall)
            .SelectMany(boundary => boundary.FaceIds)
            .Distinct()
            .Select(faceId => facesById[faceId].LeftCellId)
            .Distinct()
            .Select(cellId => cellsById[cellId])
            .ToArray();

        Assert.NotEmpty(wallAdjacentCells);

        var spans = wallAdjacentCells
            .Select(cell =>
            {
                var faces = cell.FaceIds.Select(faceId => facesById[faceId]).ToArray();
                var minX = faces.Min(face => Math.Min(face.Start.X, face.End.X));
                var maxX = faces.Max(face => Math.Max(face.Start.X, face.End.X));
                var minY = faces.Min(face => Math.Min(face.Start.Y, face.End.Y));
                var maxY = faces.Max(face => Math.Max(face.Start.Y, face.End.Y));
                return new CellSpan(maxX - minX, maxY - minY);
            })
            .ToArray();

        return new WallAdjacentCellSpanEnvelope(
            spans.Max(span => span.Width),
            spans.Max(span => span.Height),
            spans.Min(span => span.Width),
            spans.Min(span => span.Height),
            spans.Length);
    }

    private static (double MinX, double MaxX, double MinY, double MaxY) GetBounds(SectionSurfaceChain chain)
    {
        return (
            chain.Loop.Min(point => point.X),
            chain.Loop.Max(point => point.X),
            chain.Loop.Min(point => point.Y),
            chain.Loop.Max(point => point.Y));
    }

    private static void AssertFarfieldBoundariesFormAxisAlignedRectangle(SolverMesh mesh, double tolerance = 1.0e-9)
    {
        var facesById = mesh.Faces.ToDictionary(face => face.Id);
        var farfieldFaces = mesh.Boundaries
            .Where(boundary => boundary.BoundaryType == SolverBoundaryType.Farfield)
            .SelectMany(boundary => boundary.FaceIds)
            .Distinct()
            .Select(faceId => facesById[faceId])
            .ToArray();

        Assert.NotEmpty(farfieldFaces);

        var minX = farfieldFaces.Min(face => Math.Min(face.Start.X, face.End.X));
        var maxX = farfieldFaces.Max(face => Math.Max(face.Start.X, face.End.X));
        var minY = farfieldFaces.Min(face => Math.Min(face.Start.Y, face.End.Y));
        var maxY = farfieldFaces.Max(face => Math.Max(face.Start.Y, face.End.Y));

        Assert.All(farfieldFaces, face =>
        {
            var isVertical = Math.Abs(face.Start.X - face.End.X) <= tolerance;
            var isHorizontal = Math.Abs(face.Start.Y - face.End.Y) <= tolerance;
            Assert.True(isVertical || isHorizontal, $"Farfield face {face.Id} is not axis-aligned.");

            if (isVertical)
            {
                var x = face.Start.X;
                Assert.True(
                    NearlyEqual(x, minX, tolerance) || NearlyEqual(x, maxX, tolerance),
                    $"Farfield face {face.Id} is vertical but not on the rectangular domain boundary.");
            }
            else
            {
                var y = face.Start.Y;
                Assert.True(
                    NearlyEqual(y, minY, tolerance) || NearlyEqual(y, maxY, tolerance),
                    $"Farfield face {face.Id} is horizontal but not on the rectangular domain boundary.");
            }
        });
    }

    private static void AssertMeshIsSymmetricAboutHorizontalCenterline(SolverMesh mesh, double tolerance)
    {
        var (_, _, farfieldMinY, farfieldMaxY) = ComputeFarfieldBounds(mesh);
        var centerlineY = 0.5 * (farfieldMinY + farfieldMaxY);

        var axisAlignedFaceCoordinates = mesh.Faces
            .Where(face => NearlyEqual(face.Start.Y, face.End.Y, tolerance))
            .SelectMany(face => new[] { face.Start.Y, face.End.Y })
            .ToArray();
        Assert.NotEmpty(axisAlignedFaceCoordinates);
        var uniqueYLevels = axisAlignedFaceCoordinates
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
        var symmetryTolerance = Math.Max(tolerance, (farfieldMaxY - farfieldMinY) * 5.0e-4);
        foreach (var coordinate in uniqueYLevels)
        {
            var mirroredCoordinate = (2.0 * centerlineY) - coordinate;
            Assert.True(
                uniqueYLevels.Any(candidate => NearlyEqual(candidate, mirroredCoordinate, symmetryTolerance)),
                $"Coordinate y={coordinate:G17} does not have a mirrored counterpart across y={centerlineY:G17} within tolerance {symmetryTolerance:G17}.");
        }

    }

    private static SegmentKey CreateSegmentKey(SolverPoint start, SolverPoint end, double tolerance)
    {
        var first = Quantize(start, tolerance);
        var second = Quantize(end, tolerance);
        return first.CompareTo(second) <= 0
            ? new SegmentKey(first, second)
            : new SegmentKey(second, first);
    }

    private static QuantizedPoint Quantize(SolverPoint point, double tolerance)
    {
        return new QuantizedPoint(
            QuantizeCoordinate(point.X, tolerance),
            QuantizeCoordinate(point.Y, tolerance));
    }

    private static long QuantizeCoordinate(double value, double tolerance)
    {
        return checked((long)Math.Round(value / tolerance, MidpointRounding.AwayFromZero));
    }

    private static SolverPoint ReflectAcrossHorizontalAxis(SolverPoint point, double axisY)
    {
        return new SolverPoint(point.X, (2.0 * axisY) - point.Y);
    }

    private static bool NearlyEqual(double left, double right, double tolerance)
    {
        return Math.Abs(left - right) <= tolerance;
    }

    private static SectionGeometry ImportAcceptedCase(string caseName)
    {
        var entry = LoadManifest().Cases.Single(candidate => candidate.Name == caseName);
        var importer = new GeometryImporter(new SeligParser());
        var request = entry.Kind switch
        {
            "single-dat" => new GeometryImportRequest(
                entry.PhysicalReferenceChord,
                [new GeometryElementInput(entry.SingleElementId ?? "main", ReadFixture(entry.Path), entry.SingleElementSourceName)],
                sectionName: entry.SectionName),
            "section-json" => CreateMultiElementRequest(entry),
            _ => throw new InvalidOperationException($"Unsupported fixture kind '{entry.Kind}'."),
        };

        var result = importer.Import(request);
        Assert.True(result.Accepted);
        return result.Geometry!;
    }

    private static GeometryImportRequest CreateMultiElementRequest(RegressionCase entry)
    {
        var fixture = JsonSerializer.Deserialize<MultiElementFixture>(ReadFixture(entry.Path), JsonOptions())
            ?? throw new InvalidOperationException($"Failed to deserialize regression fixture '{entry.Path}'.");

        return new GeometryImportRequest(
            fixture.PhysicalReferenceChord,
            fixture.Elements.Select(element => new GeometryElementInput(element.ElementId, element.RawText, element.SourceName)).ToArray(),
            sectionName: fixture.SectionName);
    }

    private static RegressionManifest LoadManifest()
    {
        return JsonSerializer.Deserialize<RegressionManifest>(
            ReadFixture(Path.Combine("Geometry", "fixture-manifest.json")),
            JsonOptions()) ?? throw new InvalidOperationException("Failed to load geometry regression manifest.");
    }

    private static JsonSerializerOptions JsonOptions()
    {
        return new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        };
    }

    private static string ReadFixture(string relativePath)
    {
        return File.ReadAllText(Path.Combine(FixtureRoot(), relativePath));
    }

    private static string FixtureRoot()
    {
        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "CustomFoilSolver.Geometry.Tests",
            "Fixtures"));
    }

    private sealed record RegressionManifest(RegressionCase[] Cases);

    private sealed record RegressionCase(
        string Name,
        string Kind,
        string Path,
        string SectionName,
        double PhysicalReferenceChord,
        string? SingleElementId,
        string? SingleElementSourceName);

    private sealed record MultiElementFixture(string SectionName, double PhysicalReferenceChord, FixtureElement[] Elements);

    private sealed record FixtureElement(string ElementId, string SourceName, string RawText);

    private static string FormatMesh(SolverMesh mesh)
    {
        return string.Join(
            "||",
            mesh.Cells.Select(cell => $"{cell.Id}:{cell.CellType}:{string.Join(',', cell.FaceIds)}")
                .Concat(mesh.Faces.Select(face => $"{face.Id}:{face.Start.X:G17},{face.Start.Y:G17}>{face.End.X:G17},{face.End.Y:G17}:{face.LeftCellId}:{face.RightCellId}:{face.BoundarySegmentId}"))
                .Concat(mesh.Boundaries.Select(boundary => $"{boundary.SegmentId}:{boundary.BoundaryType}:{boundary.BodyId}:{string.Join(',', boundary.FaceIds)}"))
                .Concat(mesh.BodyIdentities.Select(body => $"{body.BodyId}:{body.DisplayName}:{body.InputOrder}")));
    }

    private static string FormatDiagnostics(MeshGenerationResult result)
    {
        return string.Join(
            " | ",
            result.Diagnostics.Errors.Select(diagnostic =>
                $"{diagnostic.Code}:{diagnostic.MeasuredValue:G6}:{diagnostic.Threshold:G6}")
                .DefaultIfEmpty("no-errors"));
    }

    private readonly record struct QuantizedPoint(long X, long Y) : IComparable<QuantizedPoint>
    {
        public int CompareTo(QuantizedPoint other)
        {
            var xComparison = X.CompareTo(other.X);
            return xComparison != 0
                ? xComparison
                : Y.CompareTo(other.Y);
        }
    }

    private readonly record struct SegmentKey(QuantizedPoint Start, QuantizedPoint End);

    private readonly record struct CellSpan(double Width, double Height);

    private readonly record struct WallAdjacentCellSpanEnvelope(
        double MaxWidth,
        double MaxHeight,
        double MinWidth,
        double MinHeight,
        int CellCount);

}
