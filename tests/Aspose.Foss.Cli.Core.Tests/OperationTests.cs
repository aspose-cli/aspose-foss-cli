using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

public class OperationTests
{
    [Fact]
    public void Set_changes_the_named_rows_and_reports_them_as_saved()
    {
        ToyDoc doc = ToyTable.Sample();

        OpReport report = Assert.Single(Batches.Edit(doc, """{"ops": [{"set": "page/2", "props": {"width": 250, "text": "changed"}}]}"""));

        Assert.Equal((250, "changed"), (doc.Pages[1].Width, doc.Pages[1].Text));
        Assert.Equal("page/2", report.At);
        Assert.Equal((250, "changed"), (report.Now.Int("width"), report.Now.Text("text")));
    }

    [Fact]
    public void Add_creates_the_object_with_its_arguments_then_sets_its_props()
    {
        ToyDoc doc = ToyTable.Sample();

        OpReport report = Assert.Single(Batches.Edit(doc,
            """{"ops": [{"add": "shape", "in": "page/3", "args": {"name": "note", "caption": "hi"}, "props": {"x": 7}}]}"""));

        TextShape added = Assert.IsType<TextShape>(Assert.Single(doc.Pages[2].Shapes));
        Assert.Equal(("note", "hi", 7), (added.Name, added.Caption, added.X));
        Assert.Equal("page/3/shape/note", report.At);
        Assert.Equal(7, report.Now.Int("x"));
    }

    [Fact]
    public void An_optional_add_argument_may_be_left_out()
    {
        ToyDoc doc = ToyTable.Sample();

        OpReport report = Assert.Single(Batches.Edit(doc, """{"ops": [{"add": "shape", "in": "page/3", "args": {"name": "plain"}}]}"""));

        Assert.IsNotType<TextShape>(Assert.Single(doc.Pages[2].Shapes));
        Assert.Equal("page/3/shape/plain", report.At);
    }

    [Fact]
    public void Add_reaches_each_adder_of_a_kind_by_its_own_name()
    {
        ToyDoc doc = ToyTable.Sample();

        IReadOnlyList<OpReport> reports = Batches.Edit(doc, """
            {"ops": [
              {"add": "image", "in": "page/3", "args": {"name": "pic", "uri": "a.png"}},
              {"add": "shape", "in": "page/3", "args": {"name": "box"}}
            ]}
            """);

        ImageShape image = Assert.IsType<ImageShape>(doc.Pages[2].Shapes[0]);
        Assert.Equal(("pic", "a.png"), (image.Name, image.Uri));
        Assert.IsType<Shape>(doc.Pages[2].Shapes[1]);
        Assert.Equal(["page/3/shape/pic", "page/3/shape/box"], reports.Select(r => r.At));
        Assert.Equal("a.png", reports[0].Now.Text("uri"));
    }

    [Fact]
    public void A_subtype_row_set_on_an_object_of_another_subtype_is_refused_when_the_operation_runs()
    {
        ToyDoc doc = ToyTable.Sample();
        doc.Pages[2].Shapes.Add(new ImageShape { Name = "pic", Uri = "a.png" });

        CliError error = Batches.Refusal(doc,
            """{"ops": [{"set": "page/1", "props": {"width": 1}}, {"set": "page/3/shape/pic", "props": {"caption": "x"}}]}""");

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
        Assert.Equal("page/3/shape/pic", error.Details["at"]!.GetValue<string>());
        Assert.Equal("caption", error.Details["requested"]!.GetValue<string>());
        // Only the rows the object can set: not the read-only "name", nor "label", which an unframed shape lacks.
        Assert.Equal(["uri", "x"], error.Details["available"].Strings().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_conditional_row_set_on_an_object_that_does_not_meet_its_condition_is_refused_when_the_operation_runs()
    {
        CliError error = Batches.Refusal(ToyTable.Sample(),
            """{"ops": [{"set": "page/1", "props": {"width": 1}}, {"set": "page/1/shape/logo", "props": {"label": "x"}}]}""");

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
        Assert.Equal("page/1/shape/logo", error.Details["at"]!.GetValue<string>());
        Assert.Equal("label", error.Details["requested"]!.GetValue<string>());
        // Only the rows the object can set: not the read-only "name".
        Assert.Equal(["x"], error.Details["available"].Strings());
    }

    [Fact]
    public void A_conditional_row_is_set_and_read_back_on_an_object_that_meets_its_condition()
    {
        ToyDoc doc = ToyTable.Sample();

        OpReport report = Assert.Single(Batches.Edit(doc, """{"ops": [{"set": "page/2/shape/star", "props": {"label": "dim star"}}]}"""));

        Assert.Equal("dim star", doc.Pages[1].Shapes[0].Label);
        Assert.Equal("dim star", report.Now.Text("label"));
    }

    [Fact]
    public void The_read_back_leaves_out_a_conditional_row_the_object_does_not_have()
    {
        OpReport report = Assert.Single(Batches.Edit(ToyTable.Sample(), """{"ops": [{"set": "page/1/shape/logo", "props": {"x": 5}}]}"""));

        Assert.Equal(["name", "x"], report.Now!.Select(p => p.Key).Order());
    }

    private static ToyDoc WithImage()
    {
        ToyDoc doc = ToyTable.Sample();
        doc.Pages[2].Shapes.Add(new ImageShape { Name = "pic", Uri = "a.png" });
        return doc;
    }

    [Theory]
    [InlineData("""{"set": "page/3/shape/pic", "props": {"x": 5}}""", "page/3/shape/pic")]
    [InlineData("""{"add": "image", "in": "page/3", "args": {"name": "new", "uri": "b.png"}, "props": {"x": 5}}""", "page/3/shape/new")]
    public void A_set_the_engine_ignores_is_an_engine_error(string op, string at)
    {
        CliError error = Batches.Refusal(WithImage(), $$"""{"ops": [{"set": "page/1", "props": {"width": 1} }, {{op}}]}""");

        Assert.Equal(ErrorCode.ENGINE_ERROR, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
        Assert.Equal(at, error.Details["at"]!.GetValue<string>());
        Assert.Equal("x", error.Details["requested"]!.GetValue<string>());
    }

    [Fact]
    public void Setting_a_row_to_the_value_it_already_has_is_no_error_even_where_the_engine_ignores_sets()
    {
        OpReport report = Assert.Single(Batches.Edit(WithImage(), """{"ops": [{"set": "page/3/shape/pic", "props": {"x": 0}}]}"""));

        Assert.Equal(0, report.Now.Int("x"));
    }

    [Fact]
    public void A_set_the_engine_stores_differently_is_no_error()
    {
        ToyDoc doc = ToyTable.Sample();

        OpReport report = Assert.Single(Batches.Edit(doc, """{"ops": [{"set": "page/1", "props": {"width": 0}}]}"""));

        Assert.Equal(1, doc.Pages[0].Width);
        Assert.Equal(1, report.Now.Int("width"));
    }

    [Fact]
    public void Delete_removes_the_object_and_reports_the_address_it_had()
    {
        ToyDoc doc = ToyTable.Sample();

        OpReport report = Assert.Single(Batches.Edit(doc, """{"ops": [{"delete": "page/2"}]}"""));

        Assert.Equal([100, 300], doc.Pages.Select(p => p.Width));
        Assert.Equal("page/2", report.At);
        Assert.Null(report.Now);
    }

    [Fact]
    public void Move_puts_the_object_at_the_position_among_its_siblings()
    {
        ToyDoc doc = ToyTable.Sample();

        OpReport report = Assert.Single(Batches.Edit(doc, """{"ops": [{"move": "page/3", "to": 0}]}"""));

        Assert.Equal([300, 100, 200], doc.Pages.Select(p => p.Width));
        Assert.Equal("page/1", report.At);
        Assert.Equal(300, report.Now.Int("width"));
    }

    [Fact]
    public void Do_runs_the_action_and_reports_what_it_returned()
    {
        OpReport report = Assert.Single(Batches.Edit(ToyTable.Sample(), """{"ops": [{"do": "count"}]}"""));

        Assert.Equal(3, report.Returned!.GetValue<int>());
    }

    [Fact]
    public void An_action_that_names_an_object_reports_it_at_its_address_after_the_batch()
    {
        ToyDoc doc = ToyTable.Sample();

        IReadOnlyList<OpReport> reports = Batches.Edit(doc,
            """{"ops": [{"do": "stamp", "args": {"text": "!", "target": "page/2"}}, {"delete": "page/1"}]}""");

        Assert.Equal("second!", doc.Pages[0].Text);
        Assert.Equal("page/1", reports[0].At);
        Assert.Equal("second!", reports[0].Now.Text("text"));
    }

    [Fact]
    public void Each_address_is_resolved_against_the_document_as_its_operation_finds_it()
    {
        ToyDoc doc = ToyTable.Sample();

        Batches.Edit(doc, """{"ops": [{"delete": "page/1"}, {"set": "page/1", "props": {"text": "was second"}}]}""");

        Assert.Equal(["was second", "third"], doc.Pages.Select(p => p.Text));
    }

    [Fact]
    public void An_address_argument_is_resolved_when_its_operation_runs()
    {
        ToyDoc doc = ToyTable.Sample();

        Batches.Edit(doc, """{"ops": [{"delete": "page/1"}, {"do": "stamp", "args": {"text": "!", "target": "page/1"}}]}""");

        Assert.Equal(["second!", "third"], doc.Pages.Select(p => p.Text));
    }

    [Fact]
    public void A_report_names_the_object_where_it_is_after_the_whole_batch()
    {
        IReadOnlyList<OpReport> reports = Batches.Edit(ToyTable.Sample(),
            """{"ops": [{"set": "page/2", "props": {"text": "kept"}}, {"delete": "page/1"}]}""");

        Assert.Equal("page/1", reports[0].At);
        Assert.Equal("kept", reports[0].Now.Text("text"));
        Assert.Equal("page/1", reports[1].At);
    }

    [Fact]
    public void An_object_deleted_later_in_the_batch_reports_no_rows_even_when_another_took_its_place()
    {
        IReadOnlyList<OpReport> reports = Batches.Edit(ToyTable.Sample(),
            """{"ops": [{"set": "page/1", "props": {"text": "gone"}}, {"delete": "page/1"}]}""");

        Assert.Equal("page/1", reports[0].At);
        Assert.Null(reports[0].Now);
    }

    [Fact]
    public void An_object_deleted_later_reports_the_address_it_had_when_it_was_deleted()
    {
        IReadOnlyList<OpReport> reports = Batches.Edit(ToyTable.Sample(),
            """{"ops": [{"set": "page/3", "props": {"text": "gone"}}, {"delete": "page/1"}, {"delete": "page/2"}]}""");

        Assert.Equal("page/2", reports[0].At);
        Assert.Null(reports[0].Now);
    }

    [Fact]
    public void The_read_back_holds_every_row_of_the_object_including_its_subtype_rows()
    {
        OpReport report = Assert.Single(Batches.Edit(ToyTable.Sample(),
            $$"""{"ops": [{"set": "{{ToyTable.ShapeAddressWithSlashes.Replace("\\", "\\\\")}}", "props": {"x": 8} } ]}"""));

        Assert.Equal([("caption", "hello caption"), ("name", ToyTable.ShapeNameWithSlashes)],
            report.Now!.Where(p => p.Key != "x").Select(p => (p.Key, p.Value!.GetValue<string>())).OrderBy(p => p.Key));
        Assert.Equal(8, report.Now.Int("x"));
    }
}
