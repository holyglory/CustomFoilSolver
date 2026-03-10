using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Sections;

namespace CustomFoilSolver.Geometry.Validation;

public sealed class GeometryValidator
{
    private readonly SectionTopologyAnalyzer _topologyAnalyzer;
    private readonly GeometryValidationOptions _options;

    public GeometryValidator(SectionTopologyAnalyzer topologyAnalyzer, GeometryValidationOptions options)
    {
        _topologyAnalyzer = topologyAnalyzer ?? throw new ArgumentNullException(nameof(topologyAnalyzer));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public GeometryDiagnostics Validate(SectionGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);

        if (geometry.ReferenceMetadata is null)
        {
            return GeometryDiagnostics.Create([], [
                new GeometryDiagnostic(
                    GeometryDiagnosticCodes.ReferenceChordMissing,
                    GeometryDiagnosticSeverity.Error,
                    "Reference metadata is required before geometry can be validated.")
            ]);
        }

        return _topologyAnalyzer.Analyze(geometry);
    }
}
