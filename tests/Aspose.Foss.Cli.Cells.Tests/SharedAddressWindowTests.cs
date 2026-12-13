using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// Two conditional formats whose first area is the same share one address, and so do their rules;
// a next pointing at one of them could not be used as --from, so a window never ends before them.
public sealed class SharedAddressWindowTests : IDisposable
{
    private readonly Workspace workspace = new();
    private readonly string book;

    public SharedAddressWindowTests() => book = Write(workspace.PathOf("book.xlsx"));

    public void Dispose() => workspace.Dispose();

    /// <summary>
    /// On Sheet1 two conditional formats over B2:B9, the second also over D2:D3 so the two read differently,
    /// each with one rule; after them a table, and after the sheet a second sheet.
    /// </summary>
    private static string Write(string path)
    {
        using var workbook = new Workbook();
        Worksheet sheet = workbook.Worksheets[0];
        AddFormat(sheet, "1", "B2:B9");
        AddFormat(sheet, "2", "B2:B9", "D2:D3");
        sheet.ListObjects.Add("F1", "G3", true);
        workbook.Worksheets.Add("After");
        workbook.Save(path, SaveFormat.Xlsx);
        return path;
    }

    private static void AddFormat(Worksheet sheet, string formula, params string[] areas)
    {
        FormatConditionCollection format = sheet.ConditionalFormattings[sheet.ConditionalFormattings.Add()];
        foreach (string[] corners in areas.Select(area => area.Split(':')))
        {
            format.AddArea(CellArea.CreateCellArea(corners[0], corners[1]));
        }

        format.AddCondition(FormatConditionType.Expression, OperatorType.None, formula, null);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("conditionalFormatting")]
    [InlineData("rule")]
    public void Windows_of_one_chained_by_next_and_from_reach_every_object_once_in_order(string? kind) =>
        AssertWindowsOfOneReachEveryObject(["cells", "read", book, .. kind is null ? Array.Empty<string>() : ["--kind", kind]]);

    // A file made elsewhere can hold two comments on one cell, which share one address the same way.
    [Fact]
    public void Two_comments_on_one_cell_are_each_read_once_in_windows_of_one()
    {
        string comments = workspace.PathOf("comments.xlsx");
        Cli.Create(comments,
            """{"add": "comment", "in": "sheet/Sheet1", "args": {"cell": "A1"}, "props": {"note": "first"}}""",
            """{"add": "comment", "in": "sheet/Sheet1", "args": {"cell": "B2"}, "props": {"note": "later"}}""");
        CopyComment(comments, "A1", "first", "second");

        AssertWindowsOfOneReachEveryObject(["cells", "read", comments, "--kind", "comment"]);
    }

    /// <summary>Writes a second comment on the cell, the copy of its first one with another note, as some programs do.</summary>
    private static void CopyComment(string path, string cell, string note, string copy)
    {
        using ZipArchive package = ZipFile.Open(path, ZipArchiveMode.Update);
        ZipArchiveEntry part = package.Entries.Single(entry => Regex.IsMatch(entry.FullName, @"^xl/comments\d*\.xml$"));
        string name = part.FullName;
        string xml;
        using (var reader = new StreamReader(part.Open()))
        {
            xml = reader.ReadToEnd();
        }

        Match first = Regex.Match(xml, $"<comment ref=\"{cell}\".*?</comment>", RegexOptions.Singleline);
        Assert.True(first.Success, $"no comment on {cell} in {name}");
        part.Delete();
        using var writer = new StreamWriter(package.CreateEntry(name).Open());
        writer.Write(xml.Insert(first.Index + first.Length, first.Value.Replace(note, copy, StringComparison.Ordinal)));
    }

    private static void AssertWindowsOfOneReachEveryObject(string[] read)
    {
        JsonArray objects = Cli.Objects(Cli.Success(read));
        Assert.True(Cli.Ats(objects).GroupBy(at => at).Any(group => group.Count() > 1), "the read lists no two objects at one address");
        string[] all = [.. objects.Select(item => item!.ToJsonString())];

        List<string> seen = [];
        string[] window = [.. read, "--limit", "1"];
        // A window holds at least one object, but the last one after a kind filter may hold none.
        for (int windows = 1; ; windows++)
        {
            Assert.True(windows <= all.Length + 1, $"more windows than objects; seen so far: {string.Join(", ", seen)}");
            JsonObject result = Cli.Success(window);
            seen.AddRange(Cli.Objects(result).Select(item => item!.ToJsonString()));
            if (result["next"] is not JsonNode next)
            {
                break;
            }

            window = [.. read, "--limit", "1", "--from", (string)next!];
        }

        Assert.Equal(all, seen);
    }
}
