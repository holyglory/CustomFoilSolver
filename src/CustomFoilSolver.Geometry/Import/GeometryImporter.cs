using CustomFoilSolver.Geometry.Diagnostics;
using CustomFoilSolver.Geometry.Reference;
using CustomFoilSolver.Geometry.Sections;
using CustomFoilSolver.Geometry.Selig;
using CustomFoilSolver.Geometry.Validation;

namespace CustomFoilSolver.Geometry.Import;

public sealed class GeometryImporter
{
    private static readonly CanonicalSectionFrame DefaultFrame = new(
        "Default",
        "Leading edge at X=0, chord aligned to +X, upper surface positive Y.");

    private readonly SeligParser _seligParser;
    private readonly GeometryValidator _geometryValidator;
    private readonly ReferenceGeometryFactory _referenceGeometryFactory;
    private readonly SectionCanonicalizer _sectionCanonicalizer;
    private readonly GeometryPointNormalizer _pointNormalizer;

    public GeometryImporter(
        SeligParser seligParser,
        GeometryValidator? geometryValidator = null,
        ReferenceGeometryFactory? referenceGeometryFactory = null,
        SectionCanonicalizer? sectionCanonicalizer = null,
        GeometryValidationOptions? validationOptions = null,
        GeometryPointNormalizer? pointNormalizer = null)
    {
        var resolvedValidationOptions = validationOptions ?? GeometryValidationOptions.Default;

        _seligParser = seligParser ?? throw new ArgumentNullException(nameof(seligParser));
        _geometryValidator = geometryValidator ?? new GeometryValidator(
            new SectionTopologyAnalyzer(resolvedValidationOptions),
            resolvedValidationOptions);
        _referenceGeometryFactory = referenceGeometryFactory ?? new ReferenceGeometryFactory();
        _sectionCanonicalizer = sectionCanonicalizer ?? new SectionCanonicalizer();
        _pointNormalizer = pointNormalizer ?? new GeometryPointNormalizer(resolvedValidationOptions);
    }

    public GeometryImportResult Import(GeometryImportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.InputFormat != GeometryInputFormat.Selig)
        {
            return Reject(
                new GeometryDiagnostic(
                    GeometryDiagnosticCodes.ParseUnsupportedFormat,
                    GeometryDiagnosticSeverity.Error,
                    "Only SELIG geometry input is currently supported."));
        }

        try
        {
            var parsedElements = request.Elements
                .Select((element, index) => new ParsedElement(index, element, _seligParser.Parse(element.ElementId, element.RawText, element.SourceName)))
                .ToArray();

            var normalization = _pointNormalizer.Normalize(
                request,
                parsedElements
                    .Select(element => new GeometryPointNormalizationElement(
                        element.Input.ElementId,
                        element.InputOrder,
                        element.Input.SourceName ?? element.Result.SourceName ?? element.Result.Header,
                        element.Result.Points))
                    .ToArray());

            var canonicalization = _sectionCanonicalizer.Canonicalize(
                request,
                normalization.Elements
                    .Select(element => new SectionCanonicalizerElement(
                        element.ElementId,
                        element.InputOrder,
                        element.SourceName,
                        element.Points))
                    .ToArray());
            if (!canonicalization.Succeeded)
            {
                return Reject(canonicalization.Error!);
            }

            var events = parsedElements
                .SelectMany(element => element.Result.Diagnostics.Events)
                .Concat(normalization.Events)
                .ToArray();

            var referenceMetadata = _referenceGeometryFactory.Build(request.PhysicalReferenceChord, canonicalization.Elements!);

            var geometry = new SectionGeometry(
                request.SectionName,
                DefaultFrame,
                canonicalization.Elements!,
                referenceMetadata,
                GeometryDiagnostics.Empty);

            var validationDiagnostics = _geometryValidator.Validate(geometry);
            var diagnostics = GeometryDiagnostics.Create(
                events,
                validationDiagnostics.Errors);

            if (diagnostics.HasErrors)
            {
                return new GeometryImportResult(false, null, null, diagnostics);
            }

            var acceptedGeometry = new SectionGeometry(
                geometry.SectionName,
                geometry.Frame,
                geometry.Elements,
                geometry.ReferenceMetadata,
                diagnostics);
            return new GeometryImportResult(true, acceptedGeometry, referenceMetadata, diagnostics);
        }
        catch (FormatException exception)
        {
            return Reject(new GeometryDiagnostic(
                GeometryDiagnosticCodes.ParseUnsupportedFormat,
                GeometryDiagnosticSeverity.Error,
                exception.Message));
        }
    }

    private static GeometryImportResult Reject(GeometryDiagnostic error)
    {
        return Reject([], [error]);
    }

    private static GeometryImportResult Reject(
        IReadOnlyList<GeometryDiagnostic> events,
        IReadOnlyList<GeometryDiagnostic> errors)
    {
        var diagnostics = GeometryDiagnostics.Create(events, errors);
        return new GeometryImportResult(false, null, null, diagnostics);
    }

    private sealed record ParsedElement(int InputOrder, GeometryElementInput Input, SeligParseResult Result);
}
