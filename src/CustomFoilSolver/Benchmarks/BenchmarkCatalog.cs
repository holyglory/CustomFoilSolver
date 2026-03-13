using System.Text.Json;
using System.Text.Json.Serialization;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Sizing;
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
    private readonly Lazy<IReadOnlyList<BenchmarkConvergenceEvidenceEntry>> convergenceEvidence;
    private readonly Lazy<IReadOnlyList<BenchmarkPromotionTarget>> promotionTargets;
    private readonly Lazy<IReadOnlyList<GeometryFixtureDefinition>> geometryFixtures;

    public BenchmarkCatalog()
    {
        cases = new Lazy<IReadOnlyList<BenchmarkCaseDefinition>>(LoadCasesCore);
        convergenceEvidence = new Lazy<IReadOnlyList<BenchmarkConvergenceEvidenceEntry>>(LoadConvergenceEvidenceCore);
        promotionTargets = new Lazy<IReadOnlyList<BenchmarkPromotionTarget>>(LoadPromotionTargetsCore);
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

    public BenchmarkConvergenceStudyDefinition GetConvergenceStudy(string caseId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        var benchmarkCase = GetCase(caseId);
        var familyFingerprint = CreateFamilyFingerprint(benchmarkCase);

        return new BenchmarkConvergenceStudyDefinition(
            benchmarkCase.CaseId,
            benchmarkCase,
            benchmarkCase.AnglesOfAttackDegrees.ToArray(),
            familyFingerprint,
            CreateConvergenceLevels(benchmarkCase, familyFingerprint));
    }

    public IReadOnlyList<BenchmarkPromotionTarget> LoadPromotionTargets()
    {
        return promotionTargets.Value;
    }

    public BenchmarkPromotionTarget GetPromotionTarget(BenchmarkPromotionRole role)
    {
        return LoadPromotionTargets().Single(candidate => candidate.Role == role);
    }

    public BenchmarkPromotionEligibility GetPromotionEligibility(string caseId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);

        return EvaluatePromotionEligibility(GetCase(caseId));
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
        return CreateSingleCaseRequest(
            benchmarkCase,
            angleOfAttackDegrees,
            meshPreset: null,
            meshOverrides: null,
            meshOperatingPointHint: null);
    }

    public SingleCaseSolveRequest CreateSingleCaseRequest(
        BenchmarkCaseDefinition benchmarkCase,
        double angleOfAttackDegrees,
        MeshGenerationPreset? meshPreset,
        MeshGenerationOverrides? meshOverrides,
        MeshOperatingPointHint? meshOperatingPointHint)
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
            meshPreset ?? benchmarkCase.MeshPreset,
            meshOverrides,
            meshOperatingPointHint,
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
        var benchmarkCases = manifest.Cases
            .Select(MapCaseDefinition)
            .ToArray();

        foreach (var benchmarkCase in benchmarkCases)
        {
            var eligibility = EvaluatePromotionEligibility(benchmarkCase);
            if (!eligibility.ConfigurationAccepted)
            {
                throw new InvalidOperationException(
                    $"Benchmark case '{benchmarkCase.CaseId}' is configured as {benchmarkCase.GateMode}, but {eligibility.Detail}");
            }
        }

        return benchmarkCases;
    }

    private IReadOnlyList<BenchmarkConvergenceEvidenceEntry> LoadConvergenceEvidenceCore()
    {
        var manifest = DeserializeResource<BenchmarkConvergenceEvidenceManifest>(
            $"{ValidationResourcePrefix}.benchmark-convergence-manifest.json");
        return manifest.Cases.ToArray();
    }

    private IReadOnlyList<BenchmarkPromotionTarget> LoadPromotionTargetsCore()
    {
        var manifest = DeserializeResource<BenchmarkPromotionTargetManifest>(
            $"{ValidationResourcePrefix}.benchmark-promotion-manifest.json");
        var targets = manifest.Targets.ToArray();

        foreach (var role in Enum.GetValues<BenchmarkPromotionRole>())
        {
            if (targets.Count(candidate => candidate.Role == role) != 1)
            {
                throw new InvalidOperationException(
                    $"Promotion target manifest must contain exactly one '{role}' target.");
            }
        }

        foreach (var target in targets)
        {
            var defaultCase = GetCase(target.DefaultCaseId);
            var selectedCase = GetCase(target.SelectedCaseId);
            target.ValidateSelection(
                defaultCase,
                ResolvePromotionRole(defaultCase),
                selectedCase,
                ResolvePromotionRole(selectedCase));
        }

        return targets;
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

    private static IReadOnlyList<BenchmarkConvergenceLevelDefinition> CreateConvergenceLevels(
        BenchmarkCaseDefinition benchmarkCase,
        string familyFingerprint)
    {
        return
        [
            CreateConvergenceLevel(benchmarkCase, familyFingerprint, "coarse", 0, 180, 1.40, 12.0, 18.0),
            CreateConvergenceLevel(benchmarkCase, familyFingerprint, "medium", 1, 240, 1.00, 16.0, 22.0),
            CreateConvergenceLevel(benchmarkCase, familyFingerprint, "fine", 2, 320, 0.75, 20.0, 26.0),
            CreateConvergenceLevel(benchmarkCase, familyFingerprint, "extra-fine", 3, 420, 0.55, 24.0, 30.0),
        ];
    }

    private static BenchmarkConvergenceLevelDefinition CreateConvergenceLevel(
        BenchmarkCaseDefinition benchmarkCase,
        string familyFingerprint,
        string levelId,
        int refinementRank,
        int targetSurfacePointsPerBody,
        double firstLayerHeightMultiplier,
        double wakeLengthInReferenceChords,
        double farfieldRadiusInReferenceChords)
    {
        var firstLayerHeight = BoundaryLayerDefaults.ConservativeEnvelope.FirstLayerHeight;
        var meshOverrides = new MeshGenerationOverrides(
            TargetSurfacePointsPerBody: targetSurfacePointsPerBody,
            FirstLayerHeight: firstLayerHeight * firstLayerHeightMultiplier,
            LayerGrowthFactor: null,
            WallLayerCount: null,
            WakeLengthInReferenceChords: wakeLengthInReferenceChords,
            FarfieldRadiusInReferenceChords: farfieldRadiusInReferenceChords);

        return new BenchmarkConvergenceLevelDefinition(
            levelId,
            refinementRank,
            benchmarkCase.MeshPreset,
            meshOverrides,
            familyFingerprint,
            $"Family level '{levelId}' keeps preset '{benchmarkCase.MeshPreset}' and refines through deterministic overrides.");
    }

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

    private BenchmarkPromotionRole ResolvePromotionRole(BenchmarkCaseDefinition benchmarkCase)
    {
        ArgumentNullException.ThrowIfNull(benchmarkCase);

        var fixture = geometryFixtures.Value.Single(candidate => string.Equals(candidate.Name, benchmarkCase.GeometryCase, StringComparison.Ordinal));
        return fixture.Kind switch
        {
            "single-dat" => BenchmarkPromotionRole.SingleElement,
            "section-json" => BenchmarkPromotionRole.MultiElement,
            _ => throw new InvalidOperationException($"Unsupported geometry fixture kind '{fixture.Kind}' for promotion-target role resolution."),
        };
    }

    private BenchmarkPromotionEligibility EvaluatePromotionEligibility(BenchmarkCaseDefinition benchmarkCase)
    {
        var caseFingerprint = CreateCaseFingerprint(benchmarkCase);
        var familyFingerprint = CreateFamilyFingerprint(benchmarkCase);
        var evidence = convergenceEvidence.Value
            .SingleOrDefault(candidate => string.Equals(candidate.CaseId, benchmarkCase.CaseId, StringComparison.Ordinal));

        return BenchmarkPromotionEligibility.Evaluate(
            benchmarkCase,
            caseFingerprint,
            familyFingerprint,
            evidence);
    }

    internal static string CreateCaseFingerprint(BenchmarkCaseDefinition benchmarkCase)
    {
        ArgumentNullException.ThrowIfNull(benchmarkCase);

        return string.Join(
            "|",
            "benchmark-case-v1",
            benchmarkCase.CaseId,
            benchmarkCase.GeometryCase,
            benchmarkCase.MeshPreset,
            benchmarkCase.MediumPreset,
            benchmarkCase.ModelKind,
            benchmarkCase.ReferenceDataPath,
            benchmarkCase.ReferenceSource.Kind,
            benchmarkCase.ReferenceSource.SourceId,
            benchmarkCase.ConditionMapping.SpeedPolicy,
            BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.ConditionMapping.PublishedMachNumber),
            BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.ConditionMapping.PublishedReynoldsNumber),
            BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.ConditionMapping.RuntimeReferenceChordMeters),
            string.Join(",", benchmarkCase.AnglesOfAttackDegrees.Select(BenchmarkConvergenceFingerprint.FormatDouble)),
            benchmarkCase.IterationCap.ToString(),
            benchmarkCase.GateMode.ToString(),
            benchmarkCase.GatePolicy.ReasonCode.ToString(),
            BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.Tolerances.LiftAbs),
            BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.Tolerances.DragAbs),
            BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.Tolerances.CxAbs),
            BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.Tolerances.CyAbs));
    }

    internal static string CreateFamilyFingerprint(BenchmarkCaseDefinition benchmarkCase)
    {
        ArgumentNullException.ThrowIfNull(benchmarkCase);

        return string.Join(
            "|",
            "benchmark-convergence-family-v1",
            benchmarkCase.CaseId,
            benchmarkCase.MeshPreset,
            string.Join(",", benchmarkCase.AnglesOfAttackDegrees.Select(BenchmarkConvergenceFingerprint.FormatDouble)));
    }
}
