using System.Text.Json;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Diagnostics;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Generation;

namespace CustomFoilSolver.Meshing.Tests.Regression;

public sealed class MeshRegressionTests
{
    [Theory]
    [MemberData(nameof(GetCases))]
    public void MeshRegression_matches_semantic_reference_cases(MeshRegressionCase @case)
    {
        var mesher = new SectionMesher();
        var result = mesher.Generate(new MeshGenerationRequest(@case.Section, @case.Preset, @case.Overrides));

        Assert.True(
            @case.Expected.Accepted == result.Accepted,
            $"Acceptance mismatch for '{@case.Name}'. {FormatDiagnostics(result)}");
        Assert.Equal(@case.Expected.WarningsIssued, result.Recipe.WarningsIssued);
        Assert.Equal(@case.Expected.Preset, result.Recipe.Preset.ToString());
        Assert.Equal(@case.Expected.ReferenceChord, result.Recipe.ReferenceChord, precision: 12);
        Assert.Equal(@case.Expected.OverrideSummary, result.Recipe.OverrideSummary);
        Assert.Equal(@case.Expected.WallSpacingAssumptionId, result.Recipe.WallSpacing.AssumptionId);
        Assert.Equal(@case.Expected.WallSpacingFirstLayerHeight, result.Recipe.WallSpacing.FirstLayerHeight, precision: 12);
        Assert.Equal(@case.Expected.BodyIds, result.Mesh?.BodyIdentities.Select(body => body.BodyId).ToArray() ?? []);
        Assert.Equal(@case.Expected.WakeRegionCount, result.Recipe.Refinement.WakeRegions.Count);
        Assert.Equal(@case.Expected.GapRegionCount, result.Recipe.Refinement.GapRegions.Count);
        Assert.Equal(@case.Expected.RequiredGapPairs, result.Recipe.Refinement.GapRegions.Select(region => $"{region.BodyId}->{region.RelatedBodyId}").ToArray());

        AssertCodesPresent(@case.Expected.RequiredEventCodes, result.Diagnostics.Events.Select(diagnostic => diagnostic.Code));
        AssertCodesPresent(@case.Expected.RequiredErrorCodes, result.Diagnostics.Errors.Select(diagnostic => diagnostic.Code));
        AssertCodesAbsent(@case.Expected.ForbiddenEventCodes, result.Diagnostics.Events.Select(diagnostic => diagnostic.Code));
        AssertCodesAbsent(@case.Expected.ForbiddenErrorCodes, result.Diagnostics.Errors.Select(diagnostic => diagnostic.Code));

        if (!result.Accepted)
        {
            Assert.Null(result.Mesh);
            return;
        }

        Assert.NotNull(result.Mesh);
        Assert.True(
            result.Mesh!.Cells.Count >= @case.Expected.CellCountBand.Min
            && result.Mesh.Cells.Count <= @case.Expected.CellCountBand.Max,
            $"Cell count mismatch for '{@case.Name}'. Expected [{@case.Expected.CellCountBand.Min}, {@case.Expected.CellCountBand.Max}] but got {result.Mesh.Cells.Count}.");

        var cutCellCount = result.Mesh.Cells.Count(cell => cell.CellType == SolverCellType.CutCell);
        Assert.True(
            cutCellCount >= @case.Expected.CutCellCountBand.Min
            && cutCellCount <= @case.Expected.CutCellCountBand.Max,
            $"Cut-cell count mismatch for '{@case.Name}'. Expected [{@case.Expected.CutCellCountBand.Min}, {@case.Expected.CutCellCountBand.Max}] but got {cutCellCount}.");

        var wallBoundaryCount = result.Mesh.Boundaries.Count(boundary => boundary.BoundaryType == SolverBoundaryType.Wall);
        Assert.True(
            wallBoundaryCount == @case.Expected.WallBoundaryCount,
            $"Wall-boundary count mismatch for '{@case.Name}'. Expected {@case.Expected.WallBoundaryCount} but got {wallBoundaryCount}.");

        var farfieldBoundaryCount = result.Mesh.Boundaries.Count(boundary => boundary.BoundaryType == SolverBoundaryType.Farfield);
        Assert.True(
            farfieldBoundaryCount == @case.Expected.FarfieldBoundaryCount,
            $"Farfield-boundary count mismatch for '{@case.Name}'. Expected {@case.Expected.FarfieldBoundaryCount} but got {farfieldBoundaryCount}.");

        foreach (var expectedWarning in @case.Expected.RequiredGapWarnings)
        {
            var warning = result.Diagnostics.Events.SingleOrDefault(diagnostic =>
                diagnostic.Code == MeshDiagnosticCodes.GapLayerRelaxed
                && diagnostic.ElementId == expectedWarning.ElementId
                && diagnostic.RelatedElementId == expectedWarning.RelatedElementId);

            Assert.NotNull(warning);
            Assert.NotNull(warning!.MeasuredValue);
            Assert.NotNull(warning.Threshold);
            Assert.True(warning.MeasuredValue > 0.0);
            Assert.True(warning.Threshold > 0.0);
            Assert.True(warning.MeasuredValue < warning.Threshold);
        }
    }

    public static IEnumerable<object[]> GetCases()
    {
        return LoadManifest().Cases.Select(entry => new object[]
        {
            CreateRegressionCase(entry),
        });
    }

    private static MeshRegressionCase CreateRegressionCase(MeshFixtureManifestEntry entry)
    {
        var fixture = LoadMeshingFixture(entry.FixturePath);
        var scenario = fixture.Scenarios.Single(candidate => string.Equals(candidate.Name, entry.Scenario, StringComparison.Ordinal));

        return new MeshRegressionCase(
            entry.Name,
            ImportAcceptedGeometry(fixture.GeometryCase),
            scenario.Preset.ToPreset(),
            scenario.Overrides?.ToOverrides(),
            scenario.Expected);
    }

    private static SectionGeometry ImportAcceptedGeometry(string caseName)
    {
        var entry = LoadGeometryManifest().Cases.Single(candidate => candidate.Name == caseName);
        var importer = new GeometryImporter(new SeligParser());
        var request = entry.Kind switch
        {
            "single-dat" => new GeometryImportRequest(
                entry.PhysicalReferenceChord,
                [new GeometryElementInput(entry.SingleElementId ?? "main", ReadGeometryFixture(entry.Path), entry.SingleElementSourceName)],
                sectionName: entry.SectionName),
            "section-json" => CreateMultiElementRequest(entry),
            _ => throw new InvalidOperationException($"Unsupported fixture kind '{entry.Kind}'."),
        };

        var result = importer.Import(request);
        Assert.True(result.Accepted);
        return result.Geometry!;
    }

    private static GeometryImportRequest CreateMultiElementRequest(GeometryRegressionCase entry)
    {
        var fixture = JsonSerializer.Deserialize<MultiElementFixture>(ReadGeometryFixture(entry.Path), JsonOptions())
            ?? throw new InvalidOperationException($"Failed to deserialize geometry fixture '{entry.Path}'.");

        return new GeometryImportRequest(
            fixture.PhysicalReferenceChord,
            fixture.Elements.Select(element => new GeometryElementInput(element.ElementId, element.RawText, element.SourceName)).ToArray(),
            sectionName: fixture.SectionName);
    }

    private static MeshFixtureManifest LoadManifest()
    {
        return JsonSerializer.Deserialize<MeshFixtureManifest>(
            ReadMeshingFixture("mesh-fixture-manifest.json"),
            JsonOptions()) ?? throw new InvalidOperationException("Failed to load meshing regression manifest.");
    }

    private static MeshingFixture LoadMeshingFixture(string relativePath)
    {
        return JsonSerializer.Deserialize<MeshingFixture>(
            ReadMeshingFixture(relativePath),
            JsonOptions()) ?? throw new InvalidOperationException($"Failed to load meshing fixture '{relativePath}'.");
    }

    private static GeometryRegressionManifest LoadGeometryManifest()
    {
        return JsonSerializer.Deserialize<GeometryRegressionManifest>(
            ReadGeometryFixture(Path.Combine("Geometry", "fixture-manifest.json")),
            JsonOptions()) ?? throw new InvalidOperationException("Failed to load geometry regression manifest.");
    }

    private static string ReadMeshingFixture(string relativePath)
    {
        return File.ReadAllText(Path.Combine(MeshingFixtureRoot(), relativePath));
    }

    private static string ReadGeometryFixture(string relativePath)
    {
        return File.ReadAllText(Path.Combine(GeometryFixtureRoot(), relativePath));
    }

    private static string MeshingFixtureRoot()
    {
        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "Fixtures",
            "Meshing"));
    }

    private static string GeometryFixtureRoot()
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

    private static JsonSerializerOptions JsonOptions()
    {
        return new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        };
    }

    private static void AssertCodesPresent(IEnumerable<string> expectedCodes, IEnumerable<string> actualCodes)
    {
        var actual = actualCodes.ToArray();
        foreach (var expectedCode in expectedCodes)
        {
            Assert.Contains(expectedCode, actual);
        }
    }

    private static void AssertCodesAbsent(IEnumerable<string> expectedCodes, IEnumerable<string> actualCodes)
    {
        var actual = actualCodes.ToArray();
        foreach (var expectedCode in expectedCodes)
        {
            Assert.DoesNotContain(expectedCode, actual);
        }
    }

    private static string FormatDiagnostics(MeshGenerationResult result)
    {
        var eventCodes = result.Diagnostics.Events.Select(diagnostic => diagnostic.Code).ToArray();
        var errorCodes = result.Diagnostics.Errors.Select(diagnostic => diagnostic.Code).ToArray();
        var metrics = result.Diagnostics.Events
            .Where(diagnostic => diagnostic.MeasuredValue is not null)
            .Select(diagnostic => $"{diagnostic.Code}={diagnostic.MeasuredValue:G6}")
            .ToArray();

        return $"Events=[{string.Join(", ", eventCodes)}] Errors=[{string.Join(", ", errorCodes)}] Metrics=[{string.Join(", ", metrics)}]";
    }

    public sealed record MeshRegressionCase(
        string Name,
        SectionGeometry Section,
        MeshGenerationPreset Preset,
        MeshGenerationOverrides? Overrides,
        MeshRegressionExpectation Expected);

    public sealed record MeshFixtureManifest(MeshFixtureManifestEntry[] Cases);

    public sealed record MeshFixtureManifestEntry(string Name, string FixturePath, string Scenario);

    public sealed record MeshingFixture(string GeometryCase, MeshingFixtureScenario[] Scenarios);

    public sealed record MeshingFixtureScenario(
        string Name,
        PresetValue Preset,
        MeshOverridesValue? Overrides,
        MeshRegressionExpectation Expected);

    public sealed record MeshRegressionExpectation(
        bool Accepted,
        bool WarningsIssued,
        string Preset,
        double ReferenceChord,
        string OverrideSummary,
        string WallSpacingAssumptionId,
        double WallSpacingFirstLayerHeight,
        string[] BodyIds,
        int WakeRegionCount,
        int GapRegionCount,
        string[] RequiredGapPairs,
        string[] RequiredEventCodes,
        string[] ForbiddenEventCodes,
        string[] RequiredErrorCodes,
        string[] ForbiddenErrorCodes,
        CountBand CellCountBand,
        CountBand CutCellCountBand,
        int WallBoundaryCount,
        int FarfieldBoundaryCount,
        GapWarningExpectation[] RequiredGapWarnings);

    public sealed record GapWarningExpectation(string ElementId, string RelatedElementId);

    public sealed record CountBand(int Min, int Max);

    public sealed record PresetValue(string Value)
    {
        public MeshGenerationPreset ToPreset()
        {
            return Enum.Parse<MeshGenerationPreset>(Value, ignoreCase: false);
        }
    }

    public sealed record MeshOverridesValue(
        int? TargetSurfacePointsPerBody,
        int? MaximumBackgroundIntervalsPerAxis,
        double? FirstLayerHeight,
        double? LayerGrowthFactor,
        int? WallLayerCount,
        double? WakeLengthInReferenceChords,
        double? WakeHalfWidthInReferenceChords,
        double? WakeTargetCellSizeInReferenceChords,
        double? FarfieldRadiusInReferenceChords,
        double? NearBodyRefinementBandThicknessInReferenceChords,
        double? NearBodyTargetCellSizeInReferenceChords,
        double? LeadingEdgeRefinementRadiusInReferenceChords,
        double? TrailingEdgeRefinementRadiusInReferenceChords)
    {
        public MeshGenerationOverrides ToOverrides()
        {
            return new MeshGenerationOverrides(
                TargetSurfacePointsPerBody: TargetSurfacePointsPerBody,
                MaximumBackgroundIntervalsPerAxis: MaximumBackgroundIntervalsPerAxis,
                FirstLayerHeight: FirstLayerHeight,
                LayerGrowthFactor: LayerGrowthFactor,
                WallLayerCount: WallLayerCount,
                WakeLengthInReferenceChords: WakeLengthInReferenceChords,
                WakeHalfWidthInReferenceChords: WakeHalfWidthInReferenceChords,
                WakeTargetCellSizeInReferenceChords: WakeTargetCellSizeInReferenceChords,
                FarfieldRadiusInReferenceChords: FarfieldRadiusInReferenceChords,
                NearBodyRefinementBandThicknessInReferenceChords: NearBodyRefinementBandThicknessInReferenceChords,
                NearBodyTargetCellSizeInReferenceChords: NearBodyTargetCellSizeInReferenceChords,
                LeadingEdgeRefinementRadiusInReferenceChords: LeadingEdgeRefinementRadiusInReferenceChords,
                TrailingEdgeRefinementRadiusInReferenceChords: TrailingEdgeRefinementRadiusInReferenceChords);
        }
    }

    private sealed record GeometryRegressionManifest(GeometryRegressionCase[] Cases);

    private sealed record GeometryRegressionCase(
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
