using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Aspose.Pdf.Security;

namespace Aspose.Foss.Cli.Pdf.Tests;

public sealed class SignTests : IDisposable
{
    private const string CertificatePassword = "cert-secret";

    private readonly Workspace workspace = new();
    private readonly PasswordVariable certificatePassword = new(CertificatePassword);
    private readonly string certificate;
    private readonly string input;

    public SignTests()
    {
        certificate = workspace.Write("signer.pfx", Certificates.Pfx(CertificatePassword));
        input = Engine.Make(workspace.PathOf("in.pdf"), [new PageSpec("Alpha"), new PageSpec("Beta")], also: document => document.Info.Title = "Signed title");
    }

    public void Dispose()
    {
        certificatePassword.Dispose();
        workspace.Dispose();
    }

    [Fact]
    public void Sign_adds_a_signature_that_verifies_and_reads_back_with_the_details_given()
    {
        string output = workspace.PathOf("signed.pdf");

        JsonObject result = Expect.Success(Sign(input, output, "--reason", "Approval", "--location", "Lab", "--contact", "lab@example.invalid"));

        string at = (string)result["at"]!;
        Assert.StartsWith("signature/", at);
        Assert.True(Engine.Verifies(output, at["signature/".Length..]));
        JsonObject props = Read(output, at);
        Assert.True((bool)props["valid"]!);
        Assert.Equal(("Approval", "Lab", "lab@example.invalid"), ((string?)props["reason"], (string?)props["location"], (string?)props["contact"]));
        Assert.Contains("Test Signer", (string?)props["signer"]);
        Assert.Equal(["Alpha", "Beta"], Engine.PageTexts(output));
    }

    [Fact]
    public void A_signature_reads_invalid_once_one_byte_it_signs_changes()
    {
        string output = workspace.PathOf("signed.pdf");
        string at = (string)Expect.Success(Sign(input, output))["at"]!;
        byte[] bytes = File.ReadAllBytes(output);
        int title = RawPdf.IndexOf(bytes, "Signed title"u8);
        Assert.True(title >= 0, "the title must be stored as plain text, so that one of its bytes can be changed");
        bytes[title] = (byte)'Z';
        string tampered = workspace.PathOf("tampered.pdf");
        File.WriteAllBytes(tampered, bytes);

        Assert.True((bool)Read(output, at)["valid"]!);
        Assert.False((bool)Read(tampered, at)["valid"]!);
    }

    [Fact]
    public void Signing_a_signed_document_keeps_the_first_signature_valid_and_reports_the_new_one()
    {
        string once = workspace.PathOf("once.pdf");
        string twice = workspace.PathOf("twice.pdf");
        string first = (string)Expect.Success(Sign(input, once))["at"]!;

        string second = (string)Expect.Success(Sign(once, twice, "--reason", "Second"))["at"]!;

        Assert.NotEqual(first, second);
        JsonObject[] signatures = Cli.Objects(Expect.Success(Cli.Run("pdf", "read", twice, "--kind", "signature"))["objects"]);
        Assert.Equal([first, second], signatures.Select(item => (string)item["at"]!).Order(StringComparer.Ordinal));
        Assert.All(signatures, item => Assert.True((bool)item["props"]!["valid"]!, item.ToJsonString()));
        Assert.Equal("Second", (string?)Read(twice, second)["reason"]);
        Assert.True(Engine.Verifies(twice, first["signature/".Length..]));
    }

    [Fact]
    public void Editing_a_signed_document_succeeds_warns_SIGNATURES_INVALIDATED_and_the_signature_then_reads_invalid()
    {
        string signed = workspace.PathOf("signed.pdf");
        string edited = workspace.PathOf("edited.pdf");
        string at = (string)Expect.Success(Sign(input, signed))["at"]!;

        JsonObject result = Expect.Success(Cli.Run("pdf", "edit", signed, "--ops", """{"ops": [{"set": "document", "props": {"author": "Later"}}]}""", "--out", edited));

        JsonObject warning = Assert.Single(Cli.Objects(result["warnings"]), item => (string?)item["code"] == "SIGNATURES_INVALIDATED");
        Assert.Contains("1", (string?)warning["message"]);
        Assert.False((bool)Read(edited, at)["valid"]!);
        Assert.Equal("Later", (string?)Read(edited, "document")["author"]);
    }

    [Theory]
    [InlineData("missing-name", "")]
    [InlineData("empty-name", "/T ()")]
    public void Editing_a_pdf_with_a_signed_signature_field_that_has_no_name_warns_SIGNATURES_INVALIDATED(string label, string nameEntry)
    {
        string unnamed = new RawPdf()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R] /SigFlags 3 >> >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [4 0 R] >>")
            .Object(4, $"<< /Type /Annot /Subtype /Widget /FT /Sig {nameEntry} /Rect [0 0 0 0] /P 3 0 R /V 5 0 R >>")
            .Object(5, "<< /Type /Sig /Filter /Adobe.PPKLite /SubFilter /adbe.pkcs7.detached /ByteRange [0 10 20 10] /Contents <00> >>")
            .Save(workspace.PathOf($"{label}.pdf"));
        string edited = workspace.PathOf($"{label}-edited.pdf");

        JsonObject result = Expect.Success(Cli.Run("pdf", "edit", unnamed, "--ops", """{"ops": [{"set": "document", "props": {"title": "Updated"}}]}""", "--out", edited));

        JsonObject warning = Assert.Single(SignatureWarnings(result));
        Assert.Matches(@"\b1\b", (string?)warning["message"]);
        Assert.Equal("Updated", (string?)Read(edited, "document")["title"]);
    }

    [Fact]
    public void Flattening_away_the_signature_field_still_warns_SIGNATURES_INVALIDATED()
    {
        string signed = workspace.PathOf("signed.pdf");
        string flat = workspace.PathOf("flat.pdf");
        Expect.Success(Sign(input, signed, "--rect", "100 100 300 150"));

        JsonObject result = Expect.Success(Cli.Run("pdf", "edit", signed, "--ops", """{"ops": [{"do": "flatten_form"}]}""", "--out", flat));

        Assert.Contains(Cli.Objects(result["warnings"]), item => (string?)item["code"] == "SIGNATURES_INVALIDATED");
        Assert.Empty(Cli.Objects(Expect.Success(Cli.Run("pdf", "read", flat, "--kind", "signature"))["objects"]));
    }

    [Fact]
    public void An_edit_of_an_unsigned_document_has_no_signature_warning()
    {
        JsonObject result = Expect.Success(Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"set": "document", "props": {"author": "Later"}}]}""", "--out", workspace.PathOf("edited.pdf")));

        Assert.False(result.ContainsKey("warnings"), result.ToJsonString());
    }

    [Theory]
    [InlineData("edit", 0, new[] { 1 }, 1)]
    [InlineData("edit", 1, new[] { 1 }, 2)]
    [InlineData("edit", 0, new[] { 0 }, 0)]
    [InlineData("create", 0, new[] { 1, 2 }, 3)]
    [InlineData("create", 0, new[] { 0 }, 0)]
    public void Inserting_pages_warns_once_with_the_signatures_of_the_input_and_of_every_source_and_not_without_any(
        string command, int inInput, int[] inSources, int signatures)
    {
        string[] file = command == "edit" ? [SignedTimes("base.pdf", inInput)] : [];
        IEnumerable<string> ops = inSources.Select((times, index) =>
            $$$"""{"do": "insert_pages", "args": {"source": {{{Cli.Json(SignedTimes($"source{index}.pdf", times))}}}}}""");

        JsonObject result = Expect.Success(Cli.Run(
            ["pdf", command, .. file, "--ops", $$"""{"ops": [{{string.Join(", ", ops)}}]}""", "--out", workspace.PathOf("out.pdf")]));

        Assert.Equal(signatures == 0 ? 0 : 1, SignatureWarnings(result).Length);
        Assert.All(SignatureWarnings(result), warning => Assert.Matches($@"\b{signatures}\b", (string?)warning["message"]));
    }

    [Theory]
    [InlineData("merge", 3)]
    [InlineData("split", 2)]
    [InlineData("convert", 2)]
    public void Writing_a_pdf_anew_from_signed_input_warns_once_with_the_number_of_signatures_and_none_stays_valid(string command, int signatures)
    {
        string once = workspace.PathOf("once.pdf");
        string twice = workspace.PathOf("twice.pdf");
        Expect.Success(Sign(input, once));
        Expect.Success(Sign(once, twice));

        JsonObject result = Expect.Success(Rewrite(command, twice, once));

        JsonObject warning = Assert.Single(SignatureWarnings(result));
        Assert.Matches($@"\b{signatures}\b", (string?)warning["message"]);
        JsonObject[] outputs = command == "split" ? Cli.Objects(result["outputs"]) : [result["output"]!.AsObject()];
        Assert.All(outputs, output => Assert.DoesNotContain(
            Cli.Objects(Expect.Success(Cli.Run("pdf", "read", (string)output["path"]!, "--kind", "signature"))["objects"]),
            signature => (bool)signature["props"]!["valid"]!));
    }

    [Theory]
    [InlineData("merge")]
    [InlineData("split")]
    [InlineData("convert")]
    public void Writing_a_pdf_anew_from_input_whose_signature_field_is_not_signed_has_no_signature_warning(string command)
    {
        Assert.Empty(SignatureWarnings(Expect.Success(Rewrite(command, BlankSignatureField(), input))));
    }

    [Theory]
    [InlineData("html", "--out", "out.html")]
    [InlineData("txt", "--out", "out.txt")]
    [InlineData("tiff", "--out", "out.tiff")]
    [InlineData("md", "--out-dir", "out")]
    [InlineData("svg", "--out-dir", "out")]
    public void Converting_a_signed_pdf_to_another_format_has_no_signature_warning(string target, string option, string name)
    {
        string signed = workspace.PathOf("signed.pdf");
        Expect.Success(Sign(input, signed));

        Assert.Empty(SignatureWarnings(Expect.Success(Cli.Run("pdf", "convert", signed, "--to", target, option, workspace.PathOf(name)))));
    }

    [Fact]
    public void Signing_a_signed_document_has_no_signature_warning()
    {
        string once = workspace.PathOf("once.pdf");
        Expect.Success(Sign(input, once));

        Assert.Empty(SignatureWarnings(Expect.Success(Sign(once, workspace.PathOf("twice.pdf")))));
    }

    [Fact]
    public void A_signature_made_by_the_engine_reads_its_signer_date_reason_location_and_contact()
    {
        string signed = Engine.SignWithEngine(input, workspace.PathOf("signed.pdf"), certificate, CertificatePassword, new SignatureOptions
        {
            FieldName = "Approval1",
            Reason = "Reviewed",
            Location = "Office",
            ContactInfo = "office@example.invalid",
            SigningDate = new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc),
        });

        JsonObject props = Read(signed, "signature/Approval1");

        Assert.True((bool)props["valid"]!);
        Assert.Equal(("Reviewed", "Office", "office@example.invalid"), ((string?)props["reason"], (string?)props["location"], (string?)props["contact"]));
        Assert.Contains("Test Signer", (string?)props["signer"]);
        Assert.Equal(new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero), DateTimeOffset.Parse((string)props["date"]!, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void A_signature_field_that_is_not_signed_is_no_signature()
    {
        string blank = BlankSignatureField();

        Assert.Empty(Cli.Objects(Expect.Success(Cli.Run("pdf", "read", blank, "--kind", "signature"))["objects"]));
        Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "read", blank, "--kind", "field"))["objects"]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Signing_a_document_with_a_blank_Signature1_field_uses_Signature2_and_keeps_Signature1_intact(bool visible)
    {
        string blank = BlankSignatureField("Signature1", "Alpha", "Beta");
        string output = workspace.PathOf("signed.pdf");
        string[] placement = visible ? ["--page", "2", "--rect", "100 100 300 150"] : [];

        JsonObject result = Expect.Success(Sign(blank, output, placement));

        Assert.Equal("signature/Signature2", (string?)result["at"]);
        Assert.True((bool)Read(output, "signature/Signature2")["valid"]!);
        Assert.True(Engine.Verifies(output, "Signature2"));
        Assert.Equal(["signature/Signature2"], Cli.Objects(Expect.Success(Cli.Run("pdf", "read", output, "--kind", "signature"))["objects"]).Select(item => (string)item["at"]!));
        Assert.Contains("field/Signature1", Cli.Objects(Expect.Success(Cli.Run("pdf", "read", output, "--kind", "field"))["objects"]).Select(item => (string)item["at"]!));
    }

    [Fact]
    public void Signing_a_document_with_signed_Signature1_and_blank_Signature2_uses_Signature3_and_keeps_both_signed_valid()
    {
        string blank = BlankSignatureField("Signature2", "Alpha", "Beta");
        string once = workspace.PathOf("once.pdf");
        string twice = workspace.PathOf("twice.pdf");
        Assert.Equal("signature/Signature1", (string?)Expect.Success(Sign(blank, once))["at"]);

        string second = (string)Expect.Success(Sign(once, twice, "--page", "2", "--rect", "100 100 300 150"))["at"]!;

        Assert.Equal("signature/Signature3", second);
        JsonObject[] signatures = Cli.Objects(Expect.Success(Cli.Run("pdf", "read", twice, "--kind", "signature"))["objects"]);
        Assert.Equal(["signature/Signature1", "signature/Signature3"], signatures.Select(item => (string)item["at"]!).Order(StringComparer.Ordinal));
        Assert.All(signatures, item => Assert.True((bool)item["props"]!["valid"]!, item.ToJsonString()));
        Assert.True(Engine.Verifies(twice, "Signature1"));
        Assert.True(Engine.Verifies(twice, "Signature3"));
        Assert.Contains("field/Signature2", Cli.Objects(Expect.Success(Cli.Run("pdf", "read", twice, "--kind", "field"))["objects"]).Select(item => (string)item["at"]!));
    }

    [Fact]
    public void Reading_a_document_with_duplicate_blank_and_signed_Signature1_fields_still_lists_the_signed_signature()
    {
        string blank = BlankSignatureField("Signature1", "Alpha", "Beta");
        string duplicate = workspace.PathOf("duplicate.pdf");
        using (var facade = new Aspose.Pdf.Facades.PdfFileSignature())
        {
            facade.BindPdf(blank);
            facade.Sign(2, true, new System.Drawing.Rectangle(100, 100, 200, 50), new Aspose.Pdf.Forms.PKCS7(certificate, CertificatePassword));
            facade.Save(duplicate);
        }

        Assert.Equal(2, Engine.FieldNames(duplicate).Count(name => name == "Signature1"));

        JsonObject listed = Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "read", duplicate, "--kind", "signature"))["objects"]));
        Assert.Equal("signature/Signature1", (string?)listed["at"]);
        Assert.True((bool)listed["props"]!["valid"]!);
        Assert.True((bool)Read(duplicate, "signature/Signature1")["valid"]!);
    }

    [Fact]
    public void Signing_a_document_whose_certification_allows_no_change_is_FEATURE_UNSUPPORTED()
    {
        string certified = Engine.SignWithEngine(input, workspace.PathOf("certified.pdf"), certificate, CertificatePassword, new SignatureOptions
        {
            FieldName = "Author1",
            DocMdpPermissions = (int)Aspose.Pdf.Forms.DocMDPAccessPermissions.NoChanges,
        });
        string output = workspace.PathOf("signed.pdf");

        Expect.Failure(Sign(certified, output), "FEATURE_UNSUPPORTED", 6);

        Assert.False(File.Exists(output));
    }

    [Fact]
    public void Signing_with_a_rect_draws_a_visible_signature_box_there_on_the_page_given()
    {
        string output = workspace.PathOf("signed.pdf");

        Expect.Success(Sign(input, output, "--page", "2", "--rect", "100 100 300 150"));

        JsonObject field = Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "read", output, "--kind", "field"))["objects"]));
        Assert.Equal((2, "100 100 300 150"), ((int)field["props"]!["page"]!, (string?)field["props"]!["rect"]));
    }

    [Fact]
    public void Signing_an_encrypted_document_keeps_its_password()
    {
        using var password = new PasswordVariable("doc-secret");
        string locked = Engine.Make(workspace.PathOf("locked.pdf"), [new PageSpec("Alpha")], password.Value);
        string output = workspace.PathOf("signed.pdf");

        string at = (string)Expect.Success(Sign(locked, output, "--password-env", password.Name))["at"]!;

        Assert.False(Engine.OpensWithoutPassword(output));
        Assert.True(Engine.Verifies(output, at["signature/".Length..], password.Value));
        Assert.True((bool)Expect.Success(Cli.Run("pdf", "read", output, "--at", at, "--password-env", password.Name))["objects"]![0]!["props"]!["valid"]!);
    }

    [Fact]
    public void A_wrong_certificate_password_is_PASSWORD_INVALID_and_writes_nothing()
    {
        using var wrong = new PasswordVariable("not-it");
        string output = workspace.PathOf("signed.pdf");

        Expect.Failure(Cli.Run("pdf", "sign", input, "--certificate", certificate, "--certificate-password-env", wrong.Name, "--out", output), "PASSWORD_INVALID", 3);

        Assert.False(File.Exists(output));
    }

    [Fact]
    public void A_certificate_password_left_out_for_a_protected_certificate_is_PASSWORD_REQUIRED()
    {
        string output = workspace.PathOf("signed.pdf");

        Expect.Failure(Cli.Run("pdf", "sign", input, "--certificate", certificate, "--out", output), "PASSWORD_REQUIRED", 3);

        Assert.False(File.Exists(output));
    }

    [Fact]
    public void A_certificate_without_a_password_signs_without_one()
    {
        string open = workspace.Write("open.p12", Certificates.Pfx(null));
        string output = workspace.PathOf("signed.pdf");

        string at = (string)Expect.Success(Cli.Run("pdf", "sign", input, "--certificate", open, "--out", output))["at"]!;

        Assert.True((bool)Read(output, at)["valid"]!);
    }

    [Fact]
    public void A_certificate_file_that_is_no_certificate_is_FILE_CORRUPT()
    {
        string fake = workspace.Write("fake.pfx", "not a certificate");
        string output = workspace.PathOf("signed.pdf");

        Expect.Failure(Cli.Run("pdf", "sign", input, "--certificate", fake, "--certificate-password-env", certificatePassword.Name, "--out", output), "FILE_CORRUPT", 3);

        Assert.False(File.Exists(output));
    }

    [Fact]
    public void A_page_past_the_end_is_PAGE_NOT_FOUND()
    {
        string output = workspace.PathOf("signed.pdf");

        JsonObject error = Expect.Failure(Sign(input, output, "--page", "3", "--rect", "100 100 300 150"), "PAGE_NOT_FOUND", 4);

        Assert.Equal("3", (string?)error["details"]!["requested"]);
        Assert.Equal(["1", "2"], Expect.Strings(error["details"]!["available"]));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void Signing_page_3_of_a_two_page_pdf_without_rect_is_PAGE_NOT_FOUND_with_available_pages()
    {
        string output = workspace.PathOf("signed.pdf");

        JsonObject error = Expect.Failure(Sign(input, output, "--page", "3"), "PAGE_NOT_FOUND", 4);

        Assert.Equal("3", (string?)error["details"]!["requested"]);
        Assert.Equal(["1", "2"], Expect.Strings(error["details"]!["available"]));
        Assert.False(File.Exists(output));
    }

    [Theory]
    [InlineData("100 100 300")]
    [InlineData("100 100 300 150 5")]
    [InlineData("300 100 100 150")]
    [InlineData("100 150 300 100")]
    [InlineData("100 100 100 150")]
    [InlineData("100.5 100 300 150")]
    [InlineData("a b c d")]
    public void A_rect_that_is_not_four_whole_numbers_with_right_above_left_and_top_above_bottom_is_OPTION_INVALID(string rect)
    {
        string output = workspace.PathOf("signed.pdf");

        Expect.Failure(Sign(input, output, "--rect", rect), "OPTION_INVALID", 2);

        Assert.False(File.Exists(output));
    }

    private CliRun Sign(string file, string output, params string[] more) =>
        Cli.Run(["pdf", "sign", file, "--certificate", certificate, "--certificate-password-env", certificatePassword.Name, .. more, "--out", output]);

    /// <summary>A document of its own that holds this many signatures.</summary>
    private string SignedTimes(string name, int times)
    {
        string file = Engine.Make(workspace.PathOf("0-" + name), "Alpha");
        for (int time = 1; time <= times; time++)
        {
            string signed = workspace.PathOf($"{time}-{name}");
            Expect.Success(Sign(file, signed));
            file = signed;
        }

        return file;
    }

    /// <summary>Writes a new PDF from both files (merge), or from the first one (split into two parts, convert).</summary>
    private CliRun Rewrite(string command, string first, string second) => command switch
    {
        "merge" => Cli.Run("pdf", "merge", first, second, "--out", workspace.PathOf("out.pdf")),
        "split" => Cli.Run("pdf", "split", first, "--pages", "1", "--pages", "1", "--out-dir", workspace.PathOf("parts")),
        _ => Cli.Run("pdf", "convert", first, "--to", "pdf", "--out", workspace.PathOf("out.pdf")),
    };

    private string BlankSignatureField(string name = "Blank", params string[] pages) => Engine.Make(
        workspace.PathOf($"blank-{name}.pdf"),
        (pages.Length == 0 ? ["Alpha"] : pages).Select(text => new PageSpec(text)).ToArray(),
        also: document => new Aspose.Pdf.Forms.FormFieldBuilder(document).AddSignatureField(document.Pages[1], name, new Aspose.Pdf.Rectangle(50, 50, 150, 80)));

    private static JsonObject[] SignatureWarnings(JsonObject result) =>
        result["warnings"] is JsonArray warnings ? [.. Cli.Objects(warnings).Where(item => (string?)item["code"] == "SIGNATURES_INVALIDATED")] : [];

    private static JsonObject Read(string file, string at) =>
        Expect.Success(Cli.Run("pdf", "read", file, "--at", at))["objects"]![0]!["props"]!.AsObject();
}
