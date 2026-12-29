using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class PasswordTests
{
    private const string Secret = "open-sesame";

    [Theory]
    [InlineData("read")]
    [InlineData("render")]
    public void An_encrypted_file_without_a_password_is_PASSWORD_REQUIRED(string command)
    {
        using var workspace = new Workspace();
        string file = Engine.Make(workspace.PathOf("locked.pdf"), [new PageSpec("Alpha")], Secret);

        Expect.Failure(Cli.Run(Arguments(command, file, workspace)), "PASSWORD_REQUIRED", 3);
    }

    [Theory]
    [InlineData("read")]
    [InlineData("render")]
    public void An_encrypted_file_with_a_wrong_password_is_PASSWORD_INVALID(string command)
    {
        using var workspace = new Workspace();
        using var wrong = new PasswordVariable("not-the-password");
        string file = Engine.Make(workspace.PathOf("locked.pdf"), [new PageSpec("Alpha")], Secret);

        Expect.Failure(Cli.Run([.. Arguments(command, file, workspace), "--password-env", wrong.Name]), "PASSWORD_INVALID", 3);
    }

    [Fact]
    public void An_encrypted_file_with_the_right_password_is_read_and_reported_encrypted()
    {
        using var workspace = new Workspace();
        using var password = new PasswordVariable(Secret);
        string file = Engine.Make(workspace.PathOf("locked.pdf"), [new PageSpec("Alpha")], Secret);

        JsonObject result = Expect.Success(Cli.Run("pdf", "read", file, "--at", "page/1", "--password-env", password.Name));

        Assert.True((bool)result["encrypted"]!);
        Assert.Contains("Alpha", (string?)Assert.Single(Cli.Objects(result["objects"]))["props"]!["text"]);
    }

    [Fact]
    public void An_encrypted_file_with_the_right_password_is_rendered()
    {
        using var workspace = new Workspace();
        using var password = new PasswordVariable(Secret);
        string file = Engine.Make(workspace.PathOf("locked.pdf"), [new PageSpec("Alpha")], Secret);
        string pages = workspace.PathOf("pages");

        JsonObject result = Expect.Success(Cli.Run("pdf", "render", file, "--to", "png", "--password-env", password.Name, "--out-dir", pages));

        Assert.Equal([1], result["pages"]!.AsArray().Select(page => (int)page!));
        Engine.PngSize(Path.Combine(pages, "page-1.png"));
    }

    [Fact]
    public void The_edit_of_an_encrypted_file_is_saved_encrypted_with_the_same_password()
    {
        using var workspace = new Workspace();
        using var password = new PasswordVariable(Secret);
        string input = Engine.Make(workspace.PathOf("locked.pdf"), [new PageSpec("Alpha")], Secret);
        string output = workspace.PathOf("out.pdf");

        JsonObject result = Expect.Success(Cli.Run(
            "pdf", "edit", input, "--password-env", password.Name, "--ops", """{"ops": [{"set": "document", "props": {"title": "Still locked"}}]}""", "--out", output));

        Assert.True((bool)result["encrypted"]!);
        Assert.False(Engine.OpensWithoutPassword(output));
        using Document saved = Engine.Open(output, Secret);
        Assert.Equal("Still locked", saved.Info.Title);
    }

    [Fact]
    public void Encrypt_uses_AES_256_and_distinguishes_passwords_past_32_bytes()
    {
        const string secret = "12345678901234567890123456789012_SECRET_A";
        const string wrong = "12345678901234567890123456789012_WRONG_BB";
        using var workspace = new Workspace();
        using var rightPassword = new PasswordVariable(secret);
        using var wrongPassword = new PasswordVariable(wrong);
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("encrypted.pdf");

        Cli.Edit(input, output, $$$"""{"ops": [{"do": "encrypt", "args": {"passwordEnv": "{{{rightPassword.Name}}}"}}]}""");

        using (Document saved = Engine.Open(output, secret))
        {
            Assert.Equal(CryptoAlgorithm.AESx256, saved.CryptoAlgorithm);
        }

        JsonObject read = Expect.Success(Cli.Run("pdf", "read", output, "--at", "page/1", "--password-env", rightPassword.Name));
        Assert.Contains("Alpha", (string?)Assert.Single(Cli.Objects(read["objects"]))["props"]!["text"]);
        Expect.Failure(Cli.Run("pdf", "read", output, "--at", "page/1", "--password-env", wrongPassword.Name), "PASSWORD_INVALID", 3);
    }

    [Fact]
    public void Encrypt_uses_AES_256_and_preserves_unicode_passwords()
    {
        const string secret = "秘密密码";
        using var workspace = new Workspace();
        using var rightPassword = new PasswordVariable(secret);
        using var asciiFallback = new PasswordVariable("????");
        using var otherChinese = new PasswordVariable("其他密码");
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string output = workspace.PathOf("encrypted.pdf");

        Cli.Edit(input, output, $$$"""{"ops": [{"do": "encrypt", "args": {"passwordEnv": "{{{rightPassword.Name}}}"}}]}""");

        using (Document saved = Engine.Open(output, secret))
        {
            Assert.Equal(CryptoAlgorithm.AESx256, saved.CryptoAlgorithm);
        }

        JsonObject read = Expect.Success(Cli.Run("pdf", "read", output, "--at", "page/1", "--password-env", rightPassword.Name));
        Assert.Contains("Alpha", (string?)Assert.Single(Cli.Objects(read["objects"]))["props"]!["text"]);
        Expect.Failure(Cli.Run("pdf", "read", output, "--at", "page/1", "--password-env", asciiFallback.Name), "PASSWORD_INVALID", 3);
        Expect.Failure(Cli.Run("pdf", "read", output, "--at", "page/1", "--password-env", otherChinese.Name), "PASSWORD_INVALID", 3);
    }

    private static string[] Arguments(string command, string file, Workspace workspace) => command switch
    {
        "read" => ["pdf", "read", file],
        _ => ["pdf", "render", file, "--to", "png", "--out-dir", workspace.PathOf("pages")],
    };
}
