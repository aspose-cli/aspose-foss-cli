using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// In Excel a table's name and every defined name, whatever its scope, are one set of names, case
// ignored. A workbook where two of them are the same is one Excel repairs, so it is not written; the
// check is made at the save, so the order of the ops that make the clash does not matter.
public sealed class SharedNameTests : IDisposable
{
    private const string Table = "sheet/Sheet1/table/1";
    private const string TableOnTwo = "sheet/Two/table/1";

    private readonly Workspace workspace = new();
    private readonly string book;

    public SharedNameTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    public static TheoryData<string> Clashes =>
    [
        "a workbook name, then the table renamed",
        "the table renamed, then a workbook name",
        "a name of the table's sheet",
        "a name of another sheet",
        "a table of another sheet",
        "the table renamed again later",
    ];

    [Theory]
    [MemberData(nameof(Clashes))]
    public void A_table_named_like_another_name_in_another_case_is_FEATURE_UNSUPPORTED_at_the_table_and_nothing_is_written(string clash)
    {
        JsonObject error = Cli.CreateFails("FEATURE_UNSUPPORTED", book, Ops(clash));

        string?[] tables = clash == "a table of another sheet" ? [Table, TableOnTwo] : [Table];
        Assert.Contains((string?)error["details"]!["at"], tables);
    }

    [Fact]
    public void Tables_and_defined_names_whose_names_all_differ_are_written()
    {
        Cli.Create(book, [AddSheet("Two"), AddName("workbook", "Total"), AddName("sheet/Sheet1", "Local"), .. TableOn("Sheet1"), Rename(Table, "Sales"), .. TableOn("Two"), Rename(TableOnTwo, "Costs")]);

        string[] names = [.. new[] { Table, TableOnTwo }.Select(table => (string)Cli.Objects(Cli.Success("cells", "read", book, "--at", table))[0]!["props"]!["displayName"]!)];
        Assert.Equal(["Sales", "Costs"], names);
    }

    private static string[] Ops(string clash) => clash switch
    {
        "a workbook name, then the table renamed" => [AddName("workbook", "Sales"), .. TableOn("Sheet1"), Rename(Table, "SALES")],
        "the table renamed, then a workbook name" => [.. TableOn("Sheet1"), Rename(Table, "Sales"), AddName("workbook", "sales")],
        "a name of the table's sheet" => [AddName("sheet/Sheet1", "Sales"), .. TableOn("Sheet1"), Rename(Table, "sales")],
        "a name of another sheet" => [AddSheet("Two"), AddName("sheet/Two", "Sales"), .. TableOn("Sheet1"), Rename(Table, "SALES")],
        "a table of another sheet" => [AddSheet("Two"), .. TableOn("Two"), Rename(TableOnTwo, "Sales"), .. TableOn("Sheet1"), Rename(Table, "sales")],
        _ => [AddName("workbook", "Sales"), .. TableOn("Sheet1"), Rename(Table, "Revenue"), Rename(Table, "sAlEs")],
    };

    /// <summary>A header row and a row of data on the sheet, and a table on them.</summary>
    private static string[] TableOn(string sheet) =>
    [
        $$$"""{"do": "write_values", "args": {"cell": "sheet/{{{sheet}}}/cell/B2", "values": [["Region", "Quarter", "Total"], ["East", 1, 2]]}}""",
        $$$"""{"add": "table", "in": "sheet/{{{sheet}}}", "args": {"area": "B2:D3", "hasHeaders": true}}""",
    ];

    private static string Rename(string table, string name) => $$$"""{"set": "{{{table}}}", "props": {"displayName": "{{{name}}}"}}""";

    private static string AddName(string scope, string name) =>
        $$$"""{"add": "name", "in": "{{{scope}}}", "args": {"name": "{{{name}}}", "formula": "Sheet1!$A$1"}}""";

    private static string AddSheet(string name) => $$$"""{"add": "sheet", "in": "workbook", "args": {"name": "{{{name}}}"}}""";
}
