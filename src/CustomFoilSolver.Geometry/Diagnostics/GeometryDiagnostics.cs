namespace CustomFoilSolver.Geometry.Diagnostics;

public enum GeometryDiagnosticSeverity
{
    Info,
    Warning,
    Error,
}

public sealed record GeometryDiagnostic(
    string code,
    GeometryDiagnosticSeverity severity,
    string message,
    string? elementId = null,
    string? relatedElementId = null,
    string? sourceName = null,
    int? sourceLine = null,
    int? sourcePointIndex = null,
    double? measuredValue = null,
    double? tolerance = null)
{
    public string Code { get; } = string.IsNullOrWhiteSpace(code)
        ? throw new ArgumentException("Diagnostic code is required.", nameof(code))
        : code;

    public string Message { get; } = string.IsNullOrWhiteSpace(message)
        ? throw new ArgumentException("Diagnostic message is required.", nameof(message))
        : message;

    public string? ElementId { get; } = elementId;

    public string? RelatedElementId { get; } = relatedElementId;

    public string? SourceName { get; } = sourceName;

    public int? SourceLine { get; } = sourceLine;

    public int? SourcePointIndex { get; } = sourcePointIndex;

    public double? MeasuredValue { get; } = measuredValue;

    public double? Tolerance { get; } = tolerance;

    public GeometryDiagnosticSeverity Severity { get; } = Enum.IsDefined(severity)
        ? severity
        : throw new ArgumentOutOfRangeException(nameof(severity), "Diagnostic severity must be a known enum value.");
}

public sealed record GeometryDiagnostics
{
    public static GeometryDiagnostics Empty { get; } = new([], []);

    public static GeometryDiagnostics Create(
        IReadOnlyList<GeometryDiagnostic> events,
        IReadOnlyList<GeometryDiagnostic> errors)
    {
        return new GeometryDiagnostics(events, errors);
    }

    public GeometryDiagnostics(
        IReadOnlyList<GeometryDiagnostic> events,
        IReadOnlyList<GeometryDiagnostic> errors)
    {
        Events = events ?? throw new ArgumentNullException(nameof(events));
        Errors = errors ?? throw new ArgumentNullException(nameof(errors));
    }

    public IReadOnlyList<GeometryDiagnostic> Events { get; }

    public IReadOnlyList<GeometryDiagnostic> Errors { get; }

    public bool HasErrors => Errors.Count > 0;

    public bool HasEvents => Events.Count > 0;
}
