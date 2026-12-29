using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

// The toy's "drop" action removes a page or a shape and reports its address as removed.
public class ActionDeletionTests
{
    [Theory]
    [InlineData("page/2", "width")]
    [InlineData("page/2/shape/star", "x")]
    public void An_object_an_action_removed_reports_the_address_it_had_just_before_the_action_and_no_rows(string touched, string row)
    {
        // The later delete of page/1 would move page/2 up: the report keeps the address from before the action.
        IReadOnlyList<OpReport> reports = Batches.EditWithEdges(ToyTable.Sample(), $$"""
            {"ops": [
              {"set": "{{touched}}", "props": {"{{row}}": 5} },
              {"do": "drop", "args": {"target": "page/2"} },
              {"delete": "page/1"}
            ]}
            """);

        Assert.Equal(touched, reports[0].At);
        Assert.Null(reports[0].Now);
    }

    [Fact]
    public void An_object_the_action_did_not_remove_still_reads_back()
    {
        IReadOnlyList<OpReport> reports = Batches.EditWithEdges(ToyTable.Sample(),
            """{"ops": [{"set": "page/3", "props": {"text": "kept"}}, {"do": "drop", "args": {"target": "page/2"}}]}""");

        Assert.Equal("page/2", reports[0].At);
        Assert.Equal("kept", reports[0].Now.Text("text"));
    }

    [Fact]
    public void The_action_that_removed_objects_still_reports_what_it_returned()
    {
        IReadOnlyList<OpReport> reports = Batches.EditWithEdges(ToyTable.Sample(),
            """{"ops": [{"set": "page/2", "props": {"text": "gone"}}, {"do": "drop", "args": {"target": "page/2"}}]}""");

        Assert.Equal(2, reports[1].Returned!.GetValue<int>());
    }

    [Fact]
    public void A_removed_address_matches_the_object_as_the_table_writes_its_address()
    {
        string address = ToyTable.ShapeAddressWithSlashes.Replace("\\", "\\\\");

        IReadOnlyList<OpReport> reports = Batches.EditWithEdges(ToyTable.Sample(),
            $$"""{"ops": [{"set": "{{address}}", "props": {"x": 8} }, {"do": "drop", "args": {"target": "{{address}}"} }]}""");

        Assert.Equal(ToyTable.ShapeAddressWithSlashes, reports[0].At);
        Assert.Null(reports[0].Now);
    }

    [Fact]
    public void A_removed_address_that_is_no_address_of_the_table_is_refused_at_the_action()
    {
        CliError error = Batches.RefusalWithEdges(ToyTable.Sample(),
            """{"ops": [{"set": "page/3", "props": {"text": "kept"}}, {"do": "drop", "args": {"target": "page/2", "report": "nowhere/2"}}]}""");

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
    }

    [Fact]
    public void An_action_that_removes_a_touched_object_without_saying_so_fails_the_read_back()
    {
        CliError error = Batches.RefusalWithEdges(ToyTable.Sample(),
            """{"ops": [{"set": "page/2/shape/star", "props": {"x": 5}}, {"do": "drop", "args": {"target": "page/2/shape/star", "report": "none"}}]}""");

        Assert.Equal(ErrorCode.ENGINE_ERROR, error.Code);
    }

    private sealed class ListDoc
    {
        public List<ListItem> Items { get; } = [];
    }

    private sealed class ListItem
    {
        public string Code { get; set; } = "";

        public int Value { get; set; }
    }

    [Fact]
    public void An_action_that_silently_removes_a_positional_child_fails_as_ENGINE_ERROR_at_the_touched_op()
    {
        ObjectKind<ListDoc> root = new("doc", "Doc.");
        ObjectKind<ListItem> item = new("item", "Item.");
        item.Add(new Row<ListItem, int>("value", "Value.", ValueKinds.Integer, x => x.Value) { Set = (x, v) => x.Value = v });
        DocumentTable<ListDoc> table = new(root);
        table.Place(root, item, Locators.ByPosition<ListDoc, ListItem>("item", d => d.Items, (d, x) => d.Items.IndexOf(x)));
        table.Action(new TableAction<ListDoc>("vanish", "Removes item 2 without reporting it.", [], (d, _) =>
        {
            d.Items.RemoveAt(1);
            return new Effect();
        }));

        ListDoc doc = new();
        doc.Items.AddRange([new ListItem { Value = 1 }, new ListItem { Value = 2 }]);

        Plan plan = Table.Parse(table, Json.Parse("""{"ops": [{"set": "item/2", "props": {"value": 9}}, {"do": "vanish"}]}"""));
        using BoundBatch batch = Table.Bind(plan, _ => throw new InvalidOperationException());

        CliError error = Assert.Throws<CliError>(() => Table.Apply(table, doc, batch));

        Assert.Equal(ErrorCode.ENGINE_ERROR, error.Code);
        Assert.Equal(0, error.Details!["index"]!.GetValue<int>());
    }

    [Fact]
    public void An_engine_mutating_a_touched_objects_key_to_invalid_text_fails_as_ENGINE_ERROR_at_the_touched_op()
    {
        ObjectKind<ListDoc> root = new("doc", "Doc.");
        ObjectKind<ListItem> item = new("item", "Item.");
        item.Add(new Row<ListItem, int>("value", "Value.", ValueKinds.Integer, x => x.Value) { Set = (x, v) => x.Value = v });
        DocumentTable<ListDoc> table = new(root);
        table.Place(root, item, new Locator<ListDoc, ListItem>(
            "item",
            [ValueKinds.Key("code", "^[a-z]+$")],
            (_, x) => [x.Code],
            (d, key) => d.Items.Where(x => x.Code == key[0]))
        {
            List = d => d.Items,
        });
        table.Action(new TableAction<ListDoc>("corruptKey", "Mutates the key to invalid text.", [], (d, _) =>
        {
            d.Items[0].Code = "BAD KEY!";
            return new Effect();
        }));

        ListDoc doc = new();
        doc.Items.Add(new ListItem { Code = "alpha", Value = 1 });

        Plan plan = Table.Parse(table, Json.Parse("""{"ops": [{"set": "item/alpha", "props": {"value": 9}}, {"do": "corruptKey"}]}"""));
        using BoundBatch batch = Table.Bind(plan, _ => throw new InvalidOperationException());

        CliError error = Assert.Throws<CliError>(() =>
        {
            Applied applied = Table.Apply(table, doc, batch);
            Table.ReadBack(table, doc, applied);
        });

        Assert.Equal(ErrorCode.ENGINE_ERROR, error.Code);
        Assert.Equal(0, error.Details!["index"]!.GetValue<int>());
    }
}
