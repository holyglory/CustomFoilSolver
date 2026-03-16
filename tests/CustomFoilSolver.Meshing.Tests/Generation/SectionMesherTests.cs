using System.Text.Json;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Diagnostics;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Generation;

namespace CustomFoilSolver.Meshing.Tests.Generation;

public sealed class SectionMesherTests
{
    [Fact]
    public void Generate_returns_deterministic_body_fitted_single_element_solver_mesh_with_body_and_farfield_boundaries()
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
        Assert.DoesNotContain(mesh.Cells, cell => cell.CellType == SolverCellType.CutCell);
        Assert.Contains(mesh.Cells, cell => cell.CellType == SolverCellType.BoundaryLayer);
        Assert.Contains(mesh.Cells, cell => cell.CellType == SolverCellType.Fluid);
        Assert.Contains(mesh.Boundaries, boundary => boundary.BoundaryType == SolverBoundaryType.Wall && boundary.BodyId == "main");
        Assert.Contains(mesh.Boundaries, boundary => boundary.BoundaryType == SolverBoundaryType.Farfield);
        AssertHasNoUnmatchedInteriorFaces(mesh);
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
            new MeshGenerationOverrides(FarfieldRadiusInReferenceChords: 5.0));
        var mesher = new SectionMesher();

        var result = mesher.Generate(request);

        Assert.False(result.Accepted);
        Assert.Null(result.Mesh);
        Assert.Equal(MeshGenerationPreset.SolverDefault, result.Recipe.Preset);
        Assert.Contains("FarfieldRadiusInReferenceChords=5", result.Recipe.OverrideSummary, StringComparison.Ordinal);
        Assert.Contains(result.Diagnostics.Errors, diagnostic => diagnostic.Code == MeshDiagnosticCodes.UnsafeOverrideRejected);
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

    private static void AssertHasNoUnmatchedInteriorFaces(SolverMesh mesh)
    {
        Assert.DoesNotContain(
            mesh.Faces,
            face => face.RightCellId is null && string.IsNullOrWhiteSpace(face.BoundarySegmentId));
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
}
