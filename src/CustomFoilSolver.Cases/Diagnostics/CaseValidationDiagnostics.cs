namespace CustomFoilSolver.Cases.Diagnostics;

public enum CaseDiagnosticSeverity
{
    Warning,
    Error,
}

public static class CaseDiagnosticCodes
{
    public const string MediumNameMissing = "FLOW_MEDIUM_NAME_MISSING";
    public const string MediumDensityInvalid = "FLOW_MEDIUM_DENSITY_INVALID";
    public const string MediumViscosityInvalid = "FLOW_MEDIUM_VISCOSITY_INVALID";
    public const string MediumReferenceSpeedOfSoundInvalid = "FLOW_MEDIUM_REFERENCE_SPEED_OF_SOUND_INVALID";
    public const string FreestreamSpeedInvalid = "FLOW_FREESTREAM_SPEED_INVALID";
    public const string AngleOfAttackInvalid = "FLOW_ANGLE_OF_ATTACK_INVALID";
    public const string MachLimitExceededWarning = "FLOW_MACH_LIMIT_EXCEEDED_WARNING";
    public const string WallResolutionWarning = "SOLV_WALL_RESOLUTION_WARNING";
    public const string UnsupportedFlowRegimeError = "SOLV_FLOW_REGIME_UNSUPPORTED_ERROR";
    public const string UnsupportedTransitionModelError = "SOLV_TRANSITION_MODEL_UNSUPPORTED_ERROR";
}

public sealed record CaseValidationDiagnostic(
    string Code,
    CaseDiagnosticSeverity Severity,
    string Message,
    double? MeasuredValue = null,
    double? Threshold = null)
{
    public string Code { get; } = string.IsNullOrWhiteSpace(Code)
        ? throw new ArgumentException("Diagnostic code is required.", nameof(Code))
        : Code;

    public CaseDiagnosticSeverity Severity { get; } = Enum.IsDefined(Severity)
        ? Severity
        : throw new ArgumentOutOfRangeException(nameof(Severity), "Diagnostic severity must be a known enum value.");

    public string Message { get; } = string.IsNullOrWhiteSpace(Message)
        ? throw new ArgumentException("Diagnostic message is required.", nameof(Message))
        : Message;
}

public sealed record CaseValidationDiagnostics(
    IReadOnlyList<CaseValidationDiagnostic> Warnings,
    IReadOnlyList<CaseValidationDiagnostic> Errors)
{
    public static CaseValidationDiagnostics Empty { get; } = new([], []);

    public IReadOnlyList<CaseValidationDiagnostic> Warnings { get; } = Warnings ?? throw new ArgumentNullException(nameof(Warnings));

    public IReadOnlyList<CaseValidationDiagnostic> Errors { get; } = Errors ?? throw new ArgumentNullException(nameof(Errors));

    public bool HasWarnings => Warnings.Count > 0;

    public bool HasErrors => Errors.Count > 0;
}
