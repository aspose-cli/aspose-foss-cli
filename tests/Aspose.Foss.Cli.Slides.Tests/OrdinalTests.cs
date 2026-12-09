using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

// Each address of the rich deck that names an object by position, with N for the position. "Title" is
// the first slide's text shape, "Grid" the second slide's table.
public class OrdinalTests
{
    // One past the largest 32-bit and one past the largest 64-bit integer.
    private static readonly string[] Huge = ["2147483648", "9223372036854775808"];

    private static readonly (string Form, string Props)[] Settable =
    [
        ("slide/N", """{"name": "x"}"""),
        ("Title/paragraph/N", """{"alignment": "Right"}"""),
        ("Title/paragraph/1/run/N", """{"fontBold": true}"""),
        ("slide/1/notes/paragraph/N", """{"alignment": "Right"}"""),
        ("Grid/row/N", """{"height": 50}"""),
        ("Grid/column/N", """{"width": 50}"""),
        ("Grid/cell/N/1", """{"text": "x"}"""),
        ("Grid/cell/1/N", """{"text": "x"}"""),
        ("slide/1/comment/N", """{"text": "x"}"""),
        ("section/N", """{"name": "x"}"""),
        ("author/N", """{"name": "x"}"""),
    ];

    public static TheoryData<string> ReadForms => [.. Settable.Select(each => each.Form).Append("image/N").SelectMany(form => Huge.Select(number => form.Replace("N", number)))];

    public static TheoryData<string, string> SetForms => [.. Settable.SelectMany(each => Huge.Select(number => (each.Form.Replace("N", number), each.Props)))];

    private static string Placed(string deck, string address) =>
        address.Replace("Title/", Deck.At(deck, 0, "Title") + "/").Replace("Grid/", Deck.At(deck, 1, "Grid") + "/");

    [Theory]
    [MemberData(nameof(ReadForms))]
    public void A_position_of_any_length_in_at_is_well_formed_and_not_found(string form)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));

        Expect.Failure(Slides.Run("slides", "read", deck, "--at", Placed(deck, form)), "ADDRESS_NOT_FOUND", 4);
    }

    [Theory]
    [MemberData(nameof(SetForms))]
    public void A_position_of_any_length_in_an_operation_is_well_formed_and_not_found(string form, string props)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string at = Placed(deck, form);

        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"),
            $$$"""{"ops": [{"set": "presentation", "props": {"title": "T"}}, {"set": "{{{at}}}", "props": {{{props}}}}]}""", "ADDRESS_NOT_FOUND", 4);

        Assert.Equal((1, at), ((int)error["details"]!["index"]!, (string?)error["details"]!["at"]));
    }
}
