using System.Text.Json;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Cartesian;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Layers;
using CustomFoilSolver.Meshing.Refinement;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Meshing.Surface;

namespace CustomFoilSolver.Meshing.Tests.Sizing;

public sealed class MeshSizingFieldTests
{
    [Fact]
    public void Compose_resolves_deterministic_section_wide_sizing_rules_and_recipe_metadata()
    {
        var geometry = ImportAcceptedCase("synthetic-two-element");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.HighLiftGapAware);
        var overrides = new MeshGenerationOverrides(
            TargetSurfacePointsPerBody: 240,
            MaximumBackgroundIntervalsPerAxis: 104,
            FirstLayerHeight: 4.0e-6,
            WakeLengthInReferenceChords: 18.0,
            WakeHalfWidthInReferenceChords: 0.8,
            WakeTargetCellSizeInReferenceChords: 0.0125,
            FarfieldRadiusInReferenceChords: 28.0);

        var first = MeshSizingField.Compose(surfaces, MeshGenerationPreset.HighLiftGapAware, overrides);
        var second = MeshSizingField.Compose(surfaces, MeshGenerationPreset.HighLiftGapAware, overrides);

        Assert.Equal(geometry.ReferenceMetadata!.ReferenceChord, first.SectionReferenceChord, 6);
        Assert.Equal(4.0e-6, first.WallSpacing.FirstLayerHeight, 12);
        Assert.Equal(104, first.BackgroundIntervalsPerAxis);
        Assert.Equal(18.0 * geometry.ReferenceMetadata.ReferenceChord, first.Wake.Length, 6);
        Assert.Equal(0.8 * geometry.ReferenceMetadata.ReferenceChord, first.Wake.HalfWidth, 6);
        Assert.Equal(0.0125 * geometry.ReferenceMetadata.ReferenceChord, first.Wake.StreamwiseCellSize, 9);
        Assert.Equal(first.Wake.StreamwiseCellSize, first.Wake.CrossStreamCellSize, 12);
        Assert.Equal(28.0 * geometry.ReferenceMetadata.ReferenceChord, first.Farfield.Radius, 6);
        Assert.True(first.BaseCellSize > 0.0);
        Assert.True(first.WallTransition.TargetThickness > first.WallSpacing.FirstLayerHeight);
        Assert.True(first.Surface.BandThickness > 0.0);
        Assert.True(first.Surface.SurfaceCellSize < first.BaseCellSize);
        Assert.True(first.Surface.LeadingEdgeCellSize < first.Surface.SurfaceCellSize);
        Assert.True(first.Surface.TrailingEdgeCellSize < first.BaseCellSize);
        Assert.Contains("WakeLengthInReferenceChords=18", first.Recipe.OverrideSummary, StringComparison.Ordinal);
        Assert.Contains("WakeHalfWidthInReferenceChords=0.8", first.Recipe.OverrideSummary, StringComparison.Ordinal);
        Assert.Contains("WakeTargetCellSizeInReferenceChords=0.0125", first.Recipe.OverrideSummary, StringComparison.Ordinal);
        Assert.Contains("MaximumBackgroundIntervalsPerAxis=104", first.Recipe.OverrideSummary, StringComparison.Ordinal);
        Assert.Equal(first.BaseCellSize, second.BaseCellSize, 12);
        Assert.Equal(first.Surface, second.Surface);
        Assert.Equal(first.Farfield, second.Farfield);
        Assert.Equal(first.Wake, second.Wake);
        Assert.Equal(first.Adaptive.GlobalTargetCellSize, second.Adaptive.GlobalTargetCellSize, 12);
        Assert.Equal(first.Adaptive.MaximumLocalRefinementDepth, second.Adaptive.MaximumLocalRefinementDepth);
        Assert.Equal(first.Adaptive.WakeSpreadAngleDegrees, second.Adaptive.WakeSpreadAngleDegrees, 12);
        Assert.Equal(first.Adaptive.BoundaryLayerBands, second.Adaptive.BoundaryLayerBands);
        Assert.Equal(first.Adaptive.WakeBands, second.Adaptive.WakeBands);
        Assert.Equal(first.DeterministicSignature, second.DeterministicSignature);
    }

    [Fact]
    public void Compose_allows_explicit_near_body_and_feature_refinement_overrides()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault);
        var overrides = new MeshGenerationOverrides(
            NearBodyRefinementBandThicknessInReferenceChords: 0.18,
            NearBodyTargetCellSizeInReferenceChords: 0.0075,
            LeadingEdgeRefinementRadiusInReferenceChords: 0.06,
            TrailingEdgeRefinementRadiusInReferenceChords: 0.03);

        var field = MeshSizingField.Compose(surfaces, MeshGenerationPreset.SolverDefault, overrides);

        Assert.Equal(0.18 * geometry.ReferenceMetadata!.ReferenceChord, field.Surface.BandThickness, 9);
        Assert.Equal(0.0075 * geometry.ReferenceMetadata.ReferenceChord, field.Surface.SurfaceCellSize, 9);
        Assert.Equal(0.06 * geometry.ReferenceMetadata.ReferenceChord, field.Surface.LeadingEdgeRadius, 9);
        Assert.Equal(0.03 * geometry.ReferenceMetadata.ReferenceChord, field.Surface.TrailingEdgeRadius, 9);
        Assert.Contains("NearBodyRefinementBandThicknessInReferenceChords=0.18", field.Recipe.OverrideSummary, StringComparison.Ordinal);
        Assert.Contains("NearBodyTargetCellSizeInReferenceChords=0.0075", field.Recipe.OverrideSummary, StringComparison.Ordinal);
    }

    [Fact]
    public void Compose_allows_explicit_rectangular_farfield_extent_overrides()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault);
        var overrides = new MeshGenerationOverrides(
            FarfieldRadiusInReferenceChords: 8.0,
            UpstreamFarfieldExtentInReferenceChords: 4.0,
            DownstreamFarfieldExtentInReferenceChords: 8.0,
            LateralFarfieldExtentInReferenceChords: 5.0);

        var field = MeshSizingField.Compose(surfaces, MeshGenerationPreset.SolverDefault, overrides);

        Assert.Equal(8.0 * geometry.ReferenceMetadata!.ReferenceChord, field.Farfield.Radius, 9);
        Assert.Equal(4.0 * geometry.ReferenceMetadata.ReferenceChord, field.Farfield.UpstreamExtent, 9);
        Assert.Equal(8.0 * geometry.ReferenceMetadata.ReferenceChord, field.Farfield.DownstreamExtent, 9);
        Assert.Equal(5.0 * geometry.ReferenceMetadata.ReferenceChord, field.Farfield.LateralExtent, 9);
        Assert.Contains("UpstreamFarfieldExtentInReferenceChords=4", field.Recipe.OverrideSummary, StringComparison.Ordinal);
        Assert.Contains("DownstreamFarfieldExtentInReferenceChords=8", field.Recipe.OverrideSummary, StringComparison.Ordinal);
        Assert.Contains("LateralFarfieldExtentInReferenceChords=5", field.Recipe.OverrideSummary, StringComparison.Ordinal);
    }

    [Fact]
    public void Compose_accepts_relaxed_rectangular_farfield_lower_bounds_for_quick_review_workflows()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault);
        var overrides = new MeshGenerationOverrides(
            FarfieldRadiusInReferenceChords: 3.0,
            UpstreamFarfieldExtentInReferenceChords: 1.0,
            DownstreamFarfieldExtentInReferenceChords: 2.0,
            LateralFarfieldExtentInReferenceChords: 1.0);

        var field = MeshSizingField.Compose(surfaces, MeshGenerationPreset.SolverDefault, overrides);

        Assert.Equal(3.0 * geometry.ReferenceMetadata!.ReferenceChord, field.Farfield.Radius, 9);
        Assert.Equal(1.0 * geometry.ReferenceMetadata.ReferenceChord, field.Farfield.UpstreamExtent, 9);
        Assert.Equal(2.0 * geometry.ReferenceMetadata.ReferenceChord, field.Farfield.DownstreamExtent, 9);
        Assert.Equal(1.0 * geometry.ReferenceMetadata.ReferenceChord, field.Farfield.LateralExtent, 9);
    }

    [Fact]
    public void Compose_rejects_unsafe_override_combinations_early()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.SolverDefault);
        var overrides = new MeshGenerationOverrides(
            FirstLayerHeight: 0.05,
            LayerGrowthFactor: 1.6,
            WallLayerCount: 24,
            FarfieldRadiusInReferenceChords: 2.0);

        var error = Assert.Throws<ArgumentException>(() =>
            MeshSizingField.Compose(surfaces, MeshGenerationPreset.SolverDefault, overrides));

        Assert.Contains("farfield", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_places_validation_farfield_domain_further_than_solver_default()
    {
        var geometry = ImportAcceptedCase("synthetic-noisy-single");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.ValidationFarfield);
        var validationField = MeshSizingField.Compose(surfaces, MeshGenerationPreset.ValidationFarfield);
        var solverField = MeshSizingField.Compose(surfaces, MeshGenerationPreset.SolverDefault);

        var validationDomain = new FarfieldDomainBuilder().Build(surfaces, validationField);
        var solverDomain = new FarfieldDomainBuilder().Build(surfaces, solverField);

        Assert.True(validationDomain.UpstreamExtent > solverDomain.UpstreamExtent);
        Assert.True(validationDomain.DownstreamExtent > solverDomain.DownstreamExtent);
        Assert.True(validationDomain.LateralExtent > solverDomain.LateralExtent);
        Assert.True(validationDomain.Width > geometry.ReferenceMetadata!.ReferenceChord);
        Assert.True(validationDomain.Height > geometry.ReferenceMetadata.ReferenceChord);
    }

    [Fact]
    public void Plan_derives_repeatable_wake_and_gap_rules_from_sizing_field()
    {
        var geometry = ImportAcceptedCase("synthetic-two-element");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.HighLiftGapAware);
        var collars = new BoundaryLayerCollarBuilder().Build(surfaces, MeshGenerationPreset.HighLiftGapAware);
        var field = MeshSizingField.Compose(surfaces, MeshGenerationPreset.HighLiftGapAware);

        var firstWake = new WakeStripPlanner().Plan(surfaces, field);
        var secondWake = new WakeStripPlanner().Plan(surfaces, field);
        var firstGap = new GapRefinementPlanner().Plan(collars, field);
        var secondGap = new GapRefinementPlanner().Plan(collars, field);

        Assert.Equal(firstWake.DeterministicSignature, secondWake.DeterministicSignature);
        Assert.Equal(firstWake.Strips, secondWake.Strips);
        Assert.Equal(firstGap.DeterministicSignature, secondGap.DeterministicSignature);
        Assert.Equal(firstGap.Rules, secondGap.Rules);

        Assert.Collection(
            firstWake.Strips,
            main => Assert.Equal("main", main.BodyId),
            flap => Assert.Equal("flap", flap.BodyId));

        var gapRule = Assert.Single(firstGap.Rules);
        Assert.Equal("main", gapRule.BodyId);
        Assert.Equal("flap", gapRule.RelatedBodyId);
        Assert.True(gapRule.TargetCellSize > 0.0);
        Assert.True(gapRule.TargetCellSize < gapRule.MinimumClearance);
    }

    [Fact]
    public void Plan_allows_high_lift_gap_rules_to_target_tighter_channels_without_raw_element_tuning()
    {
        var geometry = ImportAcceptedCase("synthetic-two-element");
        var surfaces = new SectionSurfaceDiscretizer().Discretize(geometry, MeshGenerationPreset.HighLiftGapAware);
        var collars = new BoundaryLayerCollarBuilder().Build(surfaces, MeshGenerationPreset.HighLiftGapAware);
        var highLiftField = MeshSizingField.Compose(surfaces, MeshGenerationPreset.HighLiftGapAware);
        var solverField = MeshSizingField.Compose(surfaces, MeshGenerationPreset.SolverDefault);

        var highLiftRule = Assert.Single(new GapRefinementPlanner().Plan(collars, highLiftField).Rules);
        var solverRule = Assert.Single(new GapRefinementPlanner().Plan(collars, solverField).Rules);

        Assert.True(highLiftRule.TargetCellSize < solverRule.TargetCellSize);
        Assert.Equal(highLiftField.Gap.TargetCellSize, highLiftRule.TargetCellSize, 12);
        Assert.Null(highLiftField.IntentOverrides?.GapTargetCellSize);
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
}
