using System.Text.Json.Nodes;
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
    public void Windows_of_one_chained_by_next_and_from_reach_every_object_once_in_order(string? kind)
    {
        string[] read = ["cells", "read", book, .. kind is null ? Array.Empty<string>() : ["--kind", kind]];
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
