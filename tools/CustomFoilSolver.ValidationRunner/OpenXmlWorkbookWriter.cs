using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using System.Xml;

internal sealed record WorkbookSheet(
    string Name,
    IReadOnlyList<IReadOnlyList<object?>> Rows);

internal sealed class OpenXmlWorkbookWriter
{
    public void Write(string path, IReadOnlyList<WorkbookSheet> sheets)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(sheets);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        WriteEntry(archive, "[Content_Types].xml", BuildContentTypes(sheets.Count));
        WriteEntry(archive, "_rels/.rels", BuildRootRelationships());
        WriteEntry(archive, "docProps/app.xml", BuildExtendedProperties(sheets));
        WriteEntry(archive, "docProps/core.xml", BuildCoreProperties());
        WriteEntry(archive, "xl/workbook.xml", BuildWorkbook(sheets));
        WriteEntry(archive, "xl/_rels/workbook.xml.rels", BuildWorkbookRelationships(sheets.Count));

        for (var index = 0; index < sheets.Count; index++)
        {
            WriteEntry(archive, $"xl/worksheets/sheet{index + 1}.xml", BuildWorksheet(sheets[index]));
        }
    }

    private static void WriteEntry(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path, CompressionLevel.NoCompression);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(content);
    }

    private static string BuildContentTypes(int sheetCount)
    {
        var builder = new StringBuilder();
        builder.AppendLine("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""");
        builder.AppendLine("""<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">""");
        builder.AppendLine("""  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>""");
        builder.AppendLine("""  <Default Extension="xml" ContentType="application/xml"/>""");
        builder.AppendLine("""  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>""");
        builder.AppendLine("""  <Override PartName="/docProps/core.xml" ContentType="application/vnd.openxmlformats-package.core-properties+xml"/>""");
        builder.AppendLine("""  <Override PartName="/docProps/app.xml" ContentType="application/vnd.openxmlformats-officedocument.extended-properties+xml"/>""");
        for (var index = 0; index < sheetCount; index++)
        {
            builder.AppendLine($"""  <Override PartName="/xl/worksheets/sheet{index + 1}.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>""");
        }

        builder.AppendLine("</Types>");
        return builder.ToString();
    }

    private static string BuildRootRelationships()
    {
        return string.Join(
            Environment.NewLine,
            [
                """<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""",
                """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">""",
                """  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>""",
                """  <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties" Target="docProps/core.xml"/>""",
                """  <Relationship Id="rId3" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/extended-properties" Target="docProps/app.xml"/>""",
                """</Relationships>""",
            ]);
    }

    private static string BuildExtendedProperties(IReadOnlyList<WorkbookSheet> sheets)
    {
        var titles = string.Join(
            string.Empty,
            sheets.Select(sheet => $"<vt:lpstr>{Escape(sheet.Name)}</vt:lpstr>"));

        return string.Join(
            Environment.NewLine,
            [
                """<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""",
                """<Properties xmlns="http://schemas.openxmlformats.org/officeDocument/2006/extended-properties" xmlns:vt="http://schemas.openxmlformats.org/officeDocument/2006/docPropsVTypes">""",
                """  <Application>CustomFoilSolver Validation Runner</Application>""",
                $"""  <TitlesOfParts><vt:vector size="{sheets.Count}" baseType="lpstr">{titles}</vt:vector></TitlesOfParts>""",
                """</Properties>""",
            ]);
    }

    private static string BuildCoreProperties()
    {
        var timestamp = XmlConvert.ToString(DateTime.UtcNow, XmlDateTimeSerializationMode.Utc);
        return string.Join(
            Environment.NewLine,
            [
                """<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""",
                """<cp:coreProperties xmlns:cp="http://schemas.openxmlformats.org/package/2006/metadata/core-properties" xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:dcterms="http://purl.org/dc/terms/" xmlns:dcmitype="http://purl.org/dc/dcmitype/" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">""",
                """  <dc:creator>CustomFoilSolver.ValidationRunner</dc:creator>""",
                """  <cp:lastModifiedBy>CustomFoilSolver.ValidationRunner</cp:lastModifiedBy>""",
                $"""  <dcterms:created xsi:type="dcterms:W3CDTF">{timestamp}</dcterms:created>""",
                $"""  <dcterms:modified xsi:type="dcterms:W3CDTF">{timestamp}</dcterms:modified>""",
                """</cp:coreProperties>""",
            ]);
    }

    private static string BuildWorkbook(IReadOnlyList<WorkbookSheet> sheets)
    {
        var builder = new StringBuilder();
        builder.AppendLine("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""");
        builder.AppendLine("""<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">""");
        builder.AppendLine("  <sheets>");
        for (var index = 0; index < sheets.Count; index++)
        {
            builder.AppendLine($"""    <sheet name="{Escape(sheets[index].Name)}" sheetId="{index + 1}" r:id="rId{index + 1}"/>""");
        }

        builder.AppendLine("  </sheets>");
        builder.AppendLine("</workbook>");
        return builder.ToString();
    }

    private static string BuildWorkbookRelationships(int sheetCount)
    {
        var builder = new StringBuilder();
        builder.AppendLine("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""");
        builder.AppendLine("""<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">""");
        for (var index = 0; index < sheetCount; index++)
        {
            builder.AppendLine($"""  <Relationship Id="rId{index + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet{index + 1}.xml"/>""");
        }

        builder.AppendLine("</Relationships>");
        return builder.ToString();
    }

    private static string BuildWorksheet(WorkbookSheet sheet)
    {
        var builder = new StringBuilder();
        builder.AppendLine("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""");
        builder.AppendLine("""<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">""");
        builder.AppendLine("  <sheetData>");

        for (var rowIndex = 0; rowIndex < sheet.Rows.Count; rowIndex++)
        {
            var rowNumber = rowIndex + 1;
            builder.AppendLine($"""    <row r="{rowNumber}">""");
            var row = sheet.Rows[rowIndex];
            for (var columnIndex = 0; columnIndex < row.Count; columnIndex++)
            {
                var cellReference = $"{ColumnName(columnIndex)}{rowNumber}";
                builder.AppendLine(BuildCell(cellReference, row[columnIndex]));
            }

            builder.AppendLine("    </row>");
        }

        builder.AppendLine("  </sheetData>");
        builder.AppendLine("</worksheet>");
        return builder.ToString();
    }

    private static string BuildCell(string cellReference, object? value)
    {
        if (value is null)
        {
            return $"""      <c r="{cellReference}" />""";
        }

        if (TryFormatNumber(value, out var numericText))
        {
            return $"""      <c r="{cellReference}"><v>{numericText}</v></c>""";
        }

        return $"""      <c r="{cellReference}" t="inlineStr"><is><t xml:space="preserve">{Escape(value.ToString()!)}</t></is></c>""";
    }

    private static bool TryFormatNumber(object value, out string numericText)
    {
        switch (value)
        {
            case byte or sbyte or short or ushort or int or uint or long or ulong:
                numericText = Convert.ToString(value, CultureInfo.InvariantCulture)!;
                return true;
            case float floatValue when float.IsFinite(floatValue):
                numericText = floatValue.ToString("R", CultureInfo.InvariantCulture);
                return true;
            case double doubleValue when double.IsFinite(doubleValue):
                numericText = doubleValue.ToString("R", CultureInfo.InvariantCulture);
                return true;
            case decimal decimalValue:
                numericText = decimalValue.ToString(CultureInfo.InvariantCulture);
                return true;
            default:
                numericText = string.Empty;
                return false;
        }
    }

    private static string ColumnName(int columnIndex)
    {
        var index = columnIndex + 1;
        var builder = new StringBuilder();
        while (index > 0)
        {
            index--;
            builder.Insert(0, (char)('A' + (index % 26)));
            index /= 26;
        }

        return builder.ToString();
    }

    private static string Escape(string value)
    {
        return SecurityElement.Escape(value) ?? string.Empty;
    }
}

