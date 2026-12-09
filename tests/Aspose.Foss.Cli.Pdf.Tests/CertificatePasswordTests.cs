using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class CertificatePasswordTests
{
    // No password was given, so none was wrong: the caller is told one is needed.
    [Fact]
    public void A_protected_certificate_without_a_password_variable_is_PASSWORD_REQUIRED_and_writes_nothing()
    {
        using var workspace = new Workspace();
        string input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha");
        string certificate = workspace.Write("signer.pfx", Certificates.Pfx("cert-secret"));
        string output = workspace.PathOf("signed.pdf");

        Expect.Failure(Cli.Run("pdf", "sign", input, "--certificate", certificate, "--out", output), "PASSWORD_REQUIRED", 3);

        Assert.False(File.Exists(output));
    }
}
