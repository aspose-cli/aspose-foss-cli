using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public sealed class ReadOnlySignatureAcceptanceTests : IDisposable
{
    private const string CertificatePassword = "cert-secret";

    private readonly Workspace workspace = new();
    private readonly PasswordVariable certificatePassword = new(CertificatePassword);
    private readonly string certificate;
    private readonly string input;

    public ReadOnlySignatureAcceptanceTests()
    {
        certificate = workspace.Write("signer.pfx", Certificates.Pfx(CertificatePassword));
        input = Engine.Make(workspace.PathOf("in.pdf"), "Alpha", "Beta");
    }

    public void Dispose()
    {
        certificatePassword.Dispose();
        workspace.Dispose();
    }

    [Fact]
    public void Read_at_page_on_self_referencing_form_pdf_exits_0_with_page_text_in_child_process()
    {
        string file = SelfReferencingFormPdf(workspace.PathOf("loop.pdf"));

        JsonObject result = Expect.Success(RealCli.Run("pdf", "read", file, "--at", "page/1"));

        JsonObject page = Assert.Single(Cli.Objects(result["objects"]));
        Assert.Equal("page/1", (string?)page["at"]);
        Assert.Contains("Safe page text", (string?)page["props"]!["text"]);
        Assert.Empty(SignatureWarnings(result));
    }

    [Fact]
    public void Read_kind_page_on_self_referencing_form_pdf_exits_0_with_page_text_in_child_process()
    {
        string file = SelfReferencingFormPdf(workspace.PathOf("loop.pdf"));

        JsonObject result = Expect.Success(RealCli.Run("pdf", "read", file, "--kind", "page"));

        JsonObject page = Assert.Single(Cli.Objects(result["objects"]));
        Assert.Equal("page/1", (string?)page["at"]);
        Assert.Contains("Safe page text", (string?)page["props"]!["text"]);
        Assert.Empty(SignatureWarnings(result));
    }

    [Fact]
    public void Search_at_page_on_self_referencing_form_pdf_exits_0_with_page_hit_in_child_process()
    {
        string file = SelfReferencingFormPdf(workspace.PathOf("loop.pdf"));

        JsonObject result = Expect.Success(RealCli.Run("pdf", "search", file, "--at", "page/1", "--pattern", "Safe"));

        JsonObject hit = Assert.Single(Cli.Objects(result["hits"]));
        Assert.Equal(("page/1", "text", "Safe"), ((string?)hit["at"], (string?)hit["row"], (string?)hit["text"]));
        Assert.Empty(SignatureWarnings(result));
    }

    [Fact]
    public void Edit_flatten_field_on_signed_signature_field_warns_SIGNATURES_INVALIDATED_once_with_count_1()
    {
        string signed = workspace.PathOf("signed.pdf");
        string output = workspace.PathOf("flat.pdf");
        string signatureAt = (string)Expect.Success(Sign(input, signed, "--rect", "100 100 300 150"))["at"]!;
        string fieldAt = "field/" + signatureAt["signature/".Length..];

        JsonObject result = Expect.Success(Cli.Run(
            "pdf", "edit", signed,
            "--ops", $$$"""{"ops": [{"do": "flatten_field", "args": {"field": {{{Cli.Json(fieldAt)}}}}}]}""",
            "--out", output));

        JsonObject warning = Assert.Single(SignatureWarnings(result));
        Assert.Matches(@"\b1\b", (string?)warning["message"]);
        Assert.Empty(Cli.Objects(Expect.Success(Cli.Run("pdf", "read", output, "--kind", "signature"))["objects"]));
    }

    [Fact]
    public void Edit_deleting_page_holding_visible_signature_warns_SIGNATURES_INVALIDATED_once_with_count_1()
    {
        string signed = workspace.PathOf("signed-p2.pdf");
        string output = workspace.PathOf("deleted.pdf");
        Expect.Success(Sign(input, signed, "--page", "2", "--rect", "100 100 300 150"));

        JsonObject result = Expect.Success(Cli.Run(
            "pdf", "edit", signed,
            "--ops", """{"ops": [{"delete": "page/2"}]}""",
            "--out", output));

        JsonObject warning = Assert.Single(SignatureWarnings(result));
        Assert.Matches(@"\b1\b", (string?)warning["message"]);
        JsonObject doc = Expect.Success(Cli.Run("pdf", "read", output, "--at", "document"))["objects"]![0]!["props"]!.AsObject();
        Assert.Equal(1, (int)doc["pageCount"]!);
    }

    [Fact]
    public void Edit_signed_input_inserting_signed_sources_and_flattening_form_warns_once_with_combined_count()
    {
        string baseSigned = workspace.PathOf("base-signed.pdf");
        Expect.Success(Sign(input, baseSigned, "--rect", "100 100 300 150"));
        string oneSigSource = SignedTimes("src-one.pdf", 1);
        string twoSigSource = SignedTimes("src-two.pdf", 2);
        string output = workspace.PathOf("combined.pdf");

        JsonObject result = Expect.Success(Cli.Run(
            "pdf", "edit", baseSigned,
            "--ops", $$$"""
            {"ops": [
              {"do": "insert_pages", "args": {"source": {{{Cli.Json(oneSigSource)}}}}},
              {"do": "insert_pages", "args": {"source": {{{Cli.Json(twoSigSource)}}}}},
              {"do": "flatten_form"}
            ]}
            """,
            "--out", output));

        JsonObject warning = Assert.Single(SignatureWarnings(result));
        Assert.Matches(@"\b4\b", (string?)warning["message"]);
        Assert.Empty(Cli.Objects(Expect.Success(Cli.Run("pdf", "read", output, "--kind", "signature"))["objects"]));
    }

    [Fact]
    public void Create_inserting_pages_from_signed_source_and_setting_title_warns_once_with_exact_count()
    {
        string twoSigSource = SignedTimes("create-src.pdf", 2);
        string output = workspace.PathOf("created.pdf");

        JsonObject result = Expect.Success(Cli.Run(
            "pdf", "create",
            "--ops", $$$"""
            {"ops": [
              {"do": "insert_pages", "args": {"source": {{{Cli.Json(twoSigSource)}}}}},
              {"set": "document", "props": {"title": "Combined"}}
            ]}
            """,
            "--out", output));

        JsonObject warning = Assert.Single(SignatureWarnings(result));
        Assert.Matches(@"\b2\b", (string?)warning["message"]);
        JsonObject doc = Expect.Success(Cli.Run("pdf", "read", output, "--at", "document"))["objects"]![0]!["props"]!.AsObject();
        Assert.Equal("Combined", (string?)doc["title"]);
    }

    [Fact]
    public void Create_inserting_same_signed_source_twice_and_flattening_counts_each_insertion_without_double_counting_own()
    {
        string oneSigSource = SignedTimes("repeat-src.pdf", 1);
        string output = workspace.PathOf("repeated.pdf");

        JsonObject result = Expect.Success(Cli.Run(
            "pdf", "create",
            "--ops", $$$"""
            {"ops": [
              {"do": "insert_pages", "args": {"source": {{{Cli.Json(oneSigSource)}}}}},
              {"do": "insert_pages", "args": {"source": {{{Cli.Json(oneSigSource)}}}}},
              {"do": "flatten_form"}
            ]}
            """,
            "--out", output));

        JsonObject warning = Assert.Single(SignatureWarnings(result));
        Assert.Matches(@"\b2\b", (string?)warning["message"]);
    }

    [Fact]
    public void Edit_encrypting_a_signed_pdf_still_warns_SIGNATURES_INVALIDATED()
    {
        using var password = new PasswordVariable("lock-secret");
        string signed = workspace.PathOf("signed-encrypt.pdf");
        string output = workspace.PathOf("encrypted.pdf");
        Expect.Success(Sign(input, signed));

        JsonObject result = Expect.Success(Cli.Run(
            "pdf", "edit", signed,
            "--ops", $$$"""{"ops": [{"do": "encrypt", "args": {"passwordEnv": {{{Cli.Json(password.Name)}}}}}]}""",
            "--out", output));

        JsonObject warning = Assert.Single(SignatureWarnings(result));
        Assert.Matches(@"\b1\b", (string?)warning["message"]);
        Assert.True((bool)result["encrypted"]!);
    }

    [Fact]
    public void Read_and_search_on_signed_pdf_produce_no_SIGNATURES_INVALIDATED_warning()
    {
        string signed = workspace.PathOf("signed.pdf");
        Expect.Success(Sign(input, signed));

        JsonObject readAll = Expect.Success(Cli.Run("pdf", "read", signed));
        JsonObject readSig = Expect.Success(Cli.Run("pdf", "read", signed, "--kind", "signature"));
        JsonObject search = Expect.Success(Cli.Run("pdf", "search", signed, "--pattern", "Alpha"));

        Assert.Empty(SignatureWarnings(readAll));
        Assert.Empty(SignatureWarnings(readSig));
        Assert.Empty(SignatureWarnings(search));
        Assert.True((bool)Assert.Single(Cli.Objects(readSig["objects"]))["props"]!["valid"]!);
        Assert.Equal("page/1", (string?)Assert.Single(Cli.Objects(search["hits"]))["at"]);
    }

    private static string SelfReferencingFormPdf(string path) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [5 0 R] >> >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >> /Contents 4 0 R >>")
        .Stream(4, "", "BT /F1 12 Tf 72 700 Td (Safe page text) Tj ET")
        .Object(5, "<< /FT /Tx /T (loop) /Kids [5 0 R] >>")
        .Save(path);

    private CliRun Sign(string file, string output, params string[] more) =>
        Cli.Run(["pdf", "sign", file, "--certificate", certificate, "--certificate-password-env", certificatePassword.Name, .. more, "--out", output]);

    private string SignedTimes(string name, int times)
    {
        string file = Engine.Make(workspace.PathOf("0-" + name), "Source page");
        for (int time = 1; time <= times; time++)
        {
            string signed = workspace.PathOf($"{time}-{name}");
            Expect.Success(Sign(file, signed));
            file = signed;
        }

        return file;
    }

    private static JsonObject[] SignatureWarnings(JsonObject result) =>
        result["warnings"] is JsonArray warnings ? [.. Cli.Objects(warnings).Where(item => (string?)item["code"] == "SIGNATURES_INVALIDATED")] : [];
}
