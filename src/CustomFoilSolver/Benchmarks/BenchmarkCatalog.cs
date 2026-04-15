using System.Text.Json;
using System.Text.Json.Serialization;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Contracts;
using CustomFoilSolver.Geometry.Import;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Meshing.Sizing;
using CustomFoilSolver.Numerics.Solvers;
using CustomFoilSolver.Numerics.Turbulence;

namespace CustomFoilSolver.Benchmarks;

public sealed class BenchmarkCatalog
{
    private const string ValidationResourcePrefix = "Benchmarks.Fixtures.Validation";
    private const string GeometryResourcePrefix = "Benchmarks.Fixtures.Geometry";
    private const int ConvergenceMediumSurfacePointsPerBody = 240;
    private const double ConvergenceMediumWakeLengthInReferenceChords = 16.0;
    private const double ConvergenceMediumFarfieldRadiusInReferenceChords = 22.0;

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

    public IReadOnlyList<BenchmarkCaseDefinition> LoadBlockingSuiteCases()
    {
        return LoadPromotionTargets()
            .OrderBy(candidate => candidate.Role)
            .Select(candidate => GetCase(candidate.SelectedCaseId))
            .Where(candidate => candidate.IsBlockingGate)
            .ToArray();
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

        var geometryRequest = CreateGeometryRequestCore(benchmarkCase);
        var resolvedRuntimeState = benchmarkCase.ConditionMapping.ResolveRuntimeState(
            WorkingMediumDefinition.FromPreset(benchmarkCase.MediumPreset));
        var medium = resolvedRuntimeState.Medium;
        var resolvedConditions = resolvedRuntimeState.Conditions;
        var effectiveMeshOverrides = MergeMeshOverrides(benchmarkCase.CandidateTuning.MeshOverrides, meshOverrides);
        var effectiveOperatingPointHint = meshOperatingPointHint ?? benchmarkCase.CandidateTuning.MeshOperatingPointHint;

        return new SingleCaseSolveRequest(
            geometryRequest,
            meshPreset ?? benchmarkCase.MeshPreset,
            effectiveMeshOverrides,
            effectiveOperatingPointHint,
            medium,
            new FreestreamDefinition(resolvedConditions.SpeedMetersPerSecond, angleOfAttackDegrees),
            benchmarkCase.ModelKind,
            Initialization: null,
            benchmarkCase.CandidateTuning.Solver.CreateOptions(benchmarkCase.IterationCap));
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

    public GeometryImportRequest CreateGeometryRequest(BenchmarkCaseDefinition benchmarkCase)
    {
        ArgumentNullException.ThrowIfNull(benchmarkCase);
        return CreateGeometryRequestCore(benchmarkCase);
    }

    private GeometryImportRequest CreateGeometryRequestCore(BenchmarkCaseDefinition benchmarkCase)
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
        var resourceNames = assembly.GetManifestResourceNames();
        var resourceName = resourceNames
            .SingleOrDefault(name => name.EndsWith(resourceSuffix, StringComparison.Ordinal));

        if (resourceName is null && resourceSuffix.Contains('-', StringComparison.Ordinal))
        {
            // External fixture paths can contain hyphenated folder names while MSBuild may normalize
            // those intermediate segments to underscores in the manifest resource name.
            var alternateSuffix = resourceSuffix.Replace('-', '_');
            resourceName = resourceNames
                .SingleOrDefault(name => name.EndsWith(alternateSuffix, StringComparison.Ordinal));
        }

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
        BenchmarkCandidateTuning? CandidateTuning,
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
            CreateConvergenceLevel(benchmarkCase, familyFingerprint, "coarse", 0, 0.92, 1.12, 0.92, 0.94),
            CreateConvergenceLevel(benchmarkCase, familyFingerprint, "medium", 1, 1.00, 1.00, 1.00, 1.00),
            CreateConvergenceLevel(benchmarkCase, familyFingerprint, "fine", 2, 1.10, 0.88, 1.08, 1.10),
            CreateConvergenceLevel(benchmarkCase, familyFingerprint, "extra-fine", 3, 1.18, 0.78, 1.16, 1.18),
        ];
    }

    private static BenchmarkConvergenceLevelDefinition CreateConvergenceLevel(
        BenchmarkCaseDefinition benchmarkCase,
        string familyFingerprint,
        string levelId,
        int refinementRank,
        double targetSurfacePointScale,
        double firstLayerHeightMultiplier,
        double wakeLengthMultiplier,
        double farfieldRadiusMultiplier)
    {
        var meshOverrides = ScaleConvergenceMeshOverrides(
            benchmarkCase,
            targetSurfacePointScale,
            firstLayerHeightMultiplier,
            wakeLengthMultiplier,
            farfieldRadiusMultiplier);

        return new BenchmarkConvergenceLevelDefinition(
            levelId,
            refinementRank,
            benchmarkCase.MeshPreset,
            meshOverrides,
            benchmarkCase.CandidateTuning.MeshOperatingPointHint,
            benchmarkCase.CandidateTuning.Solver,
            familyFingerprint,
            $"Family level '{levelId}' keeps preset '{benchmarkCase.MeshPreset}' and deterministic candidate tuning while refining through deterministic overrides.");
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
            definition.CandidateTuning,
            new BenchmarkGatePolicy(
                definition.GateMode,
                definition.GateReasonCode,
                definition.GateReason),
            definition.Tolerances);
    }

    private static MeshGenerationOverrides? MergeMeshOverrides(
        MeshGenerationOverrides? baseline,
        MeshGenerationOverrides? overrides)
    {
        if (baseline is null)
        {
            return overrides;
        }

        if (overrides is null)
        {
            return baseline;
        }

        return new MeshGenerationOverrides(
            TargetSurfacePointsPerBody: overrides.TargetSurfacePointsPerBody ?? baseline.TargetSurfacePointsPerBody,
            MaximumBackgroundIntervalsPerAxis: overrides.MaximumBackgroundIntervalsPerAxis ?? baseline.MaximumBackgroundIntervalsPerAxis,
            TopologyKind: overrides.TopologyKind ?? baseline.TopologyKind,
            FirstLayerHeight: overrides.FirstLayerHeight ?? baseline.FirstLayerHeight,
            LayerGrowthFactor: overrides.LayerGrowthFactor ?? baseline.LayerGrowthFactor,
            WallLayerCount: overrides.WallLayerCount ?? baseline.WallLayerCount,
            WakeLengthInReferenceChords: overrides.WakeLengthInReferenceChords ?? baseline.WakeLengthInReferenceChords,
            WakeHalfWidthInReferenceChords: overrides.WakeHalfWidthInReferenceChords ?? baseline.WakeHalfWidthInReferenceChords,
            WakeTargetCellSizeInReferenceChords: overrides.WakeTargetCellSizeInReferenceChords ?? baseline.WakeTargetCellSizeInReferenceChords,
            FarfieldRadiusInReferenceChords: overrides.FarfieldRadiusInReferenceChords ?? baseline.FarfieldRadiusInReferenceChords,
            NearBodyRefinementBandThicknessInReferenceChords: overrides.NearBodyRefinementBandThicknessInReferenceChords ?? baseline.NearBodyRefinementBandThicknessInReferenceChords,
            NearBodyTargetCellSizeInReferenceChords: overrides.NearBodyTargetCellSizeInReferenceChords ?? baseline.NearBodyTargetCellSizeInReferenceChords,
            LeadingEdgeRefinementRadiusInReferenceChords: overrides.LeadingEdgeRefinementRadiusInReferenceChords ?? baseline.LeadingEdgeRefinementRadiusInReferenceChords,
            TrailingEdgeRefinementRadiusInReferenceChords: overrides.TrailingEdgeRefinementRadiusInReferenceChords ?? baseline.TrailingEdgeRefinementRadiusInReferenceChords);
    }

    private static MeshGenerationOverrides ScaleConvergenceMeshOverrides(
        BenchmarkCaseDefinition benchmarkCase,
        double targetSurfacePointScale,
        double firstLayerHeightMultiplier,
        double wakeLengthMultiplier,
        double farfieldRadiusMultiplier)
    {
        var baseline = benchmarkCase.CandidateTuning.MeshOverrides;
        var targetSurfacePoints = baseline?.TargetSurfacePointsPerBody ?? ConvergenceMediumSurfacePointsPerBody;
        var firstLayerHeight = baseline?.FirstLayerHeight ?? BoundaryLayerDefaults.ConservativeEnvelope.FirstLayerHeight;
        var wakeLength = baseline?.WakeLengthInReferenceChords ?? ConvergenceMediumWakeLengthInReferenceChords;
        var farfieldRadius = baseline?.FarfieldRadiusInReferenceChords ?? ConvergenceMediumFarfieldRadiusInReferenceChords;

        return new MeshGenerationOverrides(
            TargetSurfacePointsPerBody: ScalePositiveInt(targetSurfacePoints, targetSurfacePointScale),
            FirstLayerHeight: ScalePositiveDouble(firstLayerHeight, firstLayerHeightMultiplier),
            LayerGrowthFactor: baseline?.LayerGrowthFactor,
            WallLayerCount: baseline?.WallLayerCount,
            WakeLengthInReferenceChords: ScalePositiveDouble(wakeLength, wakeLengthMultiplier),
            FarfieldRadiusInReferenceChords: ScalePositiveDouble(farfieldRadius, farfieldRadiusMultiplier));
    }

    private static int ScalePositiveInt(int baseline, double multiplier)
    {
        return Math.Max(1, (int)Math.Round(baseline * multiplier, MidpointRounding.AwayFromZero));
    }

    private static double ScalePositiveDouble(double baseline, double multiplier)
    {
        return baseline * multiplier;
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

        var usesExtendedConditionFingerprint =
            benchmarkCase.ConditionMapping.StaticPressurePascal is not null
            || benchmarkCase.ConditionMapping.StaticTemperatureKelvin is not null
            || benchmarkCase.ConditionMapping.DensityKilogramsPerCubicMeter is not null
            || benchmarkCase.ConditionMapping.DynamicViscosityPascalSeconds is not null
            || benchmarkCase.ConditionMapping.SpeedOfSoundMetersPerSecond is not null
            || benchmarkCase.ConditionMapping.RuntimeMediumProvenance is not null;

        var parts = new List<string>
        {
            usesExtendedConditionFingerprint ? "benchmark-case-v3" : "benchmark-case-v2",
            benchmarkCase.CaseId,
            benchmarkCase.GeometryCase,
            benchmarkCase.MeshPreset.ToString(),
            benchmarkCase.MediumPreset.ToString(),
            benchmarkCase.ModelKind.ToString(),
            benchmarkCase.ReferenceDataPath,
            benchmarkCase.ReferenceSource.Kind.ToString(),
            benchmarkCase.ReferenceSource.SourceId,
            benchmarkCase.ConditionMapping.SpeedPolicy.ToString(),
            BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.ConditionMapping.PublishedMachNumber),
            BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.ConditionMapping.PublishedReynoldsNumber),
            BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.ConditionMapping.RuntimeReferenceChordMeters),
        };

        if (usesExtendedConditionFingerprint)
        {
            parts.Add(FormatNullableDouble(benchmarkCase.ConditionMapping.StaticPressurePascal));
            parts.Add(FormatNullableDouble(benchmarkCase.ConditionMapping.StaticTemperatureKelvin));
            parts.Add(FormatNullableDouble(benchmarkCase.ConditionMapping.DensityKilogramsPerCubicMeter));
            parts.Add(FormatNullableDouble(benchmarkCase.ConditionMapping.DynamicViscosityPascalSeconds));
            parts.Add(FormatNullableDouble(benchmarkCase.ConditionMapping.SpeedOfSoundMetersPerSecond));
            parts.Add(benchmarkCase.ConditionMapping.RuntimeMediumProvenance ?? "null");
        }

        parts.Add(string.Join(",", benchmarkCase.AnglesOfAttackDegrees.Select(BenchmarkConvergenceFingerprint.FormatDouble)));
        parts.Add(benchmarkCase.IterationCap.ToString());
        parts.Add(CreateCandidateTuningFingerprint(benchmarkCase));
        parts.Add(benchmarkCase.GateMode.ToString());
        parts.Add(benchmarkCase.GatePolicy.ReasonCode.ToString());
        parts.Add(BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.Tolerances.LiftAbs));
        parts.Add(BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.Tolerances.DragAbs));
        parts.Add(BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.Tolerances.CxAbs));
        parts.Add(BenchmarkConvergenceFingerprint.FormatDouble(benchmarkCase.Tolerances.CyAbs));

        return string.Join("|", parts);
    }

    internal static string CreateFamilyFingerprint(BenchmarkCaseDefinition benchmarkCase)
    {
        ArgumentNullException.ThrowIfNull(benchmarkCase);

        return string.Join(
            "|",
            "benchmark-convergence-family-v2",
            benchmarkCase.CaseId,
            benchmarkCase.MeshPreset,
            CreateCandidateTuningFingerprint(benchmarkCase),
            string.Join(",", benchmarkCase.AnglesOfAttackDegrees.Select(BenchmarkConvergenceFingerprint.FormatDouble)));
    }

    private static string CreateCandidateTuningFingerprint(BenchmarkCaseDefinition benchmarkCase)
    {
        var tuning = benchmarkCase.CandidateTuning;
        var meshOverrides = tuning.MeshOverrides;
        var operatingPointHint = tuning.MeshOperatingPointHint;
        var solverTuning = tuning.Solver;
        var effectiveRelaxationFactor = solverTuning.RelaxationFactor ?? ResolveDefaultRelaxationFactor(benchmarkCase.ModelKind);
        var effectiveTerminationCriteria = solverTuning.TerminationCriteria ?? TurbulentTerminationCriteria.Default;

        return string.Join(
            "|",
            FormatNullableInt(meshOverrides?.TargetSurfacePointsPerBody),
            FormatNullableDouble(meshOverrides?.FirstLayerHeight),
            FormatNullableDouble(meshOverrides?.LayerGrowthFactor),
            FormatNullableInt(meshOverrides?.WallLayerCount),
            FormatNullableDouble(meshOverrides?.WakeLengthInReferenceChords),
            FormatNullableDouble(meshOverrides?.FarfieldRadiusInReferenceChords),
            FormatNullableDouble(operatingPointHint?.ReferenceReynoldsNumber),
            FormatNullableDouble(operatingPointHint?.TargetWallYPlus),
            BenchmarkConvergenceFingerprint.FormatDouble(effectiveRelaxationFactor),
            solverTuning.WarmStartIterations.ToString(),
            effectiveTerminationCriteria.MinimumIterationsBeforeConvergence.ToString(),
            effectiveTerminationCriteria.MinimumIterationsBeforeStall.ToString(),
            effectiveTerminationCriteria.ResidualWindow.ToString(),
            effectiveTerminationCriteria.ForceWindow.ToString(),
            BenchmarkConvergenceFingerprint.FormatDouble(effectiveTerminationCriteria.ConvergedResidualRatioThreshold),
            BenchmarkConvergenceFingerprint.FormatDouble(effectiveTerminationCriteria.StallResidualRatioThreshold),
            BenchmarkConvergenceFingerprint.FormatDouble(effectiveTerminationCriteria.DivergedResidualRatioThreshold),
            BenchmarkConvergenceFingerprint.FormatDouble(effectiveTerminationCriteria.ConvergedForceDeltaThreshold),
            FormatNullableDouble(effectiveTerminationCriteria.ConvergedL2MassResidualThreshold));
    }

    private static string FormatNullableDouble(double? value)
    {
        return value is null
            ? "null"
            : BenchmarkConvergenceFingerprint.FormatDouble(value.Value);
    }

    private static string FormatNullableInt(int? value)
    {
        return value?.ToString() ?? "null";
    }

    private static double ResolveDefaultRelaxationFactor(TurbulenceModelKind modelKind)
    {
        return modelKind switch
        {
            TurbulenceModelKind.StandardKOmega => new StandardKOmegaModel().DefaultRelaxationFactor,
            TurbulenceModelKind.SstKOmega => new SstKOmegaModel().DefaultRelaxationFactor,
            _ => throw new NotSupportedException($"Turbulence model '{modelKind}' is not supported for benchmark candidate fingerprinting."),
        };
    }
}
