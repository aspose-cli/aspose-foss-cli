using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Slides.Foss;

namespace Aspose.Foss.Cli.Slides.Tests;

public class ConvertTests
{
    public static TheoryData<string, string, string> Pairs()
    {
        var pairs = new TheoryData<string, string, string>();
        foreach (string from in new[] { "pptx", "ppsx", "potx" })
        {
            foreach ((string to, string type) in new[] { ("pptx", Deck.PptxType), ("ppsx", Deck.PpsxType), ("potx", Deck.PotxType) })
            {
                pairs.Add(from, to, type);
            }
        }

        return pairs;
    }

    // The engine reads the three formats alike, so only the package's main part tells them apart.
    [Theory]
    [MemberData(nameof(Pairs))]
    public void Convert_writes_the_target_format_with_the_same_slides_and_text(string from, string to, string contentType)
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeRich(workspace.PathOf("deck." + from));
        string output = workspace.PathOf("out." + to);

        JsonObject result = Expect.Success(Slides.Run("slides", "convert", deck, "--to", to, "--out", output));

        Assert.Equal(to, (string?)result["format"]);
        Assert.Equal(output, (string?)result["output"]!["path"]);
        Assert.Equal(new FileInfo(output).Length, (long)result["output"]!["sizeBytes"]!);
        Assert.Equal(contentType, Deck.MainContentType(output));
        Assert.Equal(Content(deck), Content(output));
        Assert.Empty(Deck.DanglingRelationships(output));
    }

    [Fact]
    public void A_target_format_that_is_not_offered_is_refused_with_the_formats_there_are()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));

        JsonObject error = Expect.Failure(Slides.Run("slides", "convert", deck, "--to", "pdf", "--out", workspace.PathOf("out.pdf")), "FORMAT_UNSUPPORTED", 6);

        Assert.Equal("pdf", (string?)error["details"]!["requested"]);
        Assert.Equal(["potx", "ppsx", "pptx"], Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
        Assert.False(File.Exists(workspace.PathOf("out.pdf")));
    }

    [Fact]
    public void An_out_whose_extension_is_not_the_target_s_is_refused_before_anything_is_written()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));

        JsonObject error = Expect.Failure(Slides.Run("slides", "convert", deck, "--to", "potx", "--out", workspace.PathOf("out.pptx")), "FORMAT_UNSUPPORTED", 6);

        Assert.Equal(".pptx", (string?)error["details"]!["requested"]);
        Assert.Equal([".potx"], Expect.Strings(error["details"]!["available"]));
        Assert.False(File.Exists(workspace.PathOf("out.pptx")));
    }

    /// <summary>Each slide's name, its shapes' names and texts, its notes, and the pictures' bytes, as the engine reads them.</summary>
    private static string[] Content(string path)
    {
        using Presentation presentation = Deck.Open(path);
        return
        [
            .. presentation.Slides.SelectMany(slide => Deck.Shapes(slide)
                .Select(shape => $"{slide.Name}/{shape.Name}: {(shape is ITable table
                    ? string.Join('|', table.Rows.AsIEnumerable.SelectMany(row => row.AsIEnumerable).Select(cell => cell.TextFrame?.Text))
                    : Deck.TextOf(shape))}")
                .Append($"{slide.Name} notes: {slide.NotesSlideManager.NotesSlide?.NotesTextFrame.Text}")),
            .. presentation.Images.AsIEnumerable.Select(image => Convert.ToBase64String(image.BinaryData)),
        ];
    }
}
