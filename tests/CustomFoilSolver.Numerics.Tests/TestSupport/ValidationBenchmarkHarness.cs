using System.Text.Json;
using System.Text.Json.Serialization;
using CustomFoilSolver.Benchmarks;
using CustomFoilSolver.Cases.Contracts;
using CustomFoilSolver.Meshing.Contracts;
using CustomFoilSolver.Numerics.Results;
using CustomFoilSolver.Numerics.Solvers;

namespace CustomFoilSolver.Numerics.Tests.TestSupport;

internal enum BenchmarkSourceKind
{
    WindTunnel,
    XFoil,
}

internal enum BenchmarkSpeedPolicy
{
    MatchMach,
    MatchReynolds,
    ExplicitSpeed,
}

internal enum ValidationComparisonStatus
{
    Passed,
    RuntimeStatusProblem,
    ToleranceExceeded,
}

internal enum ValidationBenchmarkGateMode
{
    Blocking,
    ReportOnly,
}

internal enum ValidationBenchmarkGateReasonCode
{
    BlockingCriteriaSatisfied,
    AwaitingPaired,
    AwaitingConvergenceEvidence,
    AwaitingSolverFidelity,
    PublicReferenceDrift,
}

internal sealed record ValidationBenchmarkSource(
    BenchmarkSourceKind Kind,
    string SourceId,
    string Citation,
    string SourceUrl,
    string Notes)
{
    public string SourceId { get; } = string.IsNullOrWhiteSpace(SourceId)
        ? throw new ArgumentException("Source id is required.", nameof(SourceId))
        : SourceId;

    public string Citation { get; } = string.IsNullOrWhiteSpace(Citation)
        ? throw new ArgumentException("Citation is required.", nameof(Citation))
        : Citation;

    public string SourceUrl { get; } = string.IsNullOrWhiteSpace(SourceUrl)
        ? throw new ArgumentException("Source URL is required.", nameof(SourceUrl))
        : SourceUrl;

    public string Notes { get; } = string.IsNullOrWhiteSpace(Notes)
        ? throw new ArgumentException("Source notes are required.", nameof(Notes))
        : Notes;
}

internal sealed record ValidationBenchmarkConditionMapping(
    double PublishedMachNumber,
    double PublishedReynoldsNumber,
    double RuntimeReferenceChordMeters,
    BenchmarkSpeedPolicy SpeedPolicy,
    double? ExplicitSpeedMetersPerSecond,
    string MeshPresetRationale,
    string Notes,
    double? StaticPressurePascal = null,
    double? StaticTemperatureKelvin = null,
    double? DensityKilogramsPerCubicMeter = null,
    double? DynamicViscosityPascalSeconds = null,
    double? SpeedOfSoundMetersPerSecond = null,
    string? RuntimeMediumProvenance = null)
{
    public double PublishedMachNumber { get; } = PublishedMachNumber > 0.0 && double.IsFinite(PublishedMachNumber)
        ? PublishedMachNumber
        : throw new ArgumentOutOfRangeException(nameof(PublishedMachNumber), "Published Mach number must be finite and positive.");

    public double PublishedReynoldsNumber { get; } = PublishedReynoldsNumber > 0.0 && double.IsFinite(PublishedReynoldsNumber)
        ? PublishedReynoldsNumber
        : throw new ArgumentOutOfRangeException(nameof(PublishedReynoldsNumber), "Published Reynolds number must be finite and positive.");

    public double RuntimeReferenceChordMeters { get; } = RuntimeReferenceChordMeters > 0.0 && double.IsFinite(RuntimeReferenceChordMeters)
        ? RuntimeReferenceChordMeters
        : throw new ArgumentOutOfRangeException(nameof(RuntimeReferenceChordMeters), "Runtime reference chord must be finite and positive.");

    public double? ExplicitSpeedMetersPerSecond { get; } = ExplicitSpeedMetersPerSecond is null || (ExplicitSpeedMetersPerSecond.Value > 0.0 && double.IsFinite(ExplicitSpeedMetersPerSecond.Value))
        ? ExplicitSpeedMetersPerSecond
        : throw new ArgumentOutOfRangeException(nameof(ExplicitSpeedMetersPerSecond), "Explicit speed must be finite and positive when present.");

    public string MeshPresetRationale { get; } = string.IsNullOrWhiteSpace(MeshPresetRationale)
        ? throw new ArgumentException("Mesh preset rationale is required.", nameof(MeshPresetRationale))
        : MeshPresetRationale;

    public string Notes { get; } = string.IsNullOrWhiteSpace(Notes)
        ? throw new ArgumentException("Condition mapping notes are required.", nameof(Notes))
        : Notes;

    public double? StaticPressurePascal { get; } = StaticPressurePascal;

    public double? StaticTemperatureKelvin { get; } = StaticTemperatureKelvin;

    public double? DensityKilogramsPerCubicMeter { get; } = DensityKilogramsPerCubicMeter;

    public double? DynamicViscosityPascalSeconds { get; } = DynamicViscosityPascalSeconds;

    public double? SpeedOfSoundMetersPerSecond { get; } = SpeedOfSoundMetersPerSecond;

    public string? RuntimeMediumProvenance { get; } = RuntimeMediumProvenance;

    public ValidationBenchmarkResolvedConditions Resolve(WorkingMediumDefinition medium)
    {
        ArgumentNullException.ThrowIfNull(medium);

        var speed = SpeedPolicy switch
        {
            BenchmarkSpeedPolicy.MatchMach => PublishedMachNumber * medium.ReferenceSpeedOfSoundMetersPerSecond,
            BenchmarkSpeedPolicy.MatchReynolds => PublishedReynoldsNumber
                * medium.DynamicViscosityPascalSeconds
                / (medium.DensityKilogramsPerCubicMeter * RuntimeReferenceChordMeters),
            BenchmarkSpeedPolicy.ExplicitSpeed => ExplicitSpeedMetersPerSecond
                ?? throw new InvalidOperationException("Explicit speed policy requires an explicit speed."),
            _ => throw new NotSupportedException($"Unsupported speed policy '{SpeedPolicy}'."),
        };

        var achievedMach = speed / medium.ReferenceSpeedOfSoundMetersPerSecond;
        var achievedReynolds = medium.DensityKilogramsPerCubicMeter
            * speed
            * RuntimeReferenceChordMeters
            / medium.DynamicViscosityPascalSeconds;

        return new ValidationBenchmarkResolvedConditions(
            speed,
            achievedMach,
            achievedReynolds,
            RuntimeReferenceChordMeters,
            PublishedMachNumber,
            PublishedReynoldsNumber,
            DensityKilogramsPerCubicMeter ?? medium.DensityKilogramsPerCubicMeter,
            DynamicViscosityPascalSeconds ?? medium.DynamicViscosityPascalSeconds,
            SpeedOfSoundMetersPerSecond ?? medium.ReferenceSpeedOfSoundMetersPerSecond,
            StaticPressurePascal,
            StaticTemperatureKelvin,
            RuntimeMediumProvenance ?? medium.PropertyProvenance,
            SpeedPolicy);
    }
}

internal sealed record ValidationBenchmarkResolvedConditions(
    double SpeedMetersPerSecond,
    double AchievedMachNumber,
    double AchievedReynoldsNumber,
    double ReferenceChordMeters,
    double PublishedMachNumber,
    double PublishedReynoldsNumber,
    double DensityKilogramsPerCubicMeter,
    double DynamicViscosityPascalSeconds,
    double SpeedOfSoundMetersPerSecond,
    double? StaticPressurePascal,
    double? StaticTemperatureKelvin,
    string MediumPropertyProvenance,
    BenchmarkSpeedPolicy SpeedPolicy);

internal sealed record ValidationBenchmarkTolerances(
    double LiftAbs,
    double DragAbs,
    double CxAbs,
    double CyAbs)
{
    public double LiftAbs { get; } = LiftAbs >= 0.0 && double.IsFinite(LiftAbs)
        ? LiftAbs
        : throw new ArgumentOutOfRangeException(nameof(LiftAbs), "Lift tolerance must be finite and zero or greater.");

    public double DragAbs { get; } = DragAbs >= 0.0 && double.IsFinite(DragAbs)
        ? DragAbs
        : throw new ArgumentOutOfRangeException(nameof(DragAbs), "Drag tolerance must be finite and zero or greater.");

    public double CxAbs { get; } = CxAbs >= 0.0 && double.IsFinite(CxAbs)
        ? CxAbs
        : throw new ArgumentOutOfRangeException(nameof(CxAbs), "Cx tolerance must be finite and zero or greater.");

    public double CyAbs { get; } = CyAbs >= 0.0 && double.IsFinite(CyAbs)
        ? CyAbs
        : throw new ArgumentOutOfRangeException(nameof(CyAbs), "Cy tolerance must be finite and zero or greater.");
}

internal sealed record ValidationBenchmarkCaseDefinition(
    string CaseId,
    string DisplayName,
    string GeometryCase,
    MeshGenerationPreset MeshPreset,
    WorkingMediumPreset MediumPreset,
    TurbulenceModelKind ModelKind,
    string ReferenceDataPath,
    ValidationBenchmarkSource ReferenceSource,
    ValidationBenchmarkConditionMapping ConditionMapping,
    IReadOnlyList<double> AnglesOfAttackDegrees,
    int IterationCap,
    BenchmarkCandidateTuning? CandidateTuning,
    ValidationBenchmarkGateMode GateMode,
    ValidationBenchmarkGateReasonCode GateReasonCode,
    string GateReason,
    ValidationBenchmarkTolerances Tolerances)
{
    public string CaseId { get; } = string.IsNullOrWhiteSpace(CaseId)
        ? throw new ArgumentException("Case id is required.", nameof(CaseId))
        : CaseId;

    public string DisplayName { get; } = string.IsNullOrWhiteSpace(DisplayName)
        ? throw new ArgumentException("Display name is required.", nameof(DisplayName))
        : DisplayName;

    public string GeometryCase { get; } = string.IsNullOrWhiteSpace(GeometryCase)
        ? throw new ArgumentException("Geometry case is required.", nameof(GeometryCase))
        : GeometryCase;

    public string ReferenceDataPath { get; } = string.IsNullOrWhiteSpace(ReferenceDataPath)
        ? throw new ArgumentException("Reference data path is required.", nameof(ReferenceDataPath))
        : ReferenceDataPath;

    public IReadOnlyList<double> AnglesOfAttackDegrees { get; } = AnglesOfAttackDegrees ?? throw new ArgumentNullException(nameof(AnglesOfAttackDegrees));

    public int IterationCap { get; } = IterationCap > 0
        ? IterationCap
        : throw new ArgumentOutOfRangeException(nameof(IterationCap), "Iteration cap must be positive.");

    public BenchmarkCandidateTuning CandidateTuning { get; } = CandidateTuning ?? BenchmarkCandidateTuning.Default;

    public bool IsBlockingGate => GateMode == ValidationBenchmarkGateMode.Blocking;

    public bool IsReportOnly => GateMode == ValidationBenchmarkGateMode.ReportOnly;

    public ValidationBenchmarkGateReasonCode GateReasonCode { get; } = Enum.IsDefined(GateReasonCode)
        ? GateReasonCode
        : throw new ArgumentOutOfRangeException(nameof(GateReasonCode), "Gate reason code must be a known enum value.");

    public string GateReason { get; } = string.IsNullOrWhiteSpace(GateReason)
        ? throw new ArgumentException("Gate reason is required.", nameof(GateReason))
        : GateReason;
}

internal sealed record ValidationBenchmarkManifest(IReadOnlyList<ValidationBenchmarkCaseDefinition> Cases)
{
    public IReadOnlyList<ValidationBenchmarkCaseDefinition> Cases { get; } = Cases ?? throw new ArgumentNullException(nameof(Cases));
}

internal sealed record ValidationReferencePoint(
    double AngleOfAttackDegrees,
    SolveTerminalStatus ExpectedRuntimeStatus,
    double Lift,
    double Drag,
    double Cx,
    double Cy,
    string Notes,
    ValidationReferenceSource SourceReference);

internal sealed record ValidationReferenceSource(
    string SourceId,
    string Citation,
    string SourceUrl,
    string ExtractedFrom,
    string ExtractionMethod,
    string Notes)
{
    public string SourceId { get; } = string.IsNullOrWhiteSpace(SourceId)
        ? throw new ArgumentException("Reference source id is required.", nameof(SourceId))
        : SourceId;

    public string Citation { get; } = string.IsNullOrWhiteSpace(Citation)
        ? throw new ArgumentException("Reference citation is required.", nameof(Citation))
        : Citation;

    public string SourceUrl { get; } = string.IsNullOrWhiteSpace(SourceUrl)
        ? throw new ArgumentException("Reference source URL is required.", nameof(SourceUrl))
        : SourceUrl;

    public string ExtractedFrom { get; } = string.IsNullOrWhiteSpace(ExtractedFrom)
        ? throw new ArgumentException("Reference extraction origin is required.", nameof(ExtractedFrom))
        : ExtractedFrom;

    public string ExtractionMethod { get; } = string.IsNullOrWhiteSpace(ExtractionMethod)
        ? throw new ArgumentException("Reference extraction method is required.", nameof(ExtractionMethod))
        : ExtractionMethod;

    public string Notes { get; } = string.IsNullOrWhiteSpace(Notes)
        ? throw new ArgumentException("Reference extraction notes are required.", nameof(Notes))
        : Notes;
}

internal sealed record ValidationReferenceData(
    string CaseId,
    BenchmarkSourceKind SelectedSourceKind,
    ValidationBenchmarkGateMode GateMode,
    IReadOnlyList<ValidationReferencePoint> Points)
{
    public string CaseId { get; } = string.IsNullOrWhiteSpace(CaseId)
        ? throw new ArgumentException("Case id is required.", nameof(CaseId))
        : CaseId;

    public IReadOnlyList<ValidationReferencePoint> Points { get; } = Points ?? throw new ArgumentNullException(nameof(Points));
}

internal sealed record ValidationPointMetrics(
    double LiftAbsError,
    double DragAbsError,
    double CxAbsError,
    double CyAbsError);

internal sealed record ValidationToleranceMargin(
    double AllowedAbs,
    double ActualAbsError,
    double RemainingAbs,
    bool Exceeded);

internal sealed record ValidationPointToleranceMargins(
    ValidationToleranceMargin Lift,
    ValidationToleranceMargin Drag,
    ValidationToleranceMargin Cx,
    ValidationToleranceMargin Cy);

internal sealed record ValidationBenchmarkPointResult(
    double AngleOfAttackDegrees,
    ValidationReferencePoint Reference,
    ValidationBenchmarkResolvedConditions Conditions,
    SingleRunOutcome Outcome,
    SingleRunResult? ComparisonOutputs,
    ValidationPointMetrics? Metrics,
    ValidationBenchmarkTolerances Tolerances,
    ValidationPointToleranceMargins? ToleranceMargins,
    ValidationComparisonStatus Status,
    string StatusDetail);

internal sealed record ValidationBenchmarkCaseResult(
    ValidationBenchmarkCaseDefinition BenchmarkCase,
    ValidationReferenceData ReferenceData,
    IReadOnlyList<ValidationBenchmarkPointResult> Points)
{
    public bool Passed => Points.All(point => point.Status == ValidationComparisonStatus.Passed);
}

internal sealed class ValidationBenchmarkHarness
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new JsonStringEnumConverter(),
        },
    };

    private readonly TurbulentFlowSolver solver;

    public ValidationBenchmarkHarness(TurbulentFlowSolver? solver = null)
    {
        this.solver = solver ?? new TurbulentFlowSolver();
    }

    public static ValidationBenchmarkManifest LoadManifest()
    {
        var manifest = JsonSerializer.Deserialize<ValidationBenchmarkManifest>(
            File.ReadAllText(Path.Combine(ValidationFixtureRoot(), "benchmark-manifest.json")),
            SerializerOptions);

        return manifest ?? throw new InvalidOperationException("Failed to deserialize the validation benchmark manifest.");
    }

    public static ValidationReferenceData LoadReferenceData(ValidationBenchmarkCaseDefinition benchmarkCase)
    {
        ArgumentNullException.ThrowIfNull(benchmarkCase);

        var referenceData = JsonSerializer.Deserialize<ValidationReferenceData>(
            File.ReadAllText(Path.Combine(ValidationFixtureRoot(), benchmarkCase.ReferenceDataPath)),
            SerializerOptions);

        return referenceData ?? throw new InvalidOperationException($"Failed to deserialize reference data for '{benchmarkCase.CaseId}'.");
    }

    public ValidationBenchmarkCaseResult RunCase(ValidationBenchmarkCaseDefinition benchmarkCase)
    {
        ArgumentNullException.ThrowIfNull(benchmarkCase);

        var referenceData = LoadReferenceData(benchmarkCase);
        if (!string.Equals(referenceData.CaseId, benchmarkCase.CaseId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Reference data case id '{referenceData.CaseId}' does not match benchmark case '{benchmarkCase.CaseId}'.");
        }

        if (referenceData.SelectedSourceKind != benchmarkCase.ReferenceSource.Kind)
        {
            throw new InvalidOperationException(
                $"Reference data source kind '{referenceData.SelectedSourceKind}' does not match benchmark case '{benchmarkCase.ReferenceSource.Kind}'.");
        }

        if (referenceData.GateMode != benchmarkCase.GateMode)
        {
            throw new InvalidOperationException(
                $"Reference data gate mode '{referenceData.GateMode}' does not match benchmark case '{benchmarkCase.GateMode}'.");
        }

        var medium = WorkingMediumDefinition.FromPreset(benchmarkCase.MediumPreset);
        var resolvedConditions = benchmarkCase.ConditionMapping.Resolve(medium);
        var referenceByAngle = referenceData.Points.ToDictionary(point => point.AngleOfAttackDegrees);
        var points = new List<ValidationBenchmarkPointResult>(benchmarkCase.AnglesOfAttackDegrees.Count);
        var solverOptions = benchmarkCase.CandidateTuning.Solver.CreateOptions(benchmarkCase.IterationCap);

        foreach (var angle in benchmarkCase.AnglesOfAttackDegrees)
        {
            var simulationCase = NumericsTestCaseFactory.CreateSimulationCase(
                benchmarkCase.GeometryCase,
                benchmarkCase.MeshPreset,
                benchmarkCase.MediumPreset,
                resolvedConditions.SpeedMetersPerSecond,
                angle,
                physicalReferenceChordOverride: null,
                meshOverrides: benchmarkCase.CandidateTuning.MeshOverrides,
                meshOperatingPointHint: benchmarkCase.CandidateTuning.MeshOperatingPointHint,
                out var topology);
            var request = TurbulentRunRequest.Create(simulationCase, benchmarkCase.ModelKind);
            var solveState = solver.Run(
                request,
                topology,
                solverOptions);
            var outcome = solver.CreateSingleRunOutcome(solveState);
            var comparisonOutputs = outcome.Outputs;
            if (comparisonOutputs is null)
            {
                comparisonOutputs = solver.CreateSingleRunResult(solveState);
            }

            var reference = referenceByAngle[angle];
            points.Add(CreatePointResult(reference, outcome, comparisonOutputs, resolvedConditions, benchmarkCase.Tolerances));
        }

        return new ValidationBenchmarkCaseResult(benchmarkCase, referenceData, points);
    }

    private static ValidationBenchmarkPointResult CreatePointResult(
        ValidationReferencePoint reference,
        SingleRunOutcome outcome,
        SingleRunResult? comparisonOutputs,
        ValidationBenchmarkResolvedConditions conditions,
        ValidationBenchmarkTolerances tolerances)
    {
        if (outcome.Status != reference.ExpectedRuntimeStatus)
        {
            return new ValidationBenchmarkPointResult(
                reference.AngleOfAttackDegrees,
                reference,
                conditions,
                outcome,
                comparisonOutputs,
                Metrics: null,
                tolerances,
                ToleranceMargins: null,
                ValidationComparisonStatus.RuntimeStatusProblem,
                $"Runtime terminated as {outcome.Status} but the benchmark expects {reference.ExpectedRuntimeStatus}.");
        }

        if (comparisonOutputs is null)
        {
            return new ValidationBenchmarkPointResult(
                reference.AngleOfAttackDegrees,
                reference,
                conditions,
                outcome,
                comparisonOutputs,
                Metrics: null,
                tolerances,
                ToleranceMargins: null,
                ValidationComparisonStatus.RuntimeStatusProblem,
                "Runtime status matched the benchmark expectation, but no finite comparison outputs were available.");
        }

        var comparableOutputs = ValidationBenchmarkComparableOutputs.From(comparisonOutputs);
        var metrics = new ValidationPointMetrics(
            Math.Abs(comparableOutputs.LiftCoefficient - reference.Lift),
            Math.Abs(comparableOutputs.DragCoefficient - reference.Drag),
            Math.Abs(comparableOutputs.Cx - reference.Cx),
            Math.Abs(comparableOutputs.Cy - reference.Cy));
        var toleranceMargins = CreateToleranceMargins(metrics, tolerances);
        var exceedsTolerance =
            toleranceMargins.Lift.Exceeded
            || toleranceMargins.Drag.Exceeded
            || toleranceMargins.Cx.Exceeded
            || toleranceMargins.Cy.Exceeded;

        return new ValidationBenchmarkPointResult(
            reference.AngleOfAttackDegrees,
            reference,
            conditions,
            outcome,
            comparisonOutputs,
            metrics,
            tolerances,
            toleranceMargins,
            exceedsTolerance ? ValidationComparisonStatus.ToleranceExceeded : ValidationComparisonStatus.Passed,
            exceedsTolerance
                ? $"Benchmark drift exceeded tolerance at alpha={reference.AngleOfAttackDegrees}."
                : "Runtime status matched the benchmark expectation and outputs stayed within the declared tolerances.");
    }

    private static ValidationPointToleranceMargins CreateToleranceMargins(
        ValidationPointMetrics metrics,
        ValidationBenchmarkTolerances tolerances)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(tolerances);

        return new ValidationPointToleranceMargins(
            CreateToleranceMargin(tolerances.LiftAbs, metrics.LiftAbsError),
            CreateToleranceMargin(tolerances.DragAbs, metrics.DragAbsError),
            CreateToleranceMargin(tolerances.CxAbs, metrics.CxAbsError),
            CreateToleranceMargin(tolerances.CyAbs, metrics.CyAbsError));
    }

    private static ValidationToleranceMargin CreateToleranceMargin(double allowedAbs, double actualAbsError)
    {
        return new ValidationToleranceMargin(
            allowedAbs,
            actualAbsError,
            allowedAbs - actualAbsError,
            actualAbsError > allowedAbs);
    }

    private readonly record struct ValidationBenchmarkComparableOutputs(
        double LiftCoefficient,
        double DragCoefficient,
        double Cx,
        double Cy)
    {
        public static ValidationBenchmarkComparableOutputs From(SingleRunResult outputs)
        {
            ArgumentNullException.ThrowIfNull(outputs);

            return new ValidationBenchmarkComparableOutputs(
                outputs.Cy,
                outputs.Cx,
                outputs.Cx,
                outputs.Cy);
        }
    }

    private static string ValidationFixtureRoot()
    {
        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "Fixtures",
            "Validation"));
    }
}
