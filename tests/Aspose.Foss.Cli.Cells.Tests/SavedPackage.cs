using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Aspose.Foss.Cli.Cells.Tests;

/// <summary>
/// What Excel checks of a saved workbook before it offers to repair it, as far as a test can check it
/// without Excel: read from the package itself, so that neither the CLI nor the engine is the witness.
/// </summary>
internal static partial class SavedPackage
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relationships = "http://schemas.openxmlformats.org/package/2006/relationships";

    /// <summary>Fails, naming the part, unless every XML part of the package parses as well-formed XML.</summary>
    public static void AssertWellFormed(string path)
    {
        using ZipArchive package = ZipFile.OpenRead(path);
        foreach (ZipArchiveEntry part in package.Entries.Where(IsXml))
        {
            try
            {
                using Stream stream = part.Open();
                using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
                while (reader.Read())
                {
                }
            }
            catch (XmlException exception)
            {
                Assert.Fail($"{part.FullName} is not well-formed XML: {exception.Message}");
            }
        }
    }

    /// <summary>
    /// For every table with a header row: its column names and the text of its header cells, from left
    /// to right, both as Excel reads them (an <c>_xHHHH_</c> escape is the character it names).
    /// </summary>
    public static (string Table, string[] Columns, string[] Headers)[] TableHeaders(string path)
    {
        using ZipArchive package = ZipFile.OpenRead(path);
        string[] shared = package.GetEntry("xl/sharedStrings.xml") is { } strings
            ? [.. Load(strings).Root!.Elements(Main + "si").Select(Text)]
            : [];
        var tables = new List<(string, string[], string[])>();
        foreach (ZipArchiveEntry rels in package.Entries.Where(entry => entry.FullName.StartsWith("xl/worksheets/_rels/", StringComparison.Ordinal)))
        {
            string sheetPart = "xl/worksheets/" + rels.Name[..^".rels".Length];
            XElement[] cells = [.. Load(package.GetEntry(sheetPart)!).Descendants(Main + "c")];
            foreach (XElement relationship in Load(rels).Root!.Elements(Relationships + "Relationship")
                .Where(item => ((string)item.Attribute("Type")!).EndsWith("/table", StringComparison.Ordinal)))
            {
                string tablePart = new Uri(new Uri("http://package/" + sheetPart), (string)relationship.Attribute("Target")!).AbsolutePath.TrimStart('/');
                XElement table = Load(package.GetEntry(tablePart)!).Root!;
                if ((string?)table.Attribute("headerRowCount") == "0")
                {
                    continue;
                }

                string[] columns = [.. table.Descendants(Main + "tableColumn").Select(column => Unescape((string)column.Attribute("name")!))];
                Match corner = CellReference().Match((string)table.Attribute("ref")!);
                int first = ColumnNumber(corner.Groups[1].Value);
                string row = corner.Groups[2].Value;
                string[] headers = [.. Enumerable.Range(first, columns.Length).Select(column => CellText(cells, shared, ColumnName(column) + row))];
                tables.Add((tablePart, columns, headers));
            }
        }

        return [.. tables];
    }

    private static bool IsXml(ZipArchiveEntry entry) =>
        entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
        || entry.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)
        || entry.FullName.EndsWith(".vml", StringComparison.OrdinalIgnoreCase);

    private static XDocument Load(ZipArchiveEntry entry)
    {
        using Stream stream = entry.Open();
        return XDocument.Load(stream);
    }

    // Phonetic runs (rPh) are not part of a string's text.
    private static string Text(XElement item) =>
        Unescape(string.Concat(item.Descendants(Main + "t").Where(text => text.Parent!.Name != Main + "rPh").Select(text => text.Value)));

    private static string CellText(XElement[] cells, string[] shared, string reference)
    {
        XElement? cell = cells.FirstOrDefault(item => (string?)item.Attribute("r") == reference);
        if (cell is null)
        {
            return "";
        }

        string value = (string?)cell.Element(Main + "v") ?? "";
        return (string?)cell.Attribute("t") switch
        {
            "s" => shared[int.Parse(value, CultureInfo.InvariantCulture)],
            "inlineStr" => Text(cell.Element(Main + "is")!),
            _ => Unescape(value),
        };
    }

    private static string Unescape(string text) =>
        Escape().Replace(text, match => ((char)int.Parse(match.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString());

    private static int ColumnNumber(string letters) => letters.Aggregate(0, (number, letter) => (number * 26) + letter - 'A' + 1);

    private static string ColumnName(int number) => number == 0 ? "" : ColumnName((number - 1) / 26) + (char)('A' + ((number - 1) % 26));

    [GeneratedRegex("^([A-Z]+)([0-9]+)")]
    private static partial Regex CellReference();

    [GeneratedRegex("_x([0-9A-Fa-f]{4})_")]
    private static partial Regex Escape();
}
