using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

public class CreateTests
{
    public static TheoryData<string, string> Formats => new()
    {
        { "pptx", Deck.PptxType },
        { "ppsx", Deck.PpsxType },
        { "potx", Deck.PotxType },
    };

    [Theory]
    [MemberData(nameof(Formats))]
    public void Create_without_ops_writes_a_presentation_in_the_format_of_the_out_extension(string format, string contentType)
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("new." + format);

        JsonObject result = Slides.Success(Slides.Run("slides", "create", "--out", target));

        Assert.Equal(format, (string?)result["format"]);
        Assert.False((bool)result["encrypted"]!);
        Assert.Equal(target, (string?)result["output"]!["path"]);
        Assert.Equal(contentType, Deck.MainContentType(target));
        Deck.Open(target).Dispose();
    }

    [Theory]
    [MemberData(nameof(Formats))]
    public void Create_with_ops_applies_them_and_reads_each_back_from_the_saved_file(string format, string contentType)
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("new." + format);

        // The engine's new presentation holds one slide; the contract does not say how many create makes.
        JsonObject result = Slides.Success(Slides.Run("slides", "create", "--out", target,
            "--ops", """{"ops": [{"set": "slide/1", "props": {"name": "Named"}}]}"""));

        Assert.Equal(format, (string?)result["format"]);
        Assert.Equal(contentType, Deck.MainContentType(target));
        using Presentation saved = Deck.Open(target);
        Assert.Equal("Named", saved.Slides[0].Name);
        JsonObject named = Slides.Op(result, 0);
        Assert.Equal("slide/1", (string?)named["at"]);
        Assert.Equal("Named", (string?)named["now"]!["name"]);
    }
}
