using System.Text.Json.Nodes;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// The two bulk actions, rule by rule as the contract states them, checked with the engine on the saved file.
public sealed class ActionTests : IDisposable
{
    // An op before the refused one, so the index a refusal is reported with is not the default.
    private const string First = """{"set": "sheet/Sheet1/cell/A1", "props": {"value": 1}}""";

    private readonly Workspace workspace = new();
    private readonly string book;

    public ActionTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    private static string WriteValues(string cell, string values) =>
        $$"""{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/{{cell}}", "values": {{values}}""" + "}}";

    private static string ApplyStyle(string range, string style) =>
        $$"""{"do": "apply_style", "args": {"range": "sheet/Sheet1/range/{{range}}", "style": {{style}}""" + "}}";

    private Aspose.Cells_FOSS.Cells Written(params string[] ops)
    {
        Cli.Create(book, ops);
        return new Workbook(new MemoryStream(File.ReadAllBytes(book))).Worksheets[0].Cells;
    }

    /// <summary>A square block of the given side, every row nulls but its last element, which is 1.</summary>
    private static string Block(int side) =>
        "[" + string.Join(",", Enumerable.Repeat("[" + string.Join(",", [.. Enumerable.Repeat("null", side - 1), "1"]) + "]", side)) + "]";

    [Fact]
    [Covers("do write_values")]
    public void Each_row_starts_at_the_cell_s_column_and_rows_may_differ_in_length()
    {
        Aspose.Cells_FOSS.Cells cells = Written(WriteValues("B2", """[[1, 2, 3], [4], [5, 6]]"""));

        Assert.Equal(
            [1.0, 2.0, 3.0, 4.0, 5.0, 6.0],
            new[] { "B2", "C2", "D2", "B3", "B4", "C4" }.Select(a1 => Convert.ToDouble(cells[a1].Value)));
        Assert.All(new[] { "A2", "C3", "D3", "D4", "B5" }, a1 => Assert.Equal(CellValueType.IsNull, cells[a1].Type));
    }

    [Fact]
    public void An_empty_inner_array_takes_a_row()
    {
        Aspose.Cells_FOSS.Cells cells = Written(WriteValues("A1", """[["a"], [], ["c"]]"""));

        Assert.Equal(("a", CellValueType.IsNull, "c"), (cells["A1"].Value, cells["A2"].Type, cells["A3"].Value));
    }

    [Fact]
    public void A_null_skips_its_cell_and_leaves_what_the_cell_held()
    {
        Aspose.Cells_FOSS.Cells cells = Written(
            """{"set": "sheet/Sheet1/cell/B1", "props": {"value": "kept"}}""",
            WriteValues("A1", """[["a", null, "c"]]"""));

        Assert.Equal(["a", "kept", "c"], new[] { "A1", "B1", "C1" }.Select(a1 => cells[a1].Value));
    }

    [Fact]
    public void Text_is_written_as_text_even_when_it_looks_like_a_number_a_formula_a_boolean_or_a_date()
    {
        string[] texts = ["42", "=1+1", "TRUE", "2026-09-28", "007"];

        Aspose.Cells_FOSS.Cells cells = Written(WriteValues("A1", new JsonArray(new JsonArray([.. texts.Select(text => (JsonNode)text)])).ToJsonString()));

        Assert.All(texts.Select((text, column) => (text, cell: cells[0, column])), pair =>
        {
            Assert.Equal((CellValueType.IsString, pair.text, ""), (pair.cell.Type, pair.cell.Value, pair.cell.Formula));
        });
    }

    [Fact]
    public void Numbers_and_booleans_keep_their_type()
    {
        Aspose.Cells_FOSS.Cells cells = Written(WriteValues("A1", """[[3.25, -7, true, false]]"""));

        Assert.Equal(
            [(CellValueType.IsNumeric, "3.25"), (CellValueType.IsNumeric, "-7"), (CellValueType.IsBool, "True"), (CellValueType.IsBool, "False")],
            Enumerable.Range(0, 4).Select(column => (cells[0, column].Type, Convert.ToString(cells[0, column].Value, System.Globalization.CultureInfo.InvariantCulture))));
    }

    [Fact]
    public void Returned_counts_the_cells_written_and_not_the_nulls()
    {
        JsonArray ops = Cli.Create(book, WriteValues("A1", """[[1, null, "x"], [], [null, false]]"""));

        Assert.Equal(3, (int)ops[0]!["returned"]!);
    }

    [Fact]
    public void Values_that_are_all_null_succeed_and_return_zero()
    {
        JsonArray ops = Cli.Create(book, WriteValues("A1", "[[null, null], [null]]"));

        Assert.Equal(0, (int)ops[0]!["returned"]!);
    }

    [Fact]
    public void Ten_thousand_elements_counting_the_nulls_are_taken()
    {
        JsonArray ops = Cli.Create(book, WriteValues("A1", Block(100)));

        Assert.Equal(100, (int)ops[0]!["returned"]!);
    }

    [Fact]
    public void Ten_thousand_and_one_elements_counting_the_nulls_are_refused_and_nothing_is_written()
    {
        string values = Block(100)[..^1] + ",[null]]";

        JsonObject error = Cli.CreateFails("OPS_INVALID", book, WriteValues("A1", values));

        Assert.Equal(0, (int)error["details"]!["index"]!);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[[], []]")]
    public void Values_without_an_element_are_refused(string values)
    {
        Cli.CreateFails("OPS_INVALID", book, WriteValues("A1", values));
    }

    [Theory]
    [InlineData("""[[{"a": 1}]]""")]
    [InlineData("""[[[1]]]""")]
    [InlineData("""[1, 2]""")]
    public void An_element_that_is_not_text_a_number_a_boolean_or_null_is_refused(string values)
    {
        Cli.CreateFails("OPS_INVALID", book, WriteValues("A1", values));
    }

    [Theory]
    [InlineData("A1048576", "[[1], [2]]")]
    [InlineData("XFD1", "[[1, 2]]")]
    [InlineData("XFC5", "[[1, 2], [1, 2, 3]]")]
    public void A_row_past_the_last_row_or_a_cell_past_the_last_column_is_refused(string cell, string values)
    {
        Cli.CreateFails("OPS_INVALID", book, WriteValues(cell, values));
    }

    [Fact]
    public void A_block_may_end_on_the_sheet_s_last_cell()
    {
        Aspose.Cells_FOSS.Cells cells = Written(WriteValues("XFC1048575", "[[1, 2], [3, 4]]"));

        Assert.Equal(4.0, Convert.ToDouble(cells["XFD1048576"].Value));
    }

    [Fact]
    [Covers("do apply_style")]
    public void Apply_style_sets_the_given_rows_on_every_cell_of_the_range_and_keeps_their_other_formatting()
    {
        Aspose.Cells_FOSS.Cells cells = Written(
            """{"set": "sheet/Sheet1/cell/A1/style", "props": {"font.isItalic": true, "numberFormat": "0.00"}}""",
            ApplyStyle("A1:B2", """{"font.isBold": true, "foregroundColor": "#FFFF00", "pattern": "Solid"}"""));

        Assert.All(new[] { "A1", "B1", "A2", "B2" }, a1 =>
        {
            Style style = cells[a1].GetStyle();
            Assert.Equal((true, FillPattern.Solid, (byte)255, (byte)255, (byte)0), (style.Font.IsBold, style.Pattern, style.ForegroundColor.R, style.ForegroundColor.G, style.ForegroundColor.B));
        });
        Style kept = cells["A1"].GetStyle();
        Assert.Equal((true, "0.00"), (kept.Font.IsItalic, kept.NumberFormat));
        Assert.False(cells["B2"].GetStyle().Font.IsItalic);
        Assert.All(new[] { "C1", "A3" }, a1 => Assert.False(cells[a1].GetStyle().Font.IsBold));
    }

    [Fact]
    public void Apply_style_returns_nothing()
    {
        JsonArray ops = Cli.Create(book, ApplyStyle("A1:A2", """{"wrapText": true}"""));

        Assert.Null(ops[0]!["returned"]);
    }

    [Fact]
    public void Apply_style_without_a_row_is_refused()
    {
        Cli.CreateFails("OPS_INVALID", book, ApplyStyle("A1:B2", "{}"));
    }

    // A style is refused as a set of the same rows on one cell's style is, so a caller reads one kind of refusal.
    [Fact]
    public void Apply_style_with_a_row_style_lacks_is_refused_naming_it_and_the_rows_as_a_set_of_the_style_is()
    {
        const string Rows = """{"font.isBold": true, "font.bold": true}""";

        JsonObject applied = Cli.CreateFails("OPS_INVALID", book, First, ApplyStyle("A1:A1", Rows));
        JsonObject set = Cli.CreateFails("OPS_INVALID", book, First, """{"set": "sheet/Sheet1/cell/A1/style", "props": """ + Rows + "}");

        Assert.Equal("font.bold", (string?)applied["details"]!["requested"]);
        Assert.Equal((string?)set["details"]!["requested"], (string?)applied["details"]!["requested"]);
        Assert.Equal((int)set["details"]!["index"]!, (int)applied["details"]!["index"]!);
        Assert.Equal(Expect.Strings(set["details"]!["available"]), Expect.Strings(applied["details"]!["available"]));
    }

    [Fact]
    public void Apply_style_with_a_row_written_twice_is_refused()
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book, First, ApplyStyle("A1:A1", """{"font.isBold": true, "font.isBold": false}"""));

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }

    [Fact]
    public void Apply_style_with_a_wrong_value_is_refused_naming_the_row_in_the_message()
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book, First, ApplyStyle("A1:A1", """{"font.size": "big"}"""));

        Assert.Equal(1, (int)error["details"]!["index"]!);
        Assert.Contains("args.style.font.size", (string?)error["message"]);
    }

    [Fact]
    public void Apply_style_and_cell_style_set_both_refuse_an_empty_number_format_identically()
    {
        const string EmptyFormat = """{"numberFormat": ""}""";

        JsonObject applied = Cli.CreateFails("OPS_INVALID", book, First, ApplyStyle("A1:A1", EmptyFormat));
        JsonObject set = Cli.CreateFails("OPS_INVALID", book, First, """{"set": "sheet/Sheet1/cell/A1/style", "props": """ + EmptyFormat + "}");

        Assert.Equal((1, 1), ((int)applied["details"]!["index"]!, (int)set["details"]!["index"]!));
        Assert.Contains("args.style.numberFormat", (string?)applied["message"]);
        Assert.Contains("props.numberFormat", (string?)set["message"]);
    }
}
