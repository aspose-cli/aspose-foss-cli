using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// The engine writes a chart's data reference into the chart's XML as it is, so an ampersand or a
// less-than sign, most often in a sheet's name, makes a file Excel cannot open.
public sealed class ChartDataTests : IDisposable
{
    private readonly Workspace workspace = new();

    public void Dispose() => workspace.Dispose();

    [Theory]
    [InlineData("R&D")]
    [InlineData("<Plan>")]
    public void A_chart_whose_data_holds_an_ampersand_or_a_less_than_sign_is_FEATURE_UNSUPPORTED_and_writes_nothing(string sheet)
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", workspace.PathOf("book.xlsx"),
            $$$"""{"add": "sheet", "in": "workbook", "args": {"name": "{{{sheet}}}"}}""",
            $$$"""{"do": "write_values", "args": {"cell": "sheet/{{{sheet}}}/cell/B2", "values": [[1], [3], [2]]}}""",
            $$$"""{"add": "chart", "in": "sheet/{{{sheet}}}", "args": {"type": "Line", "data": "'{{{sheet}}}'!$B$2:$B$4", "area": "F2:M18"}}""");

        Assert.Equal(2, (int)error["details"]!["index"]!);
        Assert.Contains("args.data", (string?)error["message"]);
    }

    // XML text cannot hold ]]>. No sheet name holds a bracket, so the data names a sheet that is not there.
    [Fact]
    public void A_chart_whose_data_holds_the_end_of_a_CDATA_section_is_FEATURE_UNSUPPORTED_and_writes_nothing()
    {
        Cli.CreateFails("FEATURE_UNSUPPORTED", workspace.PathOf("book.xlsx"),
            """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/B2", "values": [[1], [3], [2]]}}""",
            """{"add": "chart", "in": "sheet/Sheet1", "args": {"type": "Line", "data": "'Q]]>1'!$B$2:$B$4", "area": "F2:M18"}}""");
    }

    [Fact]
    public void A_chart_is_held_to_its_data_not_to_the_name_of_the_sheet_it_is_drawn_on()
    {
        string book = workspace.PathOf("book.xlsx");

        Cli.Create(book,
            """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/B2", "values": [[1], [3], [2]]}}""",
            """{"add": "sheet", "in": "workbook", "args": {"name": "R&D"}}""",
            """{"add": "chart", "in": "sheet/R&D", "args": {"type": "Line", "data": "Sheet1!$B$2:$B$4", "area": "F2:M18"}}""");

        SavedPackage.AssertWellFormed(book);
    }

    [Fact]
    public void A_chart_with_empty_data_is_OPS_INVALID_and_writes_nothing()
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", workspace.PathOf("book.xlsx"),
            """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/B2", "values": [[1], [3], [2]]}}""",
            """{"add": "chart", "in": "sheet/Sheet1", "args": {"type": "Line", "data": "", "area": "F2:M18"}}""");

        Assert.Equal(1, (int)error["details"]!["index"]!);
    }
}
