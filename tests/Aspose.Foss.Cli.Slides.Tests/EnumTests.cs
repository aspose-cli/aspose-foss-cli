using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

// A declaration is the capability member by member: every member of an enumeration that a settable row offers in
// schema slides/ops is set on the object of its persistence case, and the saved presentation holds that member.
public class EnumTests
{
    public static TheoryData<string, string> RowMembers => [.. Expect.Success(Slides.Run("schema", "slides/ops"))["kinds"]!.AsArray()
        .SelectMany(kind => kind!["rows"]!.AsArray()
            .Where(row => row!["set"] is not null && row["value"]?["enum"] is JsonArray)
            .SelectMany(row => Expect.Strings(row!["value"]!["enum"]).Select(member => ($"{kind!["name"]}.{row!["name"]}", member))))];

    [Theory]
    [MemberData(nameof(RowMembers))]
    public void Every_member_a_settable_row_offers_is_held_by_the_saved_file(string row, string member)
    {
        SetCase item = Assert.Single(PersistenceTests.Cases, item => item.Row == row);
        // A new object can already hold the member, as it holds NotDefined: the case's own value is set first, so the set shows.
        string[] first = (string?)item.Value == member ? []
            : [new JsonObject { ["set"] = item.At, ["props"] = new JsonObject { [row[(row.IndexOf('.') + 1)..]] = item.Value.DeepClone() } }.ToJsonString()];

        PersistenceTests.Table.Check(item with { Value = member, Prepare = [.. item.Prepare, .. first] });
    }
}
