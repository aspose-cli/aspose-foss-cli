using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

public sealed class ReadTests : IDisposable
{
    private readonly Workspace workspace = new();
    private readonly string book;

    public ReadTests() => book = Book.Write(workspace);

    public void Dispose() => workspace.Dispose();

    private JsonObject Read(params string[] options) => Cli.Success(["cells", "read", book, .. options]);

    private JsonObject Cell(string at) => Assert.Single(Cli.Objects(Read("--at", at)))!["props"]!.AsObject();

    [Fact]
    public void A_read_reports_the_xlsx_format_and_an_unencrypted_input()
    {
        JsonObject result = Read();

        Assert.Equal("xlsx", (string?)result["format"]);
        Assert.False((bool)result["encrypted"]!);
    }

    [Fact]
    public void A_read_without_at_lists_the_workbook_then_its_sheets_in_order_and_no_cell()
    {
        JsonObject result = Read();

        JsonArray objects = Cli.Objects(result);
        Assert.Equal(["workbook", "sheet/Data", "sheet/My Sheet", @"sheet/Q1\/Q2"], Cli.Ats(objects));
        Assert.Equal(["workbook", "sheet", "sheet", "sheet"], objects.Select(o => (string)o!["kind"]!));
        Assert.Null(result["next"]);
    }

    [Fact]
    public void The_workbook_counts_its_sheets_and_each_sheet_carries_its_name_and_index_from_zero()
    {
        JsonArray objects = Cli.Objects(Read());

        Assert.Equal(Book.Sheets.Length, (int)objects[0]!["props"]!["sheetCount"]!);
        Assert.Equal(
            Book.Sheets.Select((name, index) => (name, index)),
            objects.Skip(1).Select(o => ((string)o!["props"]!["name"]!, (int)o["props"]!["index"]!)));
    }

    [Theory]
    [InlineData("A1", Book.Text, Book.Text, "IsString")]
    [InlineData("B1", Book.Integer, "42", "IsNumeric")]
    [InlineData("C1", Book.Decimal, "3.25", "IsNumeric")]
    [InlineData("D1", true, "TRUE", "IsBool")]
    [InlineData("H1", Book.Chinese, Book.Chinese, "IsString")]
    public void A_cell_reads_the_value_the_file_stores_its_display_text_no_formula_and_its_engine_type(string a1, object value, string text, string type)
    {
        JsonObject result = Read("--at", $"sheet/Data/cell/{a1}");

        JsonNode cell = Assert.Single(Cli.Objects(result))!;
        Assert.Equal(($"sheet/Data/cell/{a1}", "cell"), ((string?)cell["at"], (string?)cell["kind"]));
        JsonObject props = cell["props"]!.AsObject();
        Cli.Value(value, props["value"]);
        Assert.Equal((text, "", type), ((string?)props["text"], (string?)props["formula"], (string?)props["type"]));
    }

    [Fact]
    public void An_empty_cell_reads_with_no_value_empty_text_and_formula_and_the_null_type()
    {
        JsonObject props = Cell("sheet/Data/cell/G1");

        Assert.False(props.ContainsKey("value"), props.ToJsonString());
        Assert.Equal(("", "", "IsNull"), ((string?)props["text"], (string?)props["formula"], (string?)props["type"]));
    }

    [Fact]
    public void A_date_reads_as_iso_8601_text_with_the_engine_s_display_text_and_the_date_type()
    {
        JsonObject props = Cell("sheet/Data/cell/E1");

        // Book.Write stores 28 September 2026 at midnight in E1.
        Assert.Equal("2026-09-28T00:00:00", (string?)props["value"]);
        Assert.Equal((Book.DisplayText(book, "E1"), "", "IsDateTime"), ((string?)props["text"], (string?)props["formula"], (string?)props["type"]));
    }

    [Fact]
    public void A_formula_reads_without_the_equals_sign_and_with_no_value_because_nothing_calculates_it()
    {
        JsonObject props = Cell("sheet/Data/cell/F1");

        Assert.False(props.ContainsKey("value"), props.ToJsonString());
        Assert.Equal((Book.Formula, Book.DisplayText(book, "F1"), "IsUnknown"), ((string?)props["formula"], (string?)props["text"], (string?)props["type"]));
    }

    [Fact]
    public void A_range_reads_itself_first_then_every_cell_row_by_row_under_its_address()
    {
        const string range = "sheet/Data/range/A1:C2";

        JsonArray objects = Cli.Objects(Read("--at", range));

        string[] cells = ["A1", "B1", "C1", "A2", "B2", "C2"];
        Assert.Equal([range, .. cells.Select(a1 => $"{range}/cell/{a1}")], Cli.Ats(objects));
        Assert.Equal(["range", .. cells.Select(_ => "cell")], objects.Select(o => (string)o!["kind"]!));
        Assert.Equal(Book.Integer, (int)objects[2]!["props"]!["value"]!);
    }

    [Fact]
    public void A_range_counts_its_rows_and_columns()
    {
        JsonNode props = Cli.Objects(Read("--at", "sheet/Data/range/A1:C2"))[0]!["props"]!;

        Assert.Equal((2, 3), ((int)props["rows"]!, (int)props["columns"]!));
    }

    [Fact]
    public void Windows_chained_by_next_and_from_reach_every_object_of_a_range_once()
    {
        const string range = "sheet/Data/range/A1:C3";
        List<string> seen = [];
        string? from = null;
        do
        {
            JsonObject window = from is null ? Read("--at", range, "--limit", "4") : Read("--at", range, "--limit", "4", "--from", from);
            seen.AddRange(Cli.Ats(Cli.Objects(window)));
            from = (string?)window["next"];
        }
        while (from is not null);

        Assert.Equal(Cli.Ats(Cli.Objects(Read("--at", range))), seen);
        Assert.Equal(10, seen.Distinct().Count());
    }

    [Fact]
    public void Kind_cell_keeps_the_cells_of_a_range_and_drops_the_range()
    {
        const string range = "sheet/Data/range/A1:B2";

        JsonArray objects = Cli.Objects(Read("--at", range, "--kind", "cell"));

        Assert.Equal(["A1", "B1", "A2", "B2"], Cli.Ats(objects).Select(at => at[(range.Length + "/cell/".Length)..]));
        Assert.All(objects, o => Assert.Equal("cell", (string?)o!["kind"]));
    }

    [Theory]
    [InlineData("A1:A10001")]
    [InlineData("A1:CW100")]
    public void A_range_of_more_than_ten_thousand_cells_is_refused(string a1)
    {
        Cli.Failure("OPTION_INVALID", 2, "cells", "read", book, "--at", $"sheet/Data/range/{a1}");
    }

    [Fact]
    public void A_range_of_exactly_ten_thousand_cells_is_read()
    {
        JsonObject result = Read("--at", "sheet/Data/range/A1:CV100", "--limit", "1");

        JsonNode range = Assert.Single(Cli.Objects(result))!;
        Assert.Equal((100, 100), ((int)range["props"]!["rows"]!, (int)range["props"]!["columns"]!));
        Assert.Equal("sheet/Data/range/A1:CV100/cell/A1", (string?)result["next"]);
    }

    [Theory]
    [InlineData("sheet/Data/cell/b1")]
    [InlineData("sheet/Data/cell/1B")]
    [InlineData("sheet/Data/cell/A0")]
    [InlineData("sheet/Data/range/A1-C2")]
    [InlineData("sheet/Data/range/C3:A1")]
    [InlineData("sheet/Data/range/A1")]
    public void A_cell_or_range_key_out_of_form_is_an_invalid_option(string at)
    {
        Cli.Failure("OPTION_INVALID", 2, "cells", "read", book, "--at", at);
    }

    [Fact]
    public void A_range_of_one_cell_reads_itself_and_that_cell()
    {
        const string range = "sheet/Data/range/A1:A1";

        JsonArray objects = Cli.Objects(Read("--at", range));

        Assert.Equal([range, $"{range}/cell/A1"], Cli.Ats(objects));
        Assert.Equal((1, 1), ((int)objects[0]!["props"]!["rows"]!, (int)objects[0]!["props"]!["columns"]!));
    }

    [Fact]
    public void From_without_at_starts_the_read_of_the_workbook_at_that_object()
    {
        Assert.Equal(["sheet/My Sheet", @"sheet/Q1\/Q2"], Cli.Ats(Cli.Objects(Read("--from", "sheet/My Sheet"))));
    }

    [Fact]
    public void A_sheet_that_does_not_exist_is_not_found()
    {
        Cli.Failure("ADDRESS_NOT_FOUND", 4, "cells", "read", book, "--at", "sheet/Nope/cell/A1");
    }

    [Theory]
    [InlineData("sheet/My Sheet/cell/A1", "space")]
    [InlineData(@"sheet/Q1\/Q2/cell/A1", "slash")]
    public void A_sheet_whose_name_has_a_space_or_an_escaped_slash_is_reached(string at, string value)
    {
        JsonNode cell = Assert.Single(Cli.Objects(Read("--at", at)))!;

        Assert.Equal(at, (string?)cell["at"]);
        Assert.Equal(value, (string?)cell["props"]!["value"]);
    }
}
