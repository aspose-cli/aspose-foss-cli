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

        JsonObject report = Assert.Single(Cli.Objects(Edit(input, output, """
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
        string image = Engine.Png(workspace.PathOf("mark.png"), 40, 20);
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Edit(input, output, $$$"""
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
        Engine.Png(workspace.PathOf("mark.gif"), 4, 4);
        string output = workspace.PathOf("out.pdf");
        string ops = $$$"""
            {"ops": [{"set": "document", "props": {"title": "T"}}, {"do": "stamp_image", "args": {"page": "page/1", "image": {{{Cli.Json(workspace.PathOf(name))}}}}}]}
            """;

        JsonObject error = Cli.Failure(Cli.Run("pdf", "edit", input, "--ops", ops, "--out", output), code, exitCode);

        Assert.Equal(1, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(output));
    }

    private static JsonObject Edit(string input, string output, string ops) =>
        Cli.Success(Cli.Run("pdf", "edit", input, "--ops", ops, "--out", output));
}
