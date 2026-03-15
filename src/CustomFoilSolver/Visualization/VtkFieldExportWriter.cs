using System.Globalization;
using System.Text;
using CustomFoilSolver.Numerics.Export;

namespace CustomFoilSolver.Visualization;

public sealed class VtkFieldExportWriter
{
    public void Write(FieldExportSnapshot snapshot, string path)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var builder = new StringBuilder();
        builder.AppendLine("# vtk DataFile Version 3.0");
        builder.AppendLine("CustomFoilSolver Field Export");
        builder.AppendLine("ASCII");
        builder.AppendLine("DATASET POLYDATA");

        var pointCount = snapshot.Cells.Sum(cell => cell.Vertices.Count);
        builder.AppendLine(FormattableString.Invariant($"POINTS {pointCount} double"));
        foreach (var cell in snapshot.Cells)
        {
            foreach (var vertex in cell.Vertices)
            {
                builder.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{vertex.X:R} {vertex.Y:R} 0"));
            }
        }

        var polygonSize = snapshot.Cells.Sum(cell => cell.Vertices.Count + 1);
        builder.AppendLine(FormattableString.Invariant($"POLYGONS {snapshot.Cells.Count} {polygonSize}"));
        var pointOffset = 0;
        foreach (var cell in snapshot.Cells)
        {
            builder.Append(cell.Vertices.Count.ToString(CultureInfo.InvariantCulture));
            for (var index = 0; index < cell.Vertices.Count; index++)
            {
                builder.Append(' ');
                builder.Append((pointOffset + index).ToString(CultureInfo.InvariantCulture));
            }

            builder.AppendLine();
            pointOffset += cell.Vertices.Count;
        }

        builder.AppendLine(FormattableString.Invariant($"CELL_DATA {snapshot.Cells.Count}"));
        WriteScalar(builder, "originalCellId", snapshot.Cells.Select(cell => (double)cell.OriginalCellId));
        WriteScalar(builder, "centerX", snapshot.Cells.Select(cell => cell.CenterX));
        WriteScalar(builder, "centerY", snapshot.Cells.Select(cell => cell.CenterY));
        WriteScalar(builder, "area", snapshot.Cells.Select(cell => cell.Area));
        WriteVector(builder, "velocity", snapshot.Cells.Select(cell => (cell.VelocityX, cell.VelocityY)));
        WriteScalar(builder, "speedMagnitude", snapshot.Cells.Select(cell => cell.SpeedMagnitude));
        WriteScalar(builder, "pressure", snapshot.Cells.Select(cell => cell.Pressure));
        WriteScalar(builder, "turbulentKineticEnergy", snapshot.Cells.Select(cell => cell.TurbulentKineticEnergy));
        WriteScalar(builder, "turbulenceIntensityPercent", snapshot.Cells.Select(cell => cell.TurbulenceIntensityPercent));
        WriteScalar(builder, "specificDissipationRate", snapshot.Cells.Select(cell => cell.SpecificDissipationRate));

        File.WriteAllText(path, builder.ToString());
    }

    private static void WriteScalar(StringBuilder builder, string name, IEnumerable<double> values)
    {
        builder.AppendLine(FormattableString.Invariant($"SCALARS {name} double 1"));
        builder.AppendLine("LOOKUP_TABLE default");
        foreach (var value in values)
        {
            builder.AppendLine(value.ToString("R", CultureInfo.InvariantCulture));
        }
    }

    private static void WriteVector(StringBuilder builder, string name, IEnumerable<(double X, double Y)> values)
    {
        builder.AppendLine(FormattableString.Invariant($"VECTORS {name} double"));
        foreach (var value in values)
        {
            builder.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{value.X:R} {value.Y:R} 0"));
        }
    }
}
