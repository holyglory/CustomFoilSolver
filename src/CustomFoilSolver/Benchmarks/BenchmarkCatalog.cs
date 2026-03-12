using System.Text.Json;
using System.Text.Json.Serialization;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Solvers;

namespace CustomFoilSolver.Benchmarks;

public sealed class BenchmarkCatalog
{
    private const string ValidationResourcePrefix = "Benchmarks.Fixtures.Validation";
    private const string GeometryResourcePrefix = "Benchmarks.Fixtures.Geometry";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new JsonStringEnumConverter(),
        },
    };

    private readonly Lazy<IReadOnlyList<BenchmarkCaseDefinition>> cases;
    private readonly Lazy<IReadOnlyList<GeometryFixtureDefinition>> geometryFixtures;

    public BenchmarkCatalog()
    {
        cases = new Lazy<IReadOnlyList<BenchmarkCaseDefinition>>(LoadCasesCore);
        geometryFixtures = new Lazy<IReadOnlyList<GeometryFixtureDefinition>>(LoadGeometryFixturesCore);
    }

    public IReadOnlyList<BenchmarkCaseDefinition> LoadCases()
    {
        return cases.Value;
    }

    public BenchmarkCaseDefinition GetCase(string caseId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        return LoadCases().Single(candidate => string.Equals(candidate.CaseId, caseId, StringComparison.Ordinal));
    }

    public BenchmarkReferenceData LoadReferenceData(BenchmarkCaseDefinition benchmarkCase)
    {
        ArgumentNullException.ThrowIfNull(benchmarkCase);

        var referenceData = DeserializeResource<BenchmarkReferenceData>(
            $"{ValidationResourcePrefix}.{NormalizeResourcePath(benchmarkCase.ReferenceDataPath)}");
        if (!string.Equals(referenceData.CaseId, benchmarkCase.CaseId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Benchmark reference data case id '{referenceData.CaseId}' does not match benchmark case '{benchmarkCase.CaseId}'.");
        }

        if (referenceData.SelectedSourceKind != benchmarkCase.ReferenceSource.Kind)
        {
            throw new InvalidOperationException(
                $"Benchmark reference source kind '{referenceData.SelectedSourceKind}' does not match case source kind '{benchmarkCase.ReferenceSource.Kind}'.");
        }

        if (referenceData.GateMode != benchmarkCase.GateMode)
        {
            throw new InvalidOperationException(
                $"Benchmark reference gate mode '{referenceData.GateMode}' does not match case gate mode '{benchmarkCase.GateMode}'.");
        }

        return referenceData;
    }

    public SingleCaseSolveRequest CreateSingleCaseRequest(BenchmarkCaseDefinition benchmarkCase, double angleOfAttackDegrees)
    {
        ArgumentNullException.ThrowIfNull(benchmarkCase);
        if (!double.IsFinite(angleOfAttackDegrees))
        {
            throw new ArgumentOutOfRangeException(nameof(angleOfAttackDegrees), "Benchmark angle of attack must be finite.");
        }

        if (!benchmarkCase.AnglesOfAttackDegrees.Contains(angleOfAttackDegrees))
        {
            throw new ArgumentException(
                $"Angle of attack {angleOfAttackDegrees} is not declared for benchmark case '{benchmarkCase.CaseId}'.",
                nameof(angleOfAttackDegrees));
        }

        var geometryRequest = CreateGeometryRequest(benchmarkCase);
        var medium = WorkingMediumDefinition.FromPreset(benchmarkCase.MediumPreset);
        var resolvedConditions = benchmarkCase.ConditionMapping.Resolve(medium);

        return new SingleCaseSolveRequest(
            geometryRequest,
            benchmarkCase.MeshPreset,
            MeshOverrides: null,
            MeshOperatingPointHint: null,
            medium,
            new FreestreamDefinition(resolvedConditions.SpeedMetersPerSecond, angleOfAttackDegrees),
            benchmarkCase.ModelKind,
            Initialization: null,
            new TurbulentFlowSolverOptions(
                IterationCount: benchmarkCase.IterationCap,
                RelaxationFactor: null,
                WarmStartIterations: 3));
    }

    private IReadOnlyList<BenchmarkCaseDefinition> LoadCasesCore()
    {
        var manifest = DeserializeResource<CatalogManifest>($"{ValidationResourcePrefix}.benchmark-manifest.json");
        return manifest.Cases
            .Select(MapCaseDefinition)
            .ToArray();
    }

    private IReadOnlyList<GeometryFixtureDefinition> LoadGeometryFixturesCore()
    {
        var manifest = DeserializeResource<GeometryFixtureManifest>($"{GeometryResourcePrefix}.fixture-manifest.json");
        return manifest.Cases.ToArray();
    }

    private GeometryImportRequest CreateGeometryRequest(BenchmarkCaseDefinition benchmarkCase)
    {
        var fixture = geometryFixtures.Value.Single(candidate => string.Equals(candidate.Name, benchmarkCase.GeometryCase, StringComparison.Ordinal));
        var physicalReferenceChord = benchmarkCase.ConditionMapping.RuntimeReferenceChordMeters;

        return fixture.Kind switch
        {
            "single-dat" => new GeometryImportRequest(
                physicalReferenceChord,
                [
                    new GeometryElementInput(
                        fixture.SingleElementId ?? "main",
                        ReadTextResource($"{GeometryResourcePrefix}.{NormalizeGeometryFixturePath(fixture.Path)}"),
                        fixture.SingleElementSourceName)
                ],
                sectionName: fixture.SectionName),
            "section-json" => CreateMultiElementRequest(fixture, physicalReferenceChord),
            _ => throw new InvalidOperationException($"Unsupported benchmark geometry fixture kind '{fixture.Kind}'."),
        };
    }

    private GeometryImportRequest CreateMultiElementRequest(GeometryFixtureDefinition fixture, double physicalReferenceChord)
    {
        var multiElementFixture = DeserializeResource<MultiElementFixture>(
            $"{GeometryResourcePrefix}.{NormalizeGeometryFixturePath(fixture.Path)}");

        return new GeometryImportRequest(
            physicalReferenceChord,
            multiElementFixture.Elements
                .Select(element => new GeometryElementInput(element.ElementId, element.RawText, element.SourceName))
                .ToArray(),
            sectionName: multiElementFixture.SectionName);
    }

    private static T DeserializeResource<T>(string resourceSuffix)
    {
        var json = ReadTextResource(resourceSuffix);
        return JsonSerializer.Deserialize<T>(json, SerializerOptions)
            ?? throw new InvalidOperationException($"Failed to deserialize embedded benchmark resource '{resourceSuffix}'.");
    }

    private static string ReadTextResource(string resourceSuffix)
    {
        using var reader = new StreamReader(OpenResource(resourceSuffix));
        return reader.ReadToEnd();
    }

    private static Stream OpenResource(string resourceSuffix)
    {
        var assembly = typeof(BenchmarkCatalog).Assembly;
        var resourceName = assembly
            .GetManifestResourceNames()
            .SingleOrDefault(name => name.EndsWith(resourceSuffix, StringComparison.Ordinal));

        return resourceName is null
            ? throw new InvalidOperationException($"Embedded benchmark resource '{resourceSuffix}' was not found in assembly '{assembly.GetName().Name}'.")
            : assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Embedded benchmark resource '{resourceName}' could not be opened.");
    }

    private static string NormalizeResourcePath(string relativePath)
    {
        return relativePath
            .Replace(Path.DirectorySeparatorChar, '.')
            .Replace(Path.AltDirectorySeparatorChar, '.');
    }

    private static string NormalizeGeometryFixturePath(string relativePath)
    {
        const string geometryPrefix = "Geometry/";
        var normalized = relativePath.StartsWith(geometryPrefix, StringComparison.Ordinal)
            ? relativePath[geometryPrefix.Length..]
            : relativePath;

        return NormalizeResourcePath(normalized);
    }

    private sealed record GeometryFixtureManifest(IReadOnlyList<GeometryFixtureDefinition> Cases);

    private sealed record CatalogManifest(IReadOnlyList<CatalogCaseDefinition> Cases);

    private sealed record CatalogCaseDefinition(
        string CaseId,
        string DisplayName,
        string GeometryCase,
        MeshGenerationPreset MeshPreset,
        WorkingMediumPreset MediumPreset,
        TurbulenceModelKind ModelKind,
        string ReferenceDataPath,
        CatalogBenchmarkSource ReferenceSource,
        BenchmarkConditionMapping ConditionMapping,
        IReadOnlyList<double> AnglesOfAttackDegrees,
        int IterationCap,
        BenchmarkGateMode GateMode,
        BenchmarkGateReasonCode GateReasonCode,
        string GateReason,
        BenchmarkMetricTolerances Tolerances);

    private sealed record CatalogBenchmarkSource(
        BenchmarkSourceKind Kind,
        string SourceId,
        string Citation,
        string SourceUrl,
        string Notes);

    private sealed record GeometryFixtureDefinition(
        string Name,
        string Kind,
        string Path,
        string SectionName,
        double PhysicalReferenceChord,
        string? SingleElementId,
        string? SingleElementSourceName);

    private sealed record MultiElementFixture(string SectionName, double PhysicalReferenceChord, IReadOnlyList<MultiElementFixtureElement> Elements);

    private sealed record MultiElementFixtureElement(string ElementId, string SourceName, string RawText);

    private static BenchmarkCaseDefinition MapCaseDefinition(CatalogCaseDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return new BenchmarkCaseDefinition(
            definition.CaseId,
            definition.DisplayName,
            definition.GeometryCase,
            definition.MeshPreset,
            definition.MediumPreset,
            definition.ModelKind,
            definition.ReferenceDataPath,
            new BenchmarkSource(
                definition.ReferenceSource.Kind,
                definition.ReferenceSource.SourceId,
                definition.ReferenceSource.Citation,
                definition.ReferenceSource.SourceUrl,
                definition.ReferenceSource.Notes),
            definition.ConditionMapping,
            definition.AnglesOfAttackDegrees,
            definition.IterationCap,
            new BenchmarkGatePolicy(
                definition.GateMode,
                definition.GateReasonCode,
                definition.GateReason),
            definition.Tolerances);
    }
}
