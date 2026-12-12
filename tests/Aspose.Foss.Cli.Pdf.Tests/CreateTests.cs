using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class CreateTests
{
    [Fact]
    public void Create_without_ops_writes_an_unencrypted_pdf_that_the_engine_opens()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("new.pdf");

        JsonObject result = Expect.Success(Cli.Run("pdf", "create", "--out", target));

        Assert.Equal("pdf", (string?)result["format"]);
        Assert.False((bool)result["encrypted"]!);
        Assert.Empty(result["ops"]!.AsArray());
        Assert.Equal(target, (string?)result["output"]!["path"]);
        Assert.True(Engine.OpensWithoutPassword(target));
    }

    [Fact]
    public void Create_with_ops_applies_them_and_reads_each_back_from_the_saved_file()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("new.pdf");
        const string ops = """
            {"ops": [
              {"set": "document", "props": {"title": "Made here"}},
              {"add": "page", "in": "document", "args": {"width": 300, "height": 400}}
            ]}
            """;

        JsonObject result = Expect.Success(Cli.Run("pdf", "create", "--ops", ops, "--out", target));

        using Document saved = Engine.Open(target);
        Assert.Equal("Made here", saved.Info.Title);
        Assert.Equal((300.0, 400.0), (saved.Pages[saved.Pages.Count].Rect.Width, saved.Pages[saved.Pages.Count].Rect.Height));
        JsonObject[] reports = Cli.Objects(result["ops"]);
        Assert.Equal(2, reports.Length);
        Assert.Equal("document", (string?)reports[0]["at"]);
        Assert.Equal("Made here", (string?)reports[0]["now"]!["title"]);
        Assert.Equal($"page/{saved.Pages.Count}", (string?)reports[1]["at"]);
        Assert.Equal(300.0, (double)reports[1]["now"]!["width"]!);
        Assert.Equal(400.0, (double)reports[1]["now"]!["height"]!);
    }

    // 9007199254740993 has no double of its own; the page would silently get the width next to it.
    [Fact]
    public void A_page_size_written_as_a_whole_number_past_2_to_the_53_is_refused_and_nothing_is_written()
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("new.pdf");
        const string ops = """
            {"ops": [
              {"set": "document", "props": {"title": "Made here"}},
              {"add": "page", "in": "document", "args": {"width": 9007199254740993, "height": 400}}
            ]}
            """;

        JsonObject error = Expect.Failure(Cli.Run("pdf", "create", "--ops", ops, "--out", target), "OPS_INVALID", 4);

        Assert.Equal(1, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(target));
    }

    [Fact]
    public void Create_to_an_extension_other_than_pdf_is_FORMAT_UNSUPPORTED_naming_pdf()
    {
        using var workspace = new Workspace();

        JsonObject error = Expect.Failure(Cli.Run("pdf", "create", "--out", workspace.PathOf("new.docx")), "FORMAT_UNSUPPORTED", 6);

        Assert.Equal([".pdf"], Expect.Strings(error["details"]!["available"]));
        Assert.False(File.Exists(workspace.PathOf("new.docx")));
    }
}
