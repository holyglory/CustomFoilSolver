namespace CustomFoilSolver.Geometry.Diagnostics;

public enum GeometryDiagnosticSeverity
{
    Info,
    Warning,
    Error,
}

public sealed record GeometryDiagnostic(
    string Code,
    GeometryDiagnosticSeverity Severity,
    string Message,
    string? ElementId = null,
    int? SourceLine = null,
    int? SourcePointIndex = null,
    double? MeasuredValue = null,
    double? Tolerance = null)
{
    public string Code { get; } = string.IsNullOrWhiteSpace(Code)
        ? throw new ArgumentException("Diagnostic code is required.", nameof(Code))
        : Code;

    public string Message { get; } = string.IsNullOrWhiteSpace(Message)
        ? throw new ArgumentException("Diagnostic message is required.", nameof(Message))
        : Message;
}

public sealed record GeometryDiagnostics
{
    public static GeometryDiagnostics Empty { get; } = new([], []);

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
}
