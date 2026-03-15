using System.Globalization;
using System.Text;
using CustomFoilSolver.Numerics.Export;

namespace CustomFoilSolver.Visualization;

public sealed class CsvFieldExportWriter
{
    public void Write(FieldExportSnapshot snapshot, string cellPath, string surfacePath)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentException.ThrowIfNullOrWhiteSpace(cellPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(surfacePath);

        File.WriteAllText(cellPath, BuildCellCsv(snapshot));
        File.WriteAllText(surfacePath, BuildSurfaceCsv(snapshot));
    }

    private static string BuildCellCsv(FieldExportSnapshot snapshot)
    {
        var builder = new StringBuilder();
        builder.AppendLine("cellIndex,originalCellId,centerX,centerY,area,velocityX,velocityY,speedMagnitude,pressure,turbulentKineticEnergy,turbulenceIntensityPercent,specificDissipationRate,vertices");

        foreach (var cell in snapshot.Cells)
        {
            var vertices = string.Join(
                "|",
                cell.Vertices.Select(vertex => string.Create(
                    CultureInfo.InvariantCulture,
                    $"{vertex.X:R}:{vertex.Y:R}")));
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{cell.CellIndex},{cell.OriginalCellId},{cell.CenterX:R},{cell.CenterY:R},{cell.Area:R},{cell.VelocityX:R},{cell.VelocityY:R},{cell.SpeedMagnitude:R},{cell.Pressure:R},{cell.TurbulentKineticEnergy:R},{cell.TurbulenceIntensityPercent:R},{cell.SpecificDissipationRate:R},\"{vertices}\""));
        }

        return builder.ToString();
    }

    private static string BuildSurfaceCsv(FieldExportSnapshot snapshot)
    {
        var builder = new StringBuilder();
        builder.AppendLine("bodyId,displayName,inputOrder,sampleIndex,x,y,cp,approximateWallShearStressMagnitudePascal");

        foreach (var surface in snapshot.Surfaces)
        {
            for (var sampleIndex = 0; sampleIndex < surface.Samples.Count; sampleIndex++)
            {
                var sample = surface.Samples[sampleIndex];
                builder.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"\"{surface.BodyId}\",\"{surface.DisplayName}\",{surface.InputOrder},{sampleIndex},{sample.X:R},{sample.Y:R},{sample.Cp:R},{sample.ApproximateWallShearStressMagnitudePascal:R}"));
            }
        }

        return builder.ToString();
    }
}
