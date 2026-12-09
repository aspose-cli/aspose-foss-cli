using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// A created workbook must open in Excel without a repair whatever text the caller wrote; what the
// engine cannot write is refused, never escaped by the CLI on the engine's behalf. Without Excel a
// test checks what Excel checks first: every XML part is well-formed, and a table's column names are
// its header cells.
public sealed class HostileTextTests : IDisposable
{
    // Every character XML escapes, a line break, a tab, and a letter outside the Basic Multilingual Plane.
    private const string Text = "R&D <b> \"q\" 'a'\nnext\ttab 𠮷";

    // As much of it as Excel's rule for a sheet name allows, which has no control characters.
    private const string SheetName = "R&D <b> \"q\" 'a' 𠮷";

    private const string Sheet = "sheet/Sheet1";
    private const string A1 = Sheet + "/cell/A1";

    /// <summary>A formula whose value is the text: a string constant, its quotes doubled.</summary>
    private static readonly string Constant = "\"" + Text.Replace("\"", "\"\"") + "\"";

    private readonly Workspace workspace = new();

    public void Dispose() => workspace.Dispose();

    public static TheoryData<string> Kinds =>
    [
        "cell value", "cell formula", "written values", "sheet name", "defined name", "comment", "hyperlink", "validation",
        "conditional formatting", "header and footer", "table", "chart data", "picture and shape names", "document properties", "style",
    ];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Text_with_XML_special_characters_is_refused_as_unsupported_or_saved_where_every_XML_part_is_well_formed(string kind)
    {
        string book = workspace.PathOf("book.xlsx");

        CliRun run = Cli.Run("cells", "create", "--ops", Cli.OpsDocument(Ops(kind)), "--out", book);

        if (run.ExitCode != 0)
        {
            Expect.Failure(run, "FEATURE_UNSUPPORTED", 6);
            Assert.False(File.Exists(book));
            return;
        }

        SavedPackage.AssertWellFormed(book);
        Assert.All(SavedPackage.TableHeaders(book), table => Assert.Equal(table.Headers, table.Columns));
    }

    private static string[] Ops(string kind) => kind switch
    {
        "cell value" => [Set(A1, new() { ["value"] = Text })],
        "cell formula" => [Set(A1, new() { ["value"] = Text, ["formula"] = Constant })],
        "written values" => [WriteValues("A1", new JsonArray(Text, Text), new JsonArray(Text))],
        "sheet name" =>
        [
            Add("sheet", "workbook", new() { ["name"] = SheetName }),
            Set($"sheet/{SheetName}/cell/A1", new() { ["value"] = Text }),
            Set(A1, new() { ["formula"] = $"'{SheetName.Replace("'", "''")}'!A1" }),
        ],
        "defined name" =>
        [
            Add("name", "workbook", new() { ["name"] = "Hostile", ["formula"] = Constant }),
            Set("name/Hostile", new() { ["comment"] = Text }),
            Add("name", Sheet, new() { ["name"] = "Local", ["formula"] = Constant }),
        ],
        "comment" => [Add("comment", Sheet, new() { ["cell"] = "C3" }, new() { ["note"] = Text, ["author"] = Text })],
        "hyperlink" =>
        [
            Add("hyperlink", Sheet, new() { ["area"] = "B2:C3", ["address"] = "https://example.com/r&d?a=<b>&c=\"q\"'a'𠮷" }, new() { ["textToDisplay"] = Text, ["screenTip"] = Text }),
        ],
        "validation" =>
        [
            Add("validation", Sheet, new() { ["area"] = "A2:A20" }, new()
            {
                ["type"] = "List",
                ["formula1"] = "\"R&D,<b>,\"\"q\"\",'a',𠮷\"",
                ["showInput"] = true,
                ["inputTitle"] = Text,
                ["inputMessage"] = Text,
                ["showError"] = true,
                ["errorTitle"] = Text,
                ["errorMessage"] = Text,
            }),
        ],
        "conditional formatting" =>
        [
            Add("conditionalFormatting", Sheet, new() { ["area"] = "B2:B20", ["type"] = "Expression", ["formula1"] = "B2=" + Constant }),
            Add("rule", Sheet + "/conditionalFormatting/B2:B20", new() { ["type"] = "CellValue", ["operator"] = "Equal", ["formula1"] = Constant }),
        ],
        "header and footer" => [Set(Sheet + "/pageSetup", All("leftHeader", "centerHeader", "rightHeader", "leftFooter", "centerFooter", "rightFooter"))],
        "table" =>
        [
            WriteValues("B2", new JsonArray("R&D", "<b>", "\"q\" 'a'", "line\nbreak", "tab\there", "𠮷"), new JsonArray(1, 2, 3, 4, 5, 6)),
            Add("table", Sheet, new() { ["area"] = "B2:G3", ["hasHeaders"] = true }, new() { ["comment"] = Text }),
            Set(Sheet + "/table/1", new() { ["displayName"] = "Sales_𠮷" }),
        ],
        "chart data" =>
        [
            Add("sheet", "workbook", new() { ["name"] = SheetName }),
            Add("chart", $"sheet/{SheetName}", new() { ["type"] = "Line", ["data"] = $"'{SheetName.Replace("'", "''")}'!$B$2:$B$4", ["area"] = "F2:M18" }),
        ],
        "picture and shape names" =>
        [
            Add("picture", Sheet, new() { ["image"] = Images.SharedPng, ["area"] = "B2:C4" }),
            Set(Sheet + "/picture/1", new() { ["name"] = Text }),
            Add("shape", Sheet, new() { ["type"] = "Ellipse", ["area"] = "E2:F4" }),
            Set(Sheet + "/shape/1", new() { ["name"] = Text }),
        ],
        "document properties" => [Set("workbook", All("title", "subject", "author", "keywords", "comments", "category", "company", "manager"))],
        _ => [Set(A1 + "/style", new() { ["font.name"] = SheetName, ["numberFormat"] = "0\" R&D <b> 'a' 𠮷\"" })],
    };

    private static string Set(string at, JsonObject props) => new JsonObject { ["set"] = at, ["props"] = props }.ToJsonString();

    private static string Add(string add, string parent, JsonObject args, JsonObject? props = null)
    {
        var op = new JsonObject { ["add"] = add, ["in"] = parent, ["args"] = args };
        if (props is not null)
        {
            op["props"] = props;
        }

        return op.ToJsonString();
    }

    private static string WriteValues(string cell, params JsonArray[] rows) =>
        new JsonObject { ["do"] = "write_values", ["args"] = new JsonObject { ["cell"] = $"{Sheet}/cell/{cell}", ["values"] = new JsonArray(rows) } }.ToJsonString();

    /// <summary>The text in each of these rows.</summary>
    private static JsonObject All(params string[] rows) => new(rows.Select(row => KeyValuePair.Create(row, (JsonNode?)Text)));
}
