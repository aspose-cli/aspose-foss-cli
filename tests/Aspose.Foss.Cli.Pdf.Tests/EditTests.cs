using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class EditTests
{
    [Fact]
    public void Set_title_and_author_lands_in_the_saved_file_and_is_read_back()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("out.pdf");

        JsonObject result = Cli.Edit(input, output, """{"ops": [{"set": "document", "props": {"title": "Report", "author": "Bo Chen"}}]}""");

        using Document saved = Engine.Open(output);
        Assert.Equal(("Report", "Bo Chen"), (saved.Info.Title, saved.Info.Author));
        JsonObject report = Assert.Single(Cli.Objects(result["ops"]));
        Assert.Equal("document", (string?)report["at"]);
        Assert.Equal("Report", (string?)report["now"]!["title"]);
        Assert.Equal("Bo Chen", (string?)report["now"]!["author"]);
    }

    [Theory]
    [InlineData("page/1/annotation/1", "contents", "\"Changed note\"")]
    [InlineData("field/name", "value", "\"Bo\"")]
    [InlineData("bookmark/1/bookmark/1", "title", "\"Renamed\"")]
    [InlineData("document", "keywords", "\"changed\"")]
    public void Changing_one_row_leaves_every_other_object_and_row_reading_as_before(string at, string row, string value)
    {
        using var workspace = new Workspace();
        string input = Engine.Rich(workspace.PathOf("in.pdf"));
        string output = workspace.PathOf("out.pdf");

        Cli.Edit(input, output, $$$"""{"ops": [{"set": "{{{at}}}", "props": {"{{{row}}}": {{{value}}}}}]}""");

        JsonObject[] before = Cli.Objects(Expect.Success(Cli.Run("pdf", "read", input))["objects"]);
        JsonObject[] after = Cli.Objects(Expect.Success(Cli.Run("pdf", "read", output))["objects"]);
        JsonObject expected = before.Single(item => (string?)item["at"] == at);
        expected["props"]![row] = JsonNode.Parse(value);
        Assert.Equal(before.Select(item => (string)item["at"]!), after.Select(item => (string)item["at"]!));
        Assert.All(before.Zip(after), pair => Assert.True(JsonNode.DeepEquals(pair.First, pair.Second), $"expected {pair.First.ToJsonString()}{Environment.NewLine}read     {pair.Second.ToJsonString()}"));
        using Document saved = Engine.Open(output);
        Assert.Equal(Engine.AttachmentBytes, saved.EmbeddedFiles[1].GetData());
    }

    [Fact]
    public void Characters_outside_the_basic_plane_are_saved_and_written_as_they_are()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("out.pdf");
        const string title = "𠮷野家 🍜 menu";

        Cli.Edit(input, output, $$$"""{"ops": [{"set": "document", "props": {"title": {{{Cli.Json(title)}}}}}]}""");
        CliRun read = Cli.Run("pdf", "read", output, "--at", "document");

        using Document saved = Engine.Open(output);
        Assert.Equal(title, saved.Info.Title);
        Expect.Success(read);
        Assert.Contains(title, read.Stdout);
        Assert.DoesNotContain("\\u", read.Stdout);
    }

    [Fact]
    public void Set_rotation_lands_in_the_saved_file_and_is_read_back()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");
        string output = workspace.PathOf("out.pdf");

        JsonObject result = Cli.Edit(input, output, """{"ops": [{"set": "page/2", "props": {"rotation": "on180"}}]}""");

        using Document saved = Engine.Open(output);
        Assert.Equal((Rotation.None, Rotation.on180), (saved.Pages[1].Rotate, saved.Pages[2].Rotate));
        JsonObject report = Assert.Single(Cli.Objects(result["ops"]));
        Assert.Equal("page/2", (string?)report["at"]);
        Assert.Equal("on180", (string?)report["now"]!["rotation"]);
    }

    [Theory]
    [InlineData("document", "pageCount", "3")]
    [InlineData("page/1", "width", "100")]
    [InlineData("page/1", "height", "100")]
    [InlineData("page/1", "rect", "\"0 0 100 100\"")]
    [InlineData("page/1", "text", "\"Changed\"")]
    public void Setting_a_read_only_row_is_OPS_INVALID_and_writes_nothing(string at, string row, string value)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Expect.Failure(
            Cli.Run("pdf", "edit", input, "--ops", $$$"""{"ops": [{"set": "{{{at}}}", "props": {"{{{row}}}": {{{value}}}}}]}""", "--out", output),
            "OPS_INVALID",
            4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(output));
    }

    [Fact]
    [Covers("add page in document")]
    public void Add_page_without_a_size_appends_a_blank_page()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");
        string output = workspace.PathOf("out.pdf");

        JsonObject result = Cli.Edit(input, output, """{"ops": [{"add": "page", "in": "document"}]}""");

        Assert.Equal(["Alpha", "Beta", ""], Engine.PageTexts(output));
        Assert.Equal("page/3", (string?)Assert.Single(Cli.Objects(result["ops"]))["at"]);
    }

    [Fact]
    [Covers("add page in document")]
    public void Add_page_with_a_size_appends_a_page_of_that_size()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("out.pdf");

        JsonObject result = Cli.Edit(input, output, """{"ops": [{"add": "page", "in": "document", "args": {"width": 250.5, "height": 500}}]}""");

        using Document saved = Engine.Open(output);
        Assert.Equal(2, saved.Pages.Count);
        Assert.Equal((250.5, 500.0), (saved.Pages[2].Rect.Width, saved.Pages[2].Rect.Height));
        JsonObject report = Assert.Single(Cli.Objects(result["ops"]));
        Assert.Equal("page/2", (string?)report["at"]);
        Assert.Equal(250.5, (double)report["now"]!["width"]!);
        Assert.Equal(500.0, (double)report["now"]!["height"]!);
    }

    [Theory]
    [InlineData(-100, 500)]
    [InlineData(0, 500)]
    [InlineData(500, -100)]
    [InlineData(500, 0)]
    public void Add_page_with_non_positive_width_or_height_is_OPS_INVALID_and_writes_nothing(double width, double height)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("out.pdf");
        string ops = new JsonObject
        {
            ["ops"] = new JsonArray(new JsonObject
            {
                ["add"] = "page",
                ["in"] = "document",
                ["args"] = new JsonObject { ["width"] = width, ["height"] = height },
            }),
        }.ToJsonString();

        JsonObject error = Expect.Failure(Cli.Run("pdf", "edit", input, "--ops", ops, "--out", output), "OPS_INVALID", 4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void Add_link_with_whitespace_inside_a_rect_token_is_OPS_INVALID_and_writes_nothing()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("out.pdf");
        string ops = $$$"""{"ops": [{"add": "link", "in": "page/1", "args": {"rect": {{{Cli.Json("10\t 20\n 30 40")}}}, "uri": "https://example.invalid/"}}]}""";

        JsonObject error = Expect.Failure(Cli.Run("pdf", "edit", input, "--ops", ops, "--out", output), "OPS_INVALID", 4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(output));
    }

    [Fact]
    [Covers("delete page")]
    public void Delete_page_removes_it_and_reports_its_address_with_no_rows()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");
        string output = workspace.PathOf("out.pdf");

        JsonObject result = Cli.Edit(input, output, """{"ops": [{"delete": "page/1"}]}""");

        Assert.Equal(["Beta"], Engine.PageTexts(output));
        JsonObject report = Assert.Single(Cli.Objects(result["ops"]));
        Assert.Equal("page/1", (string?)report["at"]);
        Assert.False(report.ContainsKey("now"));
    }

    [Fact]
    public void The_read_back_gives_each_object_its_address_after_the_whole_batch()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");
        string output = workspace.PathOf("out.pdf");

        // The added page is page/3 when it is added and page/2 once page/1 is gone.
        JsonObject result = Cli.Edit(input, output, """
            {"ops": [{"add": "page", "in": "document", "args": {"width": 200, "height": 200}}, {"delete": "page/1"}]}
            """);

        JsonObject[] reports = Cli.Objects(result["ops"]);
        Assert.Equal("page/2", (string?)reports[0]["at"]);
        Assert.Equal(200.0, (double)reports[0]["now"]!["width"]!);
        Assert.Equal("page/1", (string?)reports[1]["at"]);
        Assert.False(reports[1].ContainsKey("now"));
        using Document saved = Engine.Open(output);
        Assert.Equal(200.0, saved.Pages[2].Rect.Width);
    }

    [Fact]
    [Covers("do add_text")]
    public void Add_text_writes_text_that_is_found_on_that_page_only()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");
        string output = workspace.PathOf("out.pdf");

        JsonObject result = Cli.Edit(input, output, """
            {"ops": [{"do": "add_text", "args": {"page": "page/2", "text": "Zebra crossing", "x": 100, "y": 300}}]}
            """);

        Assert.Equal([2], Engine.Find(output, "Zebra crossing").Select(hit => hit.Page));
        JsonObject report = Assert.Single(Cli.Objects(result["ops"]));
        Assert.Equal("page/2", (string?)report["at"]);
        Assert.Contains("Zebra crossing", (string?)report["now"]!["text"]);
        Assert.False(report.ContainsKey("returned"));
    }

    [Theory]
    [InlineData("page")]
    [InlineData("text")]
    [InlineData("x")]
    [InlineData("y")]
    public void Add_text_without_one_of_its_four_arguments_is_OPS_INVALID_and_writes_nothing(string missing)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("out.pdf");
        var args = new JsonObject { ["page"] = "page/1", ["text"] = "Zebra", ["x"] = 100, ["y"] = 300 };
        args.Remove(missing);
        var ops = new JsonObject { ["ops"] = new JsonArray(new JsonObject { ["do"] = "add_text", ["args"] = args }) };

        JsonObject error = Expect.Failure(Cli.Run("pdf", "edit", input, "--ops", ops.ToJsonString(), "--out", output), "OPS_INVALID", 4);

        Assert.Equal(0, (int)error["details"]!["index"]!);
        Assert.False(File.Exists(output));
    }

    [Fact]
    [Covers("do insert_pages")]
    public void Insert_pages_appends_every_page_of_the_source_and_returns_how_many()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string source = Engine.Make(workspace.PathOf("source.pdf"), "Second one", "Second two");
        string output = workspace.PathOf("out.pdf");

        JsonObject result = Cli.Edit(input, output, $$$"""{"ops": [{"do": "insert_pages", "args": {"source": {{{Cli.Json(source)}}}}}]}""");

        Assert.Equal(["Alpha", "Second one", "Second two"], Engine.PageTexts(output));
        Assert.Equal(2, (int)Assert.Single(Cli.Objects(result["ops"]))["returned"]!);
    }

    [Fact]
    public void Insert_pages_opens_an_encrypted_source_with_its_password_variable()
    {
        using var workspace = new Workspace();
        using var password = new PasswordVariable("source-secret");
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string source = Engine.Make(workspace.PathOf("source.pdf"), [new PageSpec("Locked page")], password.Value);
        string output = workspace.PathOf("out.pdf");

        JsonObject result = Cli.Edit(input, output, $$$"""
            {"ops": [{"do": "insert_pages", "args": {"source": {{{Cli.Json(source)}}}, "sourcePasswordEnv": "{{{password.Name}}}"}}]}
            """);

        Assert.Equal(["Alpha", "Locked page"], Engine.PageTexts(output));
        Assert.Equal(1, (int)Assert.Single(Cli.Objects(result["ops"]))["returned"]!);
    }

    [Fact]
    public void Insert_pages_from_an_encrypted_source_without_its_password_is_PASSWORD_REQUIRED()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string source = Engine.Make(workspace.PathOf("source.pdf"), [new PageSpec("Locked page")], "source-secret");
        string output = workspace.PathOf("out.pdf");

        Expect.Failure(
            Cli.Run("pdf", "edit", input, "--ops", $$$"""{"ops": [{"do": "insert_pages", "args": {"source": {{{Cli.Json(source)}}}}}]}""", "--out", output),
            "PASSWORD_REQUIRED",
            3);
        Assert.False(File.Exists(output));
    }

    [Fact]
    [Covers("do encrypt")]
    public void Encrypt_saves_the_output_so_that_it_opens_only_with_that_password()
    {
        using var workspace = new Workspace();
        using var password = new PasswordVariable("new-secret");
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("out.pdf");

        JsonObject result = Cli.Edit(input, output, $$$"""{"ops": [{"do": "encrypt", "args": {"passwordEnv": "{{{password.Name}}}"}}]}""");

        Assert.True((bool)result["encrypted"]!);
        Assert.False(Engine.OpensWithoutPassword(output));
        Assert.Equal(["Alpha"], Engine.PageTexts(output, password.Value));
    }

    [Fact]
    [Covers("do decrypt")]
    public void Decrypt_saves_the_output_without_encryption()
    {
        using var workspace = new Workspace();
        using var password = new PasswordVariable("old-secret");
        string input = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Alpha")], password.Value);
        string output = workspace.PathOf("out.pdf");

        JsonObject result = Expect.Success(Cli.Run(
            "pdf", "edit", input, "--password-env", password.Name, "--ops", """{"ops": [{"do": "decrypt"}]}""", "--out", output));

        Assert.False((bool)result["encrypted"]!);
        Assert.True(Engine.OpensWithoutPassword(output));
        using Document saved = Engine.Open(output);
        Assert.False(saved.IsEncrypted);
        Assert.Equal(["Alpha"], Engine.PageTexts(output));
    }

    [Theory]
    [InlineData("""{"set": "document", "props": {"producer": "x"}}""", "producer", "author,creator,keywords,subject,title")]
    [InlineData("""{"set": "page/1", "props": {"color": "x"}}""", "color", "rotation")]
    [InlineData("""{"add": "image", "in": "page/1"}""", "image", "bookmark,link,page")]
    [InlineData("""{"do": "redact", "args": {}}""", "redact", "add_text,decrypt,encrypt,flatten_field,flatten_form,insert_pages,redact_area,stamp_image,stamp_text")]
    public void An_unknown_row_add_or_action_is_OPS_INVALID_naming_what_is_available(string op, string requested, string available)
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "edit", input, "--ops", $$$"""{"ops": [{{{op}}}]}""", "--out", output), "OPS_INVALID", 4);

        JsonNode details = error["details"]!;
        Assert.Equal(0, (int)details["index"]!);
        Assert.Equal(requested, (string?)details["requested"]);
        Assert.Equal(available.Split(','), Expect.Strings(details["available"]).Distinct().Order(StringComparer.Ordinal));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void A_failed_edit_leaves_an_existing_out_target_byte_identical()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");
        string target = Engine.Make(workspace.PathOf("target.pdf"), "Old content");
        byte[] before = File.ReadAllBytes(target);

        JsonObject error = Expect.Failure(
            Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"set": "document", "props": {"title": "New"}}, {"delete": "page/9"}]}""", "--out", target, "--overwrite"),
            "ADDRESS_NOT_FOUND",
            4);

        Assert.Equal(1, (int)error["details"]!["index"]!);
        Assert.Equal("page/9", (string?)error["details"]!["at"]);
        Assert.Equal(before, File.ReadAllBytes(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }
}
