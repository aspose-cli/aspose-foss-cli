using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// A defined name or a table name that Excel does not take makes Excel repair the file, so the batch
// is refused before anything is written, as a sheet name is.
public sealed class ExcelNameTests : IDisposable
{
    private static readonly string[] Owners = ["workbook name", "sheet name", "table"];

    private readonly Workspace workspace = new();
    private readonly string book;

    public ExcelNameTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    public static TheoryData<string, string> Refused =>
        Each("Sales Data", "1st", "A1", "R1C1", "TRUE", "T&B", "", new string('a', 256), "FY2026", "XFD1", "C5", "RC", "R", "C", "𠮷abc");

    // Not like references: a column right of XFD, a row 0, a C before an R or after a C.
    public static TheoryData<string, string> Taken =>
        Each("Sales", "_total", "Umsatz_Q1", "销售额", "a.b", new string('a', 255), "YTD2026", "YOY2025", "XFE1", "A0", "CR", "CC");

    [Theory]
    [MemberData(nameof(Refused))]
    public void A_name_Excel_does_not_take_is_OPS_INVALID_at_the_op_that_gives_it_and_nothing_is_written(string owner, string name)
    {
        string[] ops = Ops(owner, name);

        JsonObject error = Cli.CreateFails("OPS_INVALID", book, ops);

        Assert.Equal(ops.Length - 1, (int)error["details"]!["index"]!);
    }

    [Theory]
    [MemberData(nameof(Taken))]
    public void A_name_Excel_takes_is_written_and_read_back(string owner, string name)
    {
        Cli.Create(book, Ops(owner, name));

        JsonNode found = Assert.Single(Cli.Objects(Cli.Success("cells", "read", book, "--at", At(owner, name))))!;
        if (owner == "table")
        {
            Assert.Equal(name, (string?)found["props"]!["displayName"]);
        }
        else
        {
            Assert.Equal(At(owner, name), (string?)found["at"]);
        }
    }

    private static TheoryData<string, string> Each(params string[] names)
    {
        var data = new TheoryData<string, string>();
        foreach (string owner in Owners)
        {
            foreach (string name in names)
            {
                data.Add(owner, name);
            }
        }

        return data;
    }

    /// <summary>The ops that give the name, the last of them the one that gives it.</summary>
    private static string[] Ops(string owner, string name) => owner switch
    {
        "workbook name" => [AddName("workbook", name)],
        "sheet name" => [AddName("sheet/Sheet1", name)],
        _ =>
        [
            """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/B2", "values": [["Region", "Quarter", "Total"], ["East", 1, 2]]}}""",
            """{"add": "table", "in": "sheet/Sheet1", "args": {"area": "B2:D3", "hasHeaders": true}}""",
            new JsonObject { ["set"] = "sheet/Sheet1/table/1", ["props"] = new JsonObject { ["displayName"] = name } }.ToJsonString(),
        ],
    };

    private static string At(string owner, string name) => owner switch
    {
        "workbook name" => "name/" + name,
        "sheet name" => "sheet/Sheet1/name/" + name,
        _ => "sheet/Sheet1/table/1",
    };

    private static string AddName(string scope, string name) =>
        new JsonObject { ["add"] = "name", ["in"] = scope, ["args"] = new JsonObject { ["name"] = name, ["formula"] = "Sheet1!$A$1" } }.ToJsonString();
}
