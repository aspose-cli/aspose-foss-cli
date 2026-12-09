using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;
using Aspose.Pdf.Facades;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class SplitTests
{
    [Fact]
    public void Each_page_list_makes_one_part_in_the_order_given_holding_exactly_its_pages_ascending()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "One", "Two", "Three", "Four");
        string parts = workspace.PathOf("parts");

        JsonObject result = Expect.Success(Cli.Run("pdf", "split", input, "--pages", "2-3", "--pages", "4,1", "--pages", "2", "--out-dir", parts));

        Assert.Equal(
            [("part-1.pdf", new[] { 2, 3 }), ("part-2.pdf", [1, 4]), ("part-3.pdf", [2])],
            Cli.Objects(result["parts"]).Select(part => ((string)part["file"]!, part["pages"]!.AsArray().Select(page => (int)page!).ToArray())));
        Assert.Equal(["Two", "Three"], Engine.PageTexts(Path.Combine(parts, "part-1.pdf")));
        Assert.Equal(["One", "Four"], Engine.PageTexts(Path.Combine(parts, "part-2.pdf")));
        Assert.Equal(["Two"], Engine.PageTexts(Path.Combine(parts, "part-3.pdf")));
        Assert.Equal(
            ["part-1.pdf", "part-2.pdf", "part-3.pdf"],
            result["outputs"]!.AsArray().Select(output => Path.GetFileName((string)output!["path"]!)));
        Assert.Equal(3, Directory.GetFiles(parts).Length);
    }

    [Fact]
    public void In_the_ordinary_case_a_part_leaves_out_a_picture_that_only_an_unselected_page_shows()
    {
        using var workspace = new Workspace();
        string input = Samples.Noise(workspace.PathOf("in.pdf"));
        string parts = workspace.PathOf("parts");

        Expect.Success(Cli.Run("pdf", "split", input, "--pages", "2", "--pages", "1", "--out-dir", parts));

        string textOnly = Path.Combine(parts, "part-1.pdf");
        string withPicture = Path.Combine(parts, "part-2.pdf");
        Assert.InRange(new FileInfo(textOnly).Length, 0, Samples.NoiseBytes / 10);
        Assert.InRange(new FileInfo(withPicture).Length, Samples.NoiseBytes, long.MaxValue);
        byte[] sample = Samples.NoiseData[1000..1032];
        Assert.True(RawPdf.Streams(withPicture).Any(stream => RawPdf.IndexOf(stream, sample) >= 0), "the part with the picture must hold its bytes where this test looks");
        Assert.DoesNotContain(RawPdf.Streams(textOnly), stream => RawPdf.IndexOf(stream, sample) >= 0);
        Assert.Equal([0], Engine.PicturesPerPage(textOnly));
        Assert.Equal([1], Engine.PicturesPerPage(withPicture));
    }

    // The contract names this case as one where the engine may keep the other page's picture in the
    // file; what a part must still do is show only its page. A future engine that prunes it changes nothing here.
    [Fact]
    public void A_blank_page_sharing_resources_with_a_picture_page_splits_into_a_part_that_shows_only_the_blank_page()
    {
        using var workspace = new Workspace();
        string input = Samples.BlankBesideNoise(workspace.PathOf("in.pdf"));
        string parts = workspace.PathOf("parts");

        Expect.Success(Cli.Run("pdf", "split", input, "--pages", "2", "--out-dir", parts));

        string part = Path.Combine(parts, "part-1.pdf");
        Assert.Equal([""], Engine.PageTexts(part));
        Assert.Equal([0], Engine.PicturesPerPage(part));
    }

    [Fact]
    public void An_encrypted_input_gives_parts_that_open_with_its_password_and_keep_its_restrictions()
    {
        using var workspace = new Workspace();
        using var password = new PasswordVariable("user-secret");
        string input = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("One"), new PageSpec("Two")], also: document =>
            document.Encrypt(password.Value, "owner-secret", DocumentPrivilege.Print, CryptoAlgorithm.AESx256));
        string parts = workspace.PathOf("parts");
        int restrictions;
        using (Document original = Engine.Open(input, password.Value))
        {
            restrictions = original.Permissions;
        }

        Expect.Success(Cli.Run("pdf", "split", input, "--password-env", password.Name, "--pages", "2", "--out-dir", parts));

        string part = Path.Combine(parts, "part-1.pdf");
        Assert.False(Engine.OpensWithoutPassword(part));
        Assert.Equal(["Two"], Engine.PageTexts(part, password.Value));
        using Document saved = Engine.Open(part, password.Value);
        Assert.Equal(restrictions, saved.Permissions);
        Assert.Equal(CryptoAlgorithm.AESx256, saved.CryptoAlgorithm);
        Assert.Throws<InvalidPasswordException>(() => Engine.Open(part, "owner-secret").Dispose());
    }

    [Fact]
    public void An_input_encrypted_with_an_owner_password_alone_gives_parts_that_open_without_one_and_keep_its_restrictions()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("One"), new PageSpec("Two")], also: document =>
            document.Encrypt("", "owner-secret", DocumentPrivilege.Print, CryptoAlgorithm.AESx128));
        string parts = workspace.PathOf("parts");
        int restrictions;
        using (Document original = Engine.Open(input))
        {
            restrictions = original.Permissions;
        }

        Expect.Success(Cli.Run("pdf", "split", input, "--pages", "1", "--out-dir", parts));

        string part = Path.Combine(parts, "part-1.pdf");
        Assert.Equal(["One"], Engine.PageTexts(part));
        using Document saved = Engine.Open(part);
        Assert.True(saved.IsEncrypted);
        Assert.Equal(restrictions, saved.Permissions);
    }

    [Fact]
    public void A_page_past_the_end_is_PAGE_NOT_FOUND_and_publishes_nothing()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "One", "Two");
        string parts = workspace.PathOf("parts");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "split", input, "--pages", "1", "--pages", "2-3", "--out-dir", parts), "PAGE_NOT_FOUND", 4);

        Assert.Equal(("3", "1-2"), ((string?)error["details"]!["requested"], (string?)error["details"]!["available"]));
        Assert.False(Directory.Exists(parts));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void A_malformed_page_list_is_OPTION_INVALID()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "One", "Two");
        string parts = workspace.PathOf("parts");

        Expect.Failure(Cli.Run("pdf", "split", input, "--pages", "1", "--pages", "2-1", "--out-dir", parts), "OPTION_INVALID", 2);

        Assert.False(Directory.Exists(parts));
    }
}
