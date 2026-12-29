using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

// A declaration is the capability member by member: every member of an enumeration that a settable row
// or action argument offers in schema pdf/ops is exercised on the real engine and lands in the saved file.
public class EnumTests
{
    public static TheoryData<string, string> RowMembers => [.. PersistenceTests.Table.SettableEnumMembers];

    public static TheoryData<string, string> ActionMembers => [.. PersistenceTests.Table.ActionEnumMembers];

    [Theory]
    [MemberData(nameof(RowMembers))]
    public void Every_member_a_settable_row_offers_is_held_by_the_saved_file(string row, string member)
    {
        SetCase item = Assert.Single(PersistenceTests.Cases, item => item.Row == row);
        // A new page already holds None: set the case's own value first so the change shows.
        string[] first = (string?)item.Value == member ? []
            : [new JsonObject { ["set"] = item.At, ["props"] = new JsonObject { [row[(row.IndexOf('.') + 1)..]] = item.Value.DeepClone() } }.ToJsonString()];

        PersistenceTests.Table.Check(item with { Value = member, Prepare = [.. item.Prepare, .. first] });
    }

    [Theory]
    [MemberData(nameof(ActionMembers))]
    public void Every_member_an_action_argument_offers_lands_in_the_saved_file(string argument, string member)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("out.pdf");
        string arg = argument switch
        {
            "stamp_text.horizontalAlignment" => "horizontalAlignment",
            "stamp_text.verticalAlignment" => "verticalAlignment",
            _ => throw new InvalidOperationException($"no case for the argument {argument}"),
        };

        Cli.Edit(input, output, $$$"""{"ops": [{"do": "stamp_text", "args": {"page": "page/1", "text": "ENUM MARK", "{{{arg}}}": "{{{member}}}"}}]}""");

        Assert.Single(Engine.Find(output, "ENUM MARK"));
    }

    [Fact]
    public void No_add_argument_declares_an_untested_enumeration() =>
        Assert.Empty(PersistenceTests.Table.AddEnumMembers);
}
