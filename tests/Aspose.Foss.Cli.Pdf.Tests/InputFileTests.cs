using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

// The files an edit reads: its input, the picture stamp_image names and the document insert_pages names.
public class InputFileTests
{
    private static string Ops(string action, string path) => action == "stamp_image"
        ? $$$"""{"ops": [{"set": "document", "props": {"title": "T"}}, {"do": "stamp_image", "args": {"page": "page/1", "image": {{{Cli.Json(path)}}}}}]}"""
        : $$$"""{"ops": [{"set": "document", "props": {"title": "T"}}, {"do": "insert_pages", "args": {"source": {{{Cli.Json(path)}}}}}]}""";

    // No process can pass a NUL on its command line, but an operation document can hold one.
    [Theory]
    [InlineData("stamp_image", "mark.png")]
    [InlineData("insert_pages", "source.pdf")]
    public void A_file_an_operation_names_with_a_NUL_in_its_path_is_OPTION_INVALID_naming_the_operation(string action, string name)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        workspace.Write("mark.png", Png.Red(4, 4));
        Engine.Make(workspace.PathOf("source.pdf"), "Beta");
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Expect.Failure(
            Cli.Run("pdf", "edit", input, "--ops", Ops(action, workspace.PathOf(name + "\0" + Path.GetExtension(name))), "--out", output),
            "OPTION_INVALID",
            2);

        Assert.Equal(1, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(output));
    }

    [Theory]
    [InlineData("in.pdf")]
    [InlineData("mark.png")]
    [InlineData("source.pdf")]
    public void A_file_another_program_holds_open_for_writing_is_FILE_ACCESS_DENIED_in_the_system_s_words(string held)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Only Windows refuses to open a file that another program holds open for writing.");
        }

        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        workspace.Write("mark.png", Png.Red(4, 4));
        Engine.Make(workspace.PathOf("source.pdf"), "Beta");
        string output = workspace.PathOf("out.pdf");
        string ops = held == "source.pdf" ? Ops("insert_pages", workspace.PathOf(held)) : Ops("stamp_image", workspace.PathOf("mark.png"));
        CliRun run;
        using (new FileStream(workspace.PathOf(held), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
        {
            run = Cli.Run("pdf", "edit", input, "--ops", ops, "--out", output);
        }

        JsonObject error = Expect.Failure(run, "FILE_ACCESS_DENIED", 3);
        Assert.False(string.IsNullOrWhiteSpace((string?)error["details"]?["os"]), error.ToJsonString());
        Assert.Equal(held == "in.pdf" ? null : 1, (int?)error["details"]?["index"]);
        Assert.False(File.Exists(output));
    }
}
