using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// A whole number past 2^53 has no double of its own: it is refused rather than stored as its neighbour.
public sealed class WholeNumberTests : IDisposable
{
    // The refused op comes second, so the index it is reported with is not the default.
    private const string First = """{"set": "sheet/Sheet1/cell/A2", "props": {"value": "first"}}""";

    private readonly Workspace workspace = new();
    private readonly string book;

    public WholeNumberTests() => book = workspace.PathOf("book.xlsx");

    public void Dispose() => workspace.Dispose();

    [Theory]
    [InlineData("""{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/A1", "values": [[1, 9007199254740993]]}}""")]
    [InlineData("""{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/A1", "values": [[-9007199254740993]]}}""")]
    [InlineData("""{"set": "sheet/Sheet1/cell/A1", "props": {"value": 9007199254740993}}""")]
    [InlineData("""{"set": "sheet/Sheet1/cell/A1", "props": {"value": -9007199254740993}}""")]
    public void A_whole_number_past_2_to_the_53_is_refused_saying_to_write_it_as_text_and_nothing_is_written(string op)
    {
        JsonObject error = Cli.CreateFails("OPS_INVALID", book, First, op);

        Assert.Equal(1, (int)error["details"]!["index"]!);
        Assert.Contains("text", (string?)error["message"], StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(9007199254740992L)]
    [InlineData(-9007199254740992L)]
    [InlineData(0.1)]
    [InlineData("9007199254740993")]
    public void A_number_a_double_holds_and_text_of_digits_are_written_and_read_back_unchanged(object value)
    {
        string written = JsonSerializer.Serialize(value);

        Cli.Create(book,
            $$$"""{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/A1", "values": [[{{{written}}}]]}}""",
            $$$"""{"set": "sheet/Sheet1/cell/B1", "props": {"value": {{{written}}}}}""");

        Assert.All(new[] { "A1", "B1" }, a1 =>
        {
            JsonObject props = Assert.Single(Cli.Objects(Cli.Success("cells", "read", book, "--at", $"sheet/Sheet1/cell/{a1}")))!["props"]!.AsObject();
            Assert.Equal(value is string ? JsonValueKind.String : JsonValueKind.Number, props["value"]!.GetValueKind());
            Cli.Value(value, props["value"]);
            Assert.Equal(value is string ? "IsString" : "IsNumeric", (string?)props["type"]);
        });
    }
}
