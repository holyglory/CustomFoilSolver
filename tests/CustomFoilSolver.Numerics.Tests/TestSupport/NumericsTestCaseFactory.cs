using System.Text.Json;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Domain;
using CustomFoilSolver.Meshing.Generation;
using CustomFoilSolver.Numerics.Mesh;

namespace CustomFoilSolver.Numerics.Tests.TestSupport;

internal static class NumericsTestCaseFactory
{
    public static SimulationCase CreateFlowManifestCase(string caseName, out ControlVolumeMesh topology)
    {
        var manifestCase = LoadFlowManifest().Cases.Single(entry => entry.Name == caseName);
        return CreateSimulationCase(
            manifestCase.GeometryCase,
            Enum.Parse<MeshGenerationPreset>(manifestCase.MeshPreset),
            Enum.Parse<WorkingMediumPreset>(manifestCase.MediumPreset),
            manifestCase.SpeedMetersPerSecond,
            manifestCase.AngleOfAttackDegrees,
            out topology);
    }

    public static SimulationCase CreateSimulationCase(
        string geometryCase,
        MeshGenerationPreset preset,
        WorkingMediumPreset mediumPreset,
        double speedMetersPerSecond,
        double angleOfAttackDegrees,
        out ControlVolumeMesh topology)
    {
        return CreateSimulationCase(
            geometryCase,
            preset,
            mediumPreset,
            speedMetersPerSecond,
            angleOfAttackDegrees,
            physicalReferenceChordOverride: null,
            meshOverrides: null,
            meshOperatingPointHint: null,
            out topology);
    }

    public static SimulationCase CreateSimulationCase(
        string geometryCase,
        MeshGenerationPreset preset,
        WorkingMediumPreset mediumPreset,
        double speedMetersPerSecond,
        double angleOfAttackDegrees,
        double? physicalReferenceChordOverride,
        out ControlVolumeMesh topology)
    {
        return CreateSimulationCase(
            geometryCase,
            preset,
            mediumPreset,
            speedMetersPerSecond,
            angleOfAttackDegrees,
            physicalReferenceChordOverride,
            meshOverrides: null,
            meshOperatingPointHint: null,
            out topology);
    }

    public static SimulationCase CreateSimulationCase(
        string geometryCase,
        MeshGenerationPreset preset,
        WorkingMediumPreset mediumPreset,
        double speedMetersPerSecond,
        double angleOfAttackDegrees,
        double? physicalReferenceChordOverride,
        MeshGenerationOverrides? meshOverrides,
        MeshOperatingPointHint? meshOperatingPointHint,
        out ControlVolumeMesh topology)
    {
        var geometry = ImportAcceptedCase(geometryCase, physicalReferenceChordOverride);
        var meshResult = new SectionMesher().Generate(new MeshGenerationRequest(geometry, preset, meshOverrides, meshOperatingPointHint));
        Assert.True(
            meshResult.Accepted && meshResult.Mesh is not null,
            $"Expected accepted mesh for geometry '{geometryCase}' with preset '{preset}', but got diagnostics: errors=[{string.Join(", ", meshResult.Diagnostics.Errors.Select(error => error.Code))}] events=[{string.Join(", ", meshResult.Diagnostics.Events.Select(evt => evt.Code))}]");

        var preflight = SimulationCase.TryCreate(
            meshResult.Mesh!,
            WorkingMediumDefinition.FromPreset(mediumPreset),
            new FreestreamDefinition(speedMetersPerSecond, angleOfAttackDegrees));

        Assert.True(preflight.Accepted);
        Assert.NotNull(preflight.Case);

        topology = ControlVolumeMesh.FromSolverMesh(preflight.Case!.Mesh);
        return preflight.Case!;
    }

    public static SimulationCase CreateMinimalWallCase(
        out ControlVolumeMesh topology,
        double targetWallYPlus = 1.0,
        double speedMetersPerSecond = 32.0,
        double angleOfAttackDegrees = 6.0)
    {
        var recipe = MeshRecipeMetadata.ForAcceptedMesh(
            MeshGenerationPreset.SolverDefault,
            new MeshWallSpacingAssumption(
                AssumptionId: "phase4-test",
                ReferenceReynoldsNumber: 1_100_000.0,
                TargetWallYPlus: targetWallYPlus,
                FirstLayerHeight: 2.5e-5,
                Notes: "Phase 4 wall-aware unit test mesh"),
            referenceChord: 1.0,
            warningsIssued: targetWallYPlus > 1.0,
            overrideSummary: "Test support mesh",
            referenceConventions: new MeshReferenceConventions(
                ReferenceArea: 1.0,
                UnitSpan: 1.0,
                ChordSource: "ExplicitPhysicalChord",
                AreaConvention: "ReferenceChordTimesUnitSpan",
                AxisConvention: "CanonicalFreestreamPositiveX"));

        var mesh = new SolverMesh(
            Cells: [new SolverCell(0, [0, 1, 2], SolverCellType.CutCell)],
            Faces:
            [
                new SolverFace(0, new SolverPoint(0.0, 0.0), new SolverPoint(1.0, 0.0), 0, null, "body-main"),
                new SolverFace(1, new SolverPoint(1.0, 0.0), new SolverPoint(0.15, 1.0), 0, null, "farfield-upper"),
                new SolverFace(2, new SolverPoint(0.15, 1.0), new SolverPoint(0.0, 0.0), 0, null, "farfield-lower"),
            ],
            Boundaries:
            [
                new SolverBoundarySegment("body-main", SolverBoundaryType.Wall, "main", [0]),
                new SolverBoundarySegment("farfield-upper", SolverBoundaryType.Farfield, null, [1]),
                new SolverBoundarySegment("farfield-lower", SolverBoundaryType.Farfield, null, [2]),
            ],
            BodyIdentities: [new SolverBodyIdentity("main", "Main element", 0)],
            Recipe: recipe);

        var preflight = SimulationCase.TryCreate(
            mesh,
            WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air),
            new FreestreamDefinition(speedMetersPerSecond, angleOfAttackDegrees));

        Assert.True(preflight.Accepted);
        Assert.NotNull(preflight.Case);

        topology = ControlVolumeMesh.FromSolverMesh(preflight.Case!.Mesh);
        return preflight.Case!;
    }

    public static SimulationCase CreateTwoBodyWallCase(
        out ControlVolumeMesh topology,
        double targetWallYPlus = 1.0,
        double speedMetersPerSecond = 32.0,
        double angleOfAttackDegrees = 6.0)
    {
        var recipe = MeshRecipeMetadata.ForAcceptedMesh(
            MeshGenerationPreset.HighLiftGapAware,
            new MeshWallSpacingAssumption(
                AssumptionId: "phase5-two-body-test",
                ReferenceReynoldsNumber: 1_100_000.0,
                TargetWallYPlus: targetWallYPlus,
                FirstLayerHeight: 2.5e-5,
                Notes: "Phase 5 two-body unit test mesh"),
            referenceChord: 1.0,
            warningsIssued: targetWallYPlus > 1.0,
            overrideSummary: "Two-body test support mesh",
            referenceConventions: new MeshReferenceConventions(
                ReferenceArea: 1.0,
                UnitSpan: 1.0,
                ChordSource: "ExplicitSectionReferenceChord",
                AreaConvention: "ReferenceChordTimesUnitSpan",
                AxisConvention: "CanonicalFreestreamPositiveX"));

        var mesh = new SolverMesh(
            Cells:
            [
                new SolverCell(0, [0, 1, 2], SolverCellType.CutCell),
                new SolverCell(1, [3, 4, 5], SolverCellType.CutCell),
            ],
            Faces:
            [
                new SolverFace(0, new SolverPoint(0.0, 0.0), new SolverPoint(1.0, 0.0), 0, null, "body-main"),
                new SolverFace(1, new SolverPoint(1.0, 0.0), new SolverPoint(0.15, 1.0), 0, null, "farfield-main-upper"),
                new SolverFace(2, new SolverPoint(0.15, 1.0), new SolverPoint(0.0, 0.0), 0, null, "farfield-main-lower"),
                new SolverFace(3, new SolverPoint(0.0, 1.5), new SolverPoint(0.8, 1.5), 1, null, "body-flap"),
                new SolverFace(4, new SolverPoint(0.8, 1.5), new SolverPoint(0.15, 2.3), 1, null, "farfield-flap-upper"),
                new SolverFace(5, new SolverPoint(0.15, 2.3), new SolverPoint(0.0, 1.5), 1, null, "farfield-flap-lower"),
            ],
            Boundaries:
            [
                new SolverBoundarySegment("body-main", SolverBoundaryType.Wall, "main", [0]),
                new SolverBoundarySegment("farfield-main-upper", SolverBoundaryType.Farfield, null, [1]),
                new SolverBoundarySegment("farfield-main-lower", SolverBoundaryType.Farfield, null, [2]),
                new SolverBoundarySegment("body-flap", SolverBoundaryType.Wall, "flap", [3]),
                new SolverBoundarySegment("farfield-flap-upper", SolverBoundaryType.Farfield, null, [4]),
                new SolverBoundarySegment("farfield-flap-lower", SolverBoundaryType.Farfield, null, [5]),
            ],
            BodyIdentities:
            [
                new SolverBodyIdentity("main", "Main element", 0),
                new SolverBodyIdentity("flap", "Flap element", 1),
            ],
            Recipe: recipe);

        var preflight = SimulationCase.TryCreate(
            mesh,
            WorkingMediumDefinition.FromPreset(WorkingMediumPreset.Air),
            new FreestreamDefinition(speedMetersPerSecond, angleOfAttackDegrees));

        Assert.True(preflight.Accepted);
        Assert.NotNull(preflight.Case);

        topology = ControlVolumeMesh.FromSolverMesh(preflight.Case!.Mesh);
        return preflight.Case!;
    }

    private static SectionGeometry ImportAcceptedCase(string caseName, double? physicalReferenceChordOverride = null)
    {
        var entry = LoadGeometryManifest().Cases.Single(candidate => candidate.Name == caseName);
        var importer = new GeometryImporter(new SeligParser());
        var physicalReferenceChord = physicalReferenceChordOverride ?? entry.PhysicalReferenceChord;
        var request = entry.Kind switch
        {
            "single-dat" => new GeometryImportRequest(
                physicalReferenceChord,
                [new GeometryElementInput(entry.SingleElementId ?? "main", ReadGeometryFixture(entry.Path), entry.SingleElementSourceName)],
                sectionName: entry.SectionName),
            "section-json" => CreateMultiElementRequest(entry),
            _ => throw new InvalidOperationException($"Unsupported fixture kind '{entry.Kind}'."),
        };

        var result = importer.Import(request);
        Assert.True(result.Accepted);
        Assert.NotNull(result.Geometry);
        return result.Geometry!;
    }

    private static GeometryImportRequest CreateMultiElementRequest(GeometryRegressionCase entry)
    {
        var fixture = JsonSerializer.Deserialize<MultiElementFixture>(ReadGeometryFixture(entry.Path), JsonOptions())
            ?? throw new InvalidOperationException($"Failed to deserialize regression fixture '{entry.Path}'.");

        return new GeometryImportRequest(
            entry.PhysicalReferenceChord,
            fixture.Elements.Select(element => new GeometryElementInput(element.ElementId, element.RawText, element.SourceName)).ToArray(),
            sectionName: fixture.SectionName);
    }

    private static FlowRegressionManifest LoadFlowManifest()
    {
        return JsonSerializer.Deserialize<FlowRegressionManifest>(ReadFlowFixture("baseline-flow-manifest.json"), JsonOptions())
            ?? throw new InvalidOperationException("Failed to load flow regression manifest.");
    }

    private static GeometryRegressionManifest LoadGeometryManifest()
    {
        return JsonSerializer.Deserialize<GeometryRegressionManifest>(
            ReadGeometryFixture(Path.Combine("Geometry", "fixture-manifest.json")),
            JsonOptions()) ?? throw new InvalidOperationException("Failed to load geometry regression manifest.");
    }

    private static JsonSerializerOptions JsonOptions()
    {
        return new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        };
    }

    private static string ReadFlowFixture(string relativePath)
    {
        return File.ReadAllText(Path.Combine(FlowFixtureRoot(), relativePath));
    }

    private static string FlowFixtureRoot()
    {
        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "Fixtures",
            "Flow"));
    }

    private static string ReadGeometryFixture(string relativePath)
    {
        return File.ReadAllText(Path.Combine(GeometryFixtureRoot(), relativePath));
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

    private sealed record FlowRegressionManifest(FlowRegressionCase[] Cases);

    private sealed record FlowRegressionCase(
        string Name,
        string GeometryCase,
        string MeshPreset,
        string MediumPreset,
        double SpeedMetersPerSecond,
        double AngleOfAttackDegrees);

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
