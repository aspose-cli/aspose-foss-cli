using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class ChoiceSelectionAcceptanceTests
{
    private const int MultiSelect = 1 << 21;
    private const int Combo = 1 << 17;

    [Theory]
    [InlineData(MultiSelect)]
    [InlineData(Combo)]
    public void Choice_field_without_V_reads_empty_value_and_empty_selectedValues(int flags)
    {
        using var workspace = new Workspace();
        string file = Picks(workspace.PathOf("empty.pdf"), selection: "", flags: flags);

        JsonObject props = ReadField(file, "field/picks");

        Assert.Equal("", (string?)props["value"]);
        Assert.Empty(Expect.Strings(props["selectedValues"]));
    }

    [Fact]
    public void Choice_field_with_empty_string_option_selected_reads_single_empty_value_and_search_emits_no_bogus_hit()
    {
        using var workspace = new Workspace();
        string file = Picks(workspace.PathOf("empty-opt.pdf"), "/V () /I [0]", "[[() (Please select)] [(A) (A)]]", Combo);

        JsonObject props = ReadField(file, "field/picks");

        Assert.Equal("", (string?)props["value"]);
        Assert.Equal([""], Expect.Strings(props["selectedValues"]));

        JsonObject[] wildcardHits = Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--at", "field/picks", "--pattern", ".*", "--regex"))["hits"]);
        JsonObject[] emptyAnchorHits = Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--at", "field/picks", "--pattern", "^$", "--regex"))["hits"]);
        JsonObject[] displayHits = Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--at", "field/picks", "--pattern", "Please"))["hits"]);
        Assert.DoesNotContain(wildcardHits, hit => (string?)hit["row"] == "selectedValues");
        Assert.DoesNotContain(emptyAnchorHits, hit => (string?)hit["row"] == "selectedValues");
        Assert.Empty(displayHits);
    }

    [Fact]
    public void Single_item_array_selection_reads_selectedValues_and_search_hits_without_offset()
    {
        using var workspace = new Workspace();
        string file = Picks(workspace.PathOf("single-array.pdf"), "/V [(Banana)] /I [1]");

        JsonObject props = ReadField(file, "field/picks");

        Assert.Equal("", (string?)props["value"]);
        Assert.Equal(["Banana"], Expect.Strings(props["selectedValues"]));

        JsonObject hit = Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "Banana"))["hits"]));
        Assert.Equal(("field/picks", "selectedValues", "Banana"), ((string?)hit["at"], (string?)hit["row"], (string?)hit["text"]));
        Assert.False(hit.ContainsKey("offset"), hit.ToJsonString());
    }

    [Fact]
    public void Multi_item_array_selection_reads_and_searches_literal_case_insensitive_match_case_and_regex()
    {
        using var workspace = new Workspace();
        string file = Picks(workspace.PathOf("multi-array.pdf"), "/V [(Apple) (Banana)] /I [0 1]");

        JsonObject props = ReadField(file, "field/picks");

        Assert.Equal("", (string?)props["value"]);
        Assert.Equal(["Apple", "Banana"], Expect.Strings(props["selectedValues"]));

        JsonObject appleHit = Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "Apple"))["hits"]));
        Assert.Equal(("field/picks", "selectedValues", "Apple"), ((string?)appleHit["at"], (string?)appleHit["row"], (string?)appleHit["text"]));
        Assert.False(appleHit.ContainsKey("offset"), appleHit.ToJsonString());

        JsonObject foldedHit = Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "banana"))["hits"]));
        Assert.Equal(("field/picks", "selectedValues", "Banana"), ((string?)foldedHit["at"], (string?)foldedHit["row"], (string?)foldedHit["text"]));
        Assert.False(foldedHit.ContainsKey("offset"), foldedHit.ToJsonString());

        Assert.Empty(Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "banana", "--match-case"))["hits"]));
        JsonObject exactCaseHit = Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "Banana", "--match-case"))["hits"]));
        Assert.Equal(("field/picks", "selectedValues", "Banana"), ((string?)exactCaseHit["at"], (string?)exactCaseHit["row"], (string?)exactCaseHit["text"]));
        Assert.False(exactCaseHit.ContainsKey("offset"), exactCaseHit.ToJsonString());

        JsonObject[] regexHits = Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "^(Apple|Banana)$", "--regex"))["hits"]);
        Assert.Equal(
            [("field/picks", "selectedValues", "Apple"), ("field/picks", "selectedValues", "Banana")],
            regexHits.Select(hit => ((string?)hit["at"], (string?)hit["row"], (string?)hit["text"])));
        Assert.All(regexHits, hit => Assert.False(hit.ContainsKey("offset"), hit.ToJsonString()));
        Assert.Empty(Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--pattern", "Cherry"))["hits"]));
    }

    [Theory]
    [InlineData("/V (Banana) /I [1]", MultiSelect)]
    [InlineData("/V (Banana)", Combo)]
    public void Scalar_choice_reads_and_searches_both_value_and_selectedValues(string selection, int flags)
    {
        using var workspace = new Workspace();
        string file = Picks(workspace.PathOf("scalar.pdf"), selection, flags: flags);

        JsonObject props = ReadField(file, "field/picks");

        Assert.Equal("Banana", (string?)props["value"]);
        Assert.Equal(["Banana"], Expect.Strings(props["selectedValues"]));

        // Both value and selectedValues declare searched: true, so scalar selections report one hit per row.
        JsonObject[] hits = Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--at", "field/picks", "--pattern", "Banana"))["hits"]);
        Assert.Equal(
            [("field/picks", "value", "Banana", 0), ("field/picks", "selectedValues", "Banana", (int?)null)],
            hits.Select(hit => ((string?)hit["at"], (string?)hit["row"], (string?)hit["text"], (int?)hit["offset"])));
    }

    [Fact]
    public void Radio_group_reads_and_searches_selectedValues()
    {
        using var workspace = new Workspace();
        string file = Samples.Fields(workspace.PathOf("fields.pdf"));

        JsonObject props = ReadField(file, "field/size");

        Assert.Equal("S", (string?)props["value"]);
        Assert.Equal(["S"], Expect.Strings(props["selectedValues"]));

        JsonObject[] hits = Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--at", "field/size", "--pattern", "S"))["hits"]);
        Assert.Equal(
            [("field/size", "value", "S", 0), ("field/size", "selectedValues", "S", (int?)null)],
            hits.Select(hit => ((string?)hit["at"], (string?)hit["row"], (string?)hit["text"], (int?)hit["offset"])));
    }

    [Fact]
    public void Export_values_distinct_from_display_text_read_and_search_by_export_value()
    {
        using var workspace = new Workspace();
        string file = Picks(workspace.PathOf("pairs.pdf"), "/V [(A) (B)]", "[[(A) (Apple)] [(B) (Banana)]]");

        JsonObject props = ReadField(file, "field/picks");

        Assert.Equal(["A", "B"], Expect.Strings(props["options"]));
        Assert.Equal(["A", "B"], Expect.Strings(props["selectedValues"]));

        JsonObject hit = Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "search", file, "--at", "field/picks", "--pattern", "A"))["hits"]));
        Assert.Equal(("field/picks", "selectedValues", "A"), ((string?)hit["at"], (string?)hit["row"], (string?)hit["text"]));
        Assert.False(hit.ContainsKey("offset"), hit.ToJsonString());
    }

    [Fact]
    public void Indirect_option_values_read_selectedValues()
    {
        using var workspace = new Workspace();
        string file = Picks(workspace.PathOf("indirect.pdf"), "/V [(A) (B)]", "[[6 0 R (Apple)] [7 0 R (Banana)]]");

        JsonObject props = ReadField(file, "field/picks");

        Assert.Equal(["A", "B"], Expect.Strings(props["selectedValues"]));
    }

    [Fact]
    public void Editing_readOnly_on_multi_select_field_preserves_selectedValues_in_readback_and_on_reopen()
    {
        using var workspace = new Workspace();
        string input = Picks(workspace.PathOf("in.pdf"), "/V [(Apple) (Banana)] /I [0 1]");
        string output = workspace.PathOf("out.pdf");

        JsonObject report = Assert.Single(Cli.Objects(Cli.Edit(input, output, """{"ops": [{"set": "field/picks", "props": {"readOnly": true}}]}""")["ops"]));

        Assert.True((bool)report["now"]!["readOnly"]!);
        Assert.Equal(["Apple", "Banana"], Expect.Strings(report["now"]!["selectedValues"]));

        JsonObject reopened = ReadField(output, "field/picks");
        Assert.True((bool)reopened["readOnly"]!);
        Assert.Equal(["Apple", "Banana"], Expect.Strings(reopened["selectedValues"]));
    }

    [Fact]
    public void Setting_read_only_selectedValues_is_refused_with_OPS_INVALID_and_leaves_output_untouched()
    {
        using var workspace = new Workspace();
        string input = Picks(workspace.PathOf("in.pdf"), "/V [(Apple) (Banana)] /I [0 1]");
        string output = workspace.PathOf("out.pdf");

        JsonObject error = Expect.Failure(
            Cli.Run("pdf", "edit", input, "--ops", """{"ops": [{"set": "field/picks", "props": {"selectedValues": ["Apple"]}}]}""", "--out", output),
            "OPS_INVALID",
            4);

        Assert.Equal("selectedValues", (string?)error["details"]!["requested"]);
        Assert.False(File.Exists(output));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Fact]
    public void Non_choice_fields_omit_selectedValues_while_choice_field_includes_it()
    {
        using var workspace = new Workspace();
        string file = Engine.Rich(workspace.PathOf("rich.pdf"));

        Dictionary<string, JsonObject> fields = Cli.Objects(Expect.Success(Cli.Run("pdf", "read", file, "--kind", "field"))["objects"])
            .ToDictionary(item => (string)item["at"]!, item => item["props"]!.AsObject());

        Assert.False(fields["field/name"].ContainsKey("selectedValues"), fields["field/name"].ToJsonString());
        Assert.False(fields["field/agree"].ContainsKey("selectedValues"), fields["field/agree"].ToJsonString());
        Assert.Equal(["Green"], Expect.Strings(fields["field/color"]["selectedValues"]));
    }

    [Fact]
    public void Schema_pdf_ops_declares_selectedValues_as_read_only_searchable_string_array_for_ChoiceField()
    {
        JsonObject ops = Expect.Success(Cli.Run("schema", "pdf/ops"));
        JsonObject field = Assert.Single(Cli.Objects(ops["kinds"]), kind => (string?)kind["name"] == "field");
        JsonObject row = Assert.Single(Cli.Objects(field["rows"]), item => (string?)item["name"] == "selectedValues");

        Assert.Equal("ChoiceField", (string?)row["only"]);
        Assert.True((bool?)row["searched"]);
        Assert.False(row.ContainsKey("set") && (bool)row["set"]!, row.ToJsonString());
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse("""{"type": "array", "items": {"type": "string"}}"""), row["value"]),
            row.ToJsonString());
    }

    [Theory]
    [InlineData("/V [(Apple) (Banana)] /I [0 1]", "form-json")]
    [InlineData("/V [(Apple) (Banana)] /I [0 1]", "form-fdf")]
    [InlineData("/V [(Apple) (Banana)] /I [0 1]", "form-xfdf")]
    [InlineData("/V [(Banana)] /I [1]", "form-json")]
    [InlineData("/V [(Banana)] /I [1]", "form-fdf")]
    [InlineData("/V [(Banana)] /I [1]", "form-xfdf")]
    public void Extract_form_exports_on_array_selected_list_box_still_refuse_with_FEATURE_UNSUPPORTED(string selection, string what)
    {
        using var workspace = new Workspace();
        string input = Picks(workspace.PathOf("in.pdf"), selection);
        string target = workspace.PathOf("form");

        JsonObject error = Expect.Failure(Cli.Run("pdf", "extract", input, "--what", what, "--out-dir", target), "FEATURE_UNSUPPORTED", 6);

        Assert.Contains("picks", (string?)error["message"]);
        Assert.False(Path.Exists(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    private static JsonObject ReadField(string file, string at) =>
        Assert.Single(Cli.Objects(Expect.Success(Cli.Run("pdf", "read", file, "--at", at))["objects"]))["props"]!.AsObject();

    private static string Picks(string path, string selection, string options = "[(Apple) (Banana) (Cherry)]", int flags = MultiSelect) => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R 5 0 R] /DA (/Helv 12 Tf 0 g) /DR << /Font << /Helv << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >> >> >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [4 0 R 5 0 R] >>")
        .Object(4, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (name) /V (Ann) /Rect [72 700 272 720] /P 3 0 R /DA (/Helv 12 Tf 0 g) >>")
        .Object(5, $"<< /Type /Annot /Subtype /Widget /FT /Ch /Ff {flags} /T (picks) /Opt {options} {selection} /Rect [72 560 272 640] /P 3 0 R /DA (/Helv 12 Tf 0 g) >>")
        .Object(6, "(A)")
        .Object(7, "(B)")
        .Save(path);
}
