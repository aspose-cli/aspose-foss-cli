using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// XML cannot hold the control characters other than tab, line feed and carriage return, nor U+FFFE and
// U+FFFF; the engine fails to save text holding one. The CLI refuses it, naming the character, so the
// caller knows what to take out.
public sealed class XmlCharacterTests : IDisposable
{
    private static readonly string[] Places = ["cell value", "written values", "sheet name", "document property"];

    private readonly Workspace workspace = new();
    private readonly string book;

    public XmlCharacterTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    public static TheoryData<string, int> Refused
    {
        get
        {
            var data = new TheoryData<string, int>();
            foreach (string place in Places)
            {
                foreach (int character in new[] { 0x0007, 0x001F, 0xFFFE })
                {
                    data.Add(place, character);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Refused))]
    public void Text_holding_a_character_XML_cannot_hold_is_FEATURE_UNSUPPORTED_naming_the_character(string place, int character)
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book, Op(place, $"Q{(char)character}3"));

        Assert.Contains($"U+{character:X4}", (string?)error["message"]);
    }

    // XML reads a carriage return, alone or before a line feed, as a line feed, and so does Excel.
    [Theory]
    [InlineData("\t", "\t")]
    [InlineData("\n", "\n")]
    [InlineData("\r", "\n")]
    [InlineData("\r\n", "\n")]
    public void Tab_and_line_feed_in_a_cell_value_are_kept_and_a_carriage_return_becomes_a_line_feed(string separator, string saved)
    {
        Cli.Create(book, Op("cell value", $"East{separator}West"));

        JsonNode cell = Assert.Single(Cli.Objects(Cli.Success("cells", "read", book, "--at", "sheet/Sheet1/cell/A1")))!;
        Assert.Equal($"East{saved}West", (string?)cell["props"]!["value"]);
    }

    // Excel reads _x, four hexadecimal digits and _ in the XML as the character they code, and the engine
    // writes the text as it is: the cell would read A where the caller wrote _x0041_.
    [Theory]
    [InlineData("cell value")]
    [InlineData("written values")]
    [InlineData("page header")]
    [InlineData("comment note")]
    public void Text_holding_an_escape_Excel_reads_as_another_character_is_FEATURE_UNSUPPORTED_naming_it(string place)
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book, Op(place, "Q_x0041_3"));

        Assert.Contains("_x0041_", (string?)error["message"]);
    }

    [Theory]
    [InlineData("Q_x41_3")]
    [InlineData("Qx00413")]
    [InlineData("Q_x0041")]
    [InlineData("Q_xGHIJ_3")]
    public void Text_like_an_escape_but_not_one_is_written_unchanged(string text)
    {
        Cli.Create(book, Op("cell value", text));

        JsonNode cell = Assert.Single(Cli.Objects(Cli.Success("cells", "read", book, "--at", "sheet/Sheet1/cell/A1")))!;
        Assert.Equal(text, (string?)cell["props"]!["value"]);
    }

    [Fact]
    public void Savable_refusals_report_the_nested_property_path_and_target_address()
    {
        JsonObject author = Cli.CreateFails("FEATURE_UNSUPPORTED", book,
            """{"set": "workbook", "props": {"author": "bad\u0007text"}}""");

        Assert.Equal(0, (int)author["details"]!["index"]!);
        Assert.Equal("workbook", (string?)author["details"]!["at"]);
        Assert.Contains("props.author", (string?)author["message"]);

        JsonObject style = Cli.CreateFails("FEATURE_UNSUPPORTED", book,
            """{"do": "apply_style", "args": {"range": "sheet/Sheet1/range/A1:A1", "style": {"font.name": "bad_x0041_font"}}}""");

        Assert.Equal(0, (int)style["details"]!["index"]!);
        Assert.Contains("args.style.font.name", (string?)style["message"]);
    }

    private static string Op(string place, string text) => (place switch
    {
        "page header" => new JsonObject { ["set"] = "sheet/Sheet1/pageSetup", ["props"] = new JsonObject { ["centerHeader"] = text } },
        "comment note" => new JsonObject
        {
            ["add"] = "comment",
            ["in"] = "sheet/Sheet1",
            ["args"] = new JsonObject { ["cell"] = "C3" },
            ["props"] = new JsonObject { ["note"] = text },
        },
        "cell value" => new JsonObject { ["set"] = "sheet/Sheet1/cell/A1", ["props"] = new JsonObject { ["value"] = text } },
        "written values" => new JsonObject
        {
            ["do"] = "write_values",
            ["args"] = new JsonObject { ["cell"] = "sheet/Sheet1/cell/A1", ["values"] = new JsonArray(new JsonArray("Region", text)) },
        },
        "sheet name" => new JsonObject { ["add"] = "sheet", ["in"] = "workbook", ["args"] = new JsonObject { ["name"] = text } },
        _ => new JsonObject { ["set"] = "workbook", ["props"] = new JsonObject { ["title"] = text } },
    }).ToJsonString();
}
