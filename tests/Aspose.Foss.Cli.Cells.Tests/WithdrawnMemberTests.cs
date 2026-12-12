using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// A member whose file Excel cannot open, or opens as something else, is not offered: schema cells/ops does not list it,
// and an add that names it is refused before anything is written, while the members beside it stay offered.
public sealed class WithdrawnMemberTests : IDisposable
{
    private readonly Workspace workspace = new();

    public void Dispose() => workspace.Dispose();

    [Theory]
    [InlineData("shape", "Cylinder", "Cube", """{"add": "shape", "in": "sheet/Sheet1", "args": {"type": "Cylinder", "area": "B2:C3"}}""")]
    [InlineData("chart", "Contour", "SurfaceWireframe3D", """{"add": "chart", "in": "sheet/Sheet1", "args": {"type": "Contour", "data": "Sheet1!$A$1:$A$3", "area": "D2:H10"}}""")]
    [InlineData("conditionalFormatting", "TimePeriod", "DuplicateValues", """{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "C2:C9", "type": "TimePeriod"}}""")]
    [InlineData("rule", "TimePeriod", "DuplicateValues", """{"add": "rule", "in": "sheet/Sheet1/conditionalFormatting/B2:B9", "args": {"type": "TimePeriod"}}""")]
    public void A_type_Excel_cannot_open_is_not_offered_and_an_add_naming_it_writes_nothing(string add, string withdrawn, string kept, string op)
    {
        const string Data = """{"do": "write_values", "args": {"cell": "sheet/Sheet1/cell/A1", "values": [[1], [2], [3]]}}""";
        const string Format = """{"add": "conditionalFormatting", "in": "sheet/Sheet1", "args": {"area": "B2:B9", "type": "Expression", "formula1": "B2>1"}}""";

        JsonObject error = Cli.CreateFails("OPS_INVALID", workspace.PathOf("book.xlsx"), Data, Format, op);

        Assert.Equal(2, (int)error["details"]!["index"]!);
        Assert.Equal(withdrawn, (string?)error["details"]!["requested"]);
        Assert.Equal(Types(add), Expect.Strings(error["details"]!["available"]));
        string[] offered = Types(add);
        Assert.DoesNotContain(withdrawn, offered);
        Assert.Contains(kept, offered);
    }

    /// <summary>The members schema cells/ops offers for the <c>type</c> argument of this add.</summary>
    private static string[] Types(string add) => Expect.Strings(Cli.Success("schema", "cells/ops")["adds"]!.AsArray()
        .Single(item => (string?)item!["name"] == add)!["args"]!.AsArray()
        .Single(arg => (string?)arg!["name"] == "type")!["value"]!["enum"]);
}
