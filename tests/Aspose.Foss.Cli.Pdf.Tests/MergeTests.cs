using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class MergeTests
{
    [Fact]
    public void Merge_joins_the_files_in_the_order_given()
    {
        using var workspace = new Workspace();
        string first = Engine.Make(workspace.PathOf("a.pdf"), "A one", "A two");
        string second = Engine.Make(workspace.PathOf("b.pdf"), "B one");
        string third = Engine.Make(workspace.PathOf("c.pdf"), "C one");
        string target = workspace.PathOf("merged.pdf");

        JsonObject result = Expect.Success(Cli.Run("pdf", "merge", third, first, second, "--out", target));

        Assert.Equal(4, (int)result["pageCount"]!);
        Assert.Equal(target, (string?)result["output"]!["path"]);
        Assert.Equal(["C one", "A one", "A two", "B one"], Engine.PageTexts(target));
    }

    [Fact]
    public void Merge_onto_an_existing_file_without_overwrite_is_OUTPUT_EXISTS_and_leaves_it_byte_identical()
    {
        using var workspace = new Workspace();
        string first = Engine.Make(workspace.PathOf("a.pdf"), "A one");
        string second = Engine.Make(workspace.PathOf("b.pdf"), "B one");
        string target = Engine.Make(workspace.PathOf("merged.pdf"), "Old content");
        byte[] before = File.ReadAllBytes(target);

        Expect.Failure(Cli.Run("pdf", "merge", first, second, "--out", target), "OUTPUT_EXISTS", 5);

        Assert.Equal(before, File.ReadAllBytes(target));
    }

    [Fact]
    public void Merge_onto_an_existing_file_with_overwrite_replaces_it()
    {
        using var workspace = new Workspace();
        string first = Engine.Make(workspace.PathOf("a.pdf"), "A one");
        string second = Engine.Make(workspace.PathOf("b.pdf"), "B one");
        string target = Engine.Make(workspace.PathOf("merged.pdf"), "Old content");

        Expect.Success(Cli.Run("pdf", "merge", first, second, "--out", target, "--overwrite"));

        Assert.Equal(["A one", "B one"], Engine.PageTexts(target));
    }

    [Fact]
    public void Merge_of_a_single_file_writes_that_files_pages()
    {
        using var workspace = new Workspace();
        string only = Engine.Make(workspace.PathOf("a.pdf"), "A one", "A two");
        string target = workspace.PathOf("merged.pdf");

        JsonObject result = Expect.Success(Cli.Run("pdf", "merge", only, "--out", target));

        Assert.Equal(2, (int)result["pageCount"]!);
        Assert.Equal(["A one", "A two"], Engine.PageTexts(target));
    }

    [Fact]
    public void Merge_to_an_out_that_is_not_pdf_is_FORMAT_UNSUPPORTED_and_writes_nothing()
    {
        using var workspace = new Workspace();
        string first = Engine.Make(workspace.PathOf("a.pdf"), "A one");
        string second = Engine.Make(workspace.PathOf("b.pdf"), "B one");
        string target = workspace.PathOf("merged.png");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "merge", first, second, "--out", target), "FORMAT_UNSUPPORTED", 6);

        Assert.Equal(".png", (string?)error["details"]!["requested"]);
        Assert.Equal([".pdf"], Expect.Strings(error["details"]!["available"]));
        Assert.False(File.Exists(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void Merge_of_an_encrypted_input_is_PASSWORD_REQUIRED_and_writes_nothing()
    {
        using var workspace = new Workspace();
        string first = Engine.Make(workspace.PathOf("a.pdf"), "A one");
        string locked = Engine.Make(workspace.PathOf("locked.pdf"), [new PageSpec("Locked")], "secret");
        string target = workspace.PathOf("merged.pdf");

        Expect.Failure(Cli.Run("pdf", "merge", first, locked, "--out", target), "PASSWORD_REQUIRED", 3);

        Assert.False(File.Exists(target));
    }
}
