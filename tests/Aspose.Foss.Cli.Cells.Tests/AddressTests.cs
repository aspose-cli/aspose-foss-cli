using System.Text.Json.Nodes;
using Aspose.Cells_FOSS;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

public sealed class AddressTests : IDisposable
{
    private readonly Workspace workspace = new();
    private readonly string book;

    public AddressTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    // One past the largest 32-bit and one past the largest 64-bit integer.
    private static readonly string[] Huge = ["2147483648", "9223372036854775808"];

    // Each kind the rich book names by position, with N for the position.
    private static readonly string[] Ordinal =
    [
        $"sheet/{RichBook.Sheet}/conditionalFormatting/B2:B4/rule/N",
        $"sheet/{RichBook.Sheet}/table/N",
        $"sheet/{RichBook.Sheet}/picture/N",
        $"sheet/{RichBook.Sheet}/shape/N",
        $"sheet/{RichBook.Sheet}/chart/N",
    ];

    public static TheoryData<string> ReadForms => [.. Ordinal.SelectMany(form => Huge.Select(number => form.Replace("/N", "/" + number)))];

    // What makes one object of each kind, the address of another of that kind with N for its position, and a row to set.
    private static readonly (string Make, string Form, string Props)[] Made =
    [
        ("""{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "B2:B9", "type": "Expression", "formula1": "1"}}""",
            "sheet/Sheet1/conditionalFormatting/B2:B9/rule/N", """{"stopIfTrue": true}"""),
        ("""{"add": "table", "in": "sheet/Sheet1", "args": {"area": "C3:D4", "hasHeaders": true}}""", "sheet/Sheet1/table/N", """{"displayName": "T"}"""),
        ("""{"add": "picture", "in": "sheet/Sheet1", "args": {"image": "PNG", "area": "C3:D4"}}""", "sheet/Sheet1/picture/N", """{"name": "P"}"""),
        ("""{"add": "shape", "in": "sheet/Sheet1", "args": {"type": "Heart", "area": "C3:D4"}}""", "sheet/Sheet1/shape/N", """{"name": "S"}"""),
    ];

    public static TheoryData<string, string, string> SetForms =>
        [.. Made.SelectMany(each => Huge.Select(number => (each.Make, each.Form.Replace("/N", "/" + number), each.Props)))];

    [Theory]
    [MemberData(nameof(ReadForms))]
    public void A_position_of_any_length_in_at_is_well_formed_and_not_found(string at)
    {
        string rich = RichBook.Write(workspace.PathOf("rich.xlsx"));

        Cli.Failure("ADDRESS_NOT_FOUND", 4, "cells", "read", rich, "--at", at);
    }

    [Theory]
    [MemberData(nameof(SetForms))]
    public void A_position_of_any_length_in_an_operation_is_well_formed_and_not_found(string make, string at, string props)
    {
        string made = make.Replace("\"PNG\"", System.Text.Json.JsonSerializer.Serialize(Images.SharedPng));

        JsonObject error = Cli.CreateFails("ADDRESS_NOT_FOUND", book, made, $$$"""{"set": "{{{at}}}", "props": {{{props}}}}""");

        Assert.Equal((1, at), ((int)error["details"]!["index"]!, (string?)error["details"]!["at"]));
    }

    [Fact]
    public void A_sheet_named_with_a_line_break_is_reported_at_an_address_that_reads_it_back()
    {
        JsonArray ops = Cli.Create(book,
            """{"add": "sheet", "in": "workbook", "args": {"name": "A\nB"}}""",
            """{"set": "sheet/Sheet1", "props": {"name": "C\nD"}}""");

        Assert.Equal(["sheet/A\nB", "sheet/C\nD"], Cli.Ats(ops));
        Assert.All(ops, op =>
        {
            JsonNode found = Assert.Single(Cli.Objects(Cli.Success("cells", "read", book, "--at", (string)op!["at"]!)))!;
            Assert.Equal((string?)op["at"], (string?)found["at"]);
            Assert.Equal((string?)op["now"]!["name"], (string?)found["props"]!["name"]);
        });
        using var workbook = new Workbook(new MemoryStream(File.ReadAllBytes(book)));
        Assert.Equal(["C\nD", "A\nB"], workbook.Worksheets.Select(sheet => sheet.Name));
    }
}
