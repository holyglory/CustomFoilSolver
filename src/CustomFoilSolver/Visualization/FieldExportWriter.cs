using CustomFoilSolver.Contracts;
using CustomFoilSolver.Numerics.Export;

namespace CustomFoilSolver.Visualization;

public sealed class FieldExportWriter
{
    public FieldExportArtifacts Write(
        FieldExportSnapshot snapshot,
        string outputRoot,
        string exportId)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(exportId);

        var safeExportId = SanitizePathSegment(exportId);
        var outputDirectory = Path.Combine(outputRoot, safeExportId);
        Directory.CreateDirectory(outputDirectory);

        var vtkPath = Path.Combine(outputDirectory, $"{safeExportId}.vtk");
        var cellCsvPath = Path.Combine(outputDirectory, $"{safeExportId}-cells.csv");
        var surfaceCsvPath = Path.Combine(outputDirectory, $"{safeExportId}-surfaces.csv");

        new VtkFieldExportWriter().Write(snapshot, vtkPath);
        new CsvFieldExportWriter().Write(snapshot, cellCsvPath, surfaceCsvPath);

        return new FieldExportArtifacts(
            outputDirectory,
            vtkPath,
            cellCsvPath,
            surfaceCsvPath);
    }

    private static string SanitizePathSegment(string value)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var sanitized = new string(value
            .Select(character => invalidCharacters.Contains(character) ? '-' : character)
            .ToArray())
            .Trim();

        return string.IsNullOrWhiteSpace(sanitized)
            ? "field-export"
            : sanitized;
    }
}
