using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class StampTests
{
    [Fact]
    [Covers("do stamp_text")]
    public void Stamp_text_writes_the_text_on_that_page_only_at_x_y()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Cli.Edit(input, output, """
            {"ops": [{"do": "stamp_text", "args": {"page": "page/2", "text": "DRAFT COPY", "x": 100, "y": 200, "fontSize": 20, "color": "#FF0000"}}]}
            """)["ops"]));

        (int page, Rectangle rect) = Assert.Single(Engine.Find(output, "DRAFT COPY"));
        Assert.Equal(2, page);
        Assert.Equal(100, rect.LLX, 1.0);
        Assert.InRange(rect.LLY, 190, 206);
        Assert.Equal("Alpha", Engine.PageTexts(output)[0]);
        Assert.Equal("page/2", (string?)report["at"]);
        Assert.Contains("DRAFT COPY", (string?)report["now"]!["text"]);
    }

    [Fact]
    [Covers("do stamp_image")]
    public void Stamp_image_draws_the_picture_once_on_that_page_in_the_given_box()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");
        string image = workspace.Write("mark.png", Png.Red(40, 20));
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Cli.Edit(input, output, $$$"""
            {"ops": [{"do": "stamp_image", "args": {"page": "page/1", "image": {{{Cli.Json(image)}}}, "x": 100, "y": 150, "width": 80, "height": 40}}]}
            """)["ops"]));

        Assert.Equal([1, 0], Engine.PicturesPerPage(output));
        using (Document saved = Engine.Open(output))
        {
            var absorber = new ImagePlacementAbsorber();
            absorber.Visit(saved.Pages[1]);
            Rectangle box = Assert.Single(absorber.ImagePlacements).Rectangle;
            Assert.Equal((100.0, 150.0, 180.0, 190.0), (Math.Round(box.LLX), Math.Round(box.LLY), Math.Round(box.URX), Math.Round(box.URY)));
        }

        Assert.Equal(["Alpha", "Beta"], Engine.PageTexts(output));
        Assert.Equal("page/1", (string?)report["at"]);
    }

    [Theory]
    [InlineData("missing.png", "FILE_NOT_FOUND", 3)]
    [InlineData("mark.gif", "FORMAT_UNSUPPORTED", 6)]
    public void An_image_that_cannot_be_taken_is_refused_naming_the_op_and_writes_nothing(string name, string code, int exitCode)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        workspace.Write("mark.gif", Png.Red(4, 4));
        string output = workspace.PathOf("out.pdf");
        string ops = $$$"""
            {"ops": [{"set": "document", "props": {"title": "T"}}, {"do": "stamp_image", "args": {"page": "page/1", "image": {{{Cli.Json(workspace.PathOf(name))}}}}}]}
            """;

        JsonObject error = Expect.Failure(Cli.Run("pdf", "edit", input, "--ops", ops, "--out", output), code, exitCode);

        Assert.Equal(1, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(output));
    }

    [Theory]
    [InlineData("\"fontSize\": 0")]
    [InlineData("\"fontSize\": -10")]
    [InlineData("\"opacity\": -0.1")]
    [InlineData("\"opacity\": 1.5")]
    public void Stamp_text_with_out_of_range_fontSize_or_opacity_is_OPS_INVALID_and_writes_nothing(string extra)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("out.pdf");
        string ops = $$$"""{"ops": [{"do": "stamp_text", "args": {"page": "page/1", "text": "DRAFT", {{{extra}}}}}]}""";

        JsonObject error = Expect.Failure(Cli.Run("pdf", "edit", input, "--ops", ops, "--out", output), "OPS_INVALID", 4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(output));
    }

    [Theory]
    [InlineData("\"width\": 0")]
    [InlineData("\"width\": -10")]
    [InlineData("\"height\": 0")]
    [InlineData("\"height\": -10")]
    public void Stamp_image_with_non_positive_width_or_height_is_OPS_INVALID_and_writes_nothing(string extra)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string image = workspace.Write("mark.png", Png.Red(4, 4));
        string output = workspace.PathOf("out.pdf");
        string ops = $$$"""{"ops": [{"do": "stamp_image", "args": {"page": "page/1", "image": {{{Cli.Json(image)}}}, {{{extra}}}}}]}""";

        JsonObject error = Expect.Failure(Cli.Run("pdf", "edit", input, "--ops", ops, "--out", output), "OPS_INVALID", 4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void Stamp_text_with_null_color_is_OPS_INVALID_and_writes_nothing()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("out.pdf");
        const string Ops = """{"ops": [{"do": "stamp_text", "args": {"page": "page/1", "text": "DRAFT", "color": null}}]}""";

        JsonObject error = Expect.Failure(Cli.Run("pdf", "edit", input, "--ops", Ops, "--out", output), "OPS_INVALID", 4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(output));
    }

    public static TheoryData<string, byte[]> CorruptImages => new()
    {
        { "garbage.png", [0xDE, 0xAD, 0xBE, 0xEF] },
        { "truncated.png", [0x89, 0x50, 0x4E, 0x47] },
        { "garbage.jpg", [0x01, 0x02, 0x03, 0x04] },
        { "truncated.jpg", [0xFF, 0xD8, 0xFF, 0xE0] },
    };

    [Theory]
    [MemberData(nameof(CorruptImages))]
    public void Stamp_image_with_corrupt_bytes_is_FILE_CORRUPT_naming_the_op_and_writes_nothing(string name, byte[] bytes)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string image = workspace.Write(name, bytes);
        string output = workspace.PathOf("out.pdf");
        string ops = $$$"""
            {"ops": [{"set": "document", "props": {"title": "T"}}, {"do": "stamp_image", "args": {"page": "page/1", "image": {{{Cli.Json(image)}}}}}]}
            """;

        JsonObject error = Expect.Failure(Cli.Run("pdf", "edit", input, "--ops", ops, "--out", output), "FILE_CORRUPT", 3);

        Assert.Equal(1, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(output));
        Assert.Empty(Expect.Stages(workspace.Root));
    }
}
