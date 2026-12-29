using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

// Every success satisfies the result schema its command publishes.
public class ResultSchemaTests
{
    private static readonly string[] CommandNames = ["read", "search", "create", "edit", "extract", "convert"];

    public static TheoryData<string> Commands => [.. CommandNames];

    [Fact]
    public void Every_declared_command_is_covered() =>
        PublishedSchema.AssertAllCommandsCovered(Slides.Run, "slides", CommandNames);

    [Theory]
    [MemberData(nameof(Commands))]
    public void A_result_satisfies_the_schema_its_command_publishes(string command)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck.pptx"));
        string output = workspace.PathOf("out.pptx");
        string[] args = command switch
        {
            "read" => ["slides", "read", deck, "--limit", "5"],
            "search" => ["slides", "search", deck, "--pattern", "r", "--limit", "2"],
            "create" => ["slides", "create", "--out", output, "--ops", """{"ops": [{"add": "shape", "in": "slide/1", "args": {"x": 1, "y": 2, "width": 3, "height": 4, "text": "x"}}]}"""],
            "edit" => ["slides", "edit", deck, "--out", output, "--ops", $$$"""
                {"ops": [{"set": "presentation", "props": {"title": "T"}}, {"delete": "slide/3"},
                         {"do": "merge_cells", "args": {"from": "{{{Deck.At(deck, 1, "Grid")}}}/cell/2/1", "to": "{{{Deck.At(deck, 1, "Grid")}}}/cell/3/1"}}]}
                """],
            "extract" => ["slides", "extract", deck, "--what", "images", "--out-dir", workspace.PathOf("images")],
            _ => ["slides", "convert", deck, "--to", "potx", "--out", workspace.PathOf("out.potx")],
        };

        JsonObject result = Expect.Success(Slides.Run(args));

        PublishedSchema.AssertResultSatisfies(Slides.Run, "slides/" + command, result);
        if (command is "read" or "create" or "edit")
        {
            PublishedSchema.AssertPropsSatisfyOps(Slides.Run, "slides", result);
        }

        if (command == "read")
        {
            PublishedSchema.AssertPropsSatisfyOps(Slides.Run, "slides", Expect.Success(Slides.Run("slides", "read", deck, "--limit", "500")));
        }
    }
}
