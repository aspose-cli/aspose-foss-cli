using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

public class ReadTests
{
    private static readonly string[] Everything =
    [
        "document", "page/1", "page/1/shape/logo", ToyTable.ShapeAddressWithSlashes, "page/1/notes",
        "page/2", "page/2/shape/star", "page/3",
    ];

    private static Window<Item> Read(string? at = null, string[]? kinds = null, string? from = null, int limit = 500) =>
        Table.Read(ToyTable.Build(), ToyTable.Sample(), at, kinds ?? [], from, limit);

    [Fact]
    public void A_read_lists_the_document_depth_first_parent_before_child_and_sibling_kinds_in_placement_order()
    {
        Window<Item> window = Read();

        Assert.Equal(Everything, window.Items.Select(i => i.At));
        Assert.Null(window.Next);
    }

    [Fact]
    public void Each_object_carries_its_kind_and_the_rows_of_its_own_type()
    {
        Dictionary<string, Item> items = Read().Items.ToDictionary(i => i.At);

        Assert.Equal("shape", items["page/1/shape/logo"].Kind);
        Assert.Equal(["name", "x"], items["page/1/shape/logo"].Props.Select(p => p.Key).Order());
        Assert.Equal(["caption", "name", "x"], items[ToyTable.ShapeAddressWithSlashes].Props.Select(p => p.Key).Order());
        Assert.Equal(200, items["page/2"].Props.Int("width"));
    }

    [Fact]
    public void A_conditional_row_is_read_only_on_objects_that_meet_its_condition()
    {
        Dictionary<string, Item> items = Read().Items.ToDictionary(i => i.At);

        Assert.Equal("bright sky", items["page/2/shape/star"].Props.Text("label"));
        Assert.False(items["page/1/shape/logo"].Props.ContainsKey("label"));
    }

    [Fact]
    public void Kind_keeps_only_the_named_kinds()
    {
        Assert.Equal(
            ["page/1/shape/logo", ToyTable.ShapeAddressWithSlashes, "page/2/shape/star"],
            Read(kinds: ["shape"]).Items.Select(i => i.At));    }

    [Fact]
    public void At_reads_that_object_and_what_is_below_it()
    {
        Assert.Equal(["page/2", "page/2/shape/star"], Read(at: "page/2").Items.Select(i => i.At));
    }

    [Fact]
    public void A_kind_without_a_list_is_read_only_when_at_names_it()
    {
        Assert.DoesNotContain(Read().Items, i => i.Kind == "cell");
        Assert.DoesNotContain(Read(kinds: ["cell"]).Items, i => i.Kind == "cell");

        Item cell = Assert.Single(Read(at: "cell/B2").Items);
        Assert.Equal(("cell/B2", "cell"), (cell.At, cell.Kind));
        Assert.Equal("hello cell", cell.Props.Text("value"));
    }

    [Fact]
    public void Windows_chained_by_next_and_from_cover_the_document_without_a_gap_or_a_repeat()
    {
        List<string> seen = [];
        string? from = null;
        do
        {
            Window<Item> window = Read(from: from, limit: 3);
            Assert.InRange(window.Items.Count, 1, 3);
            seen.AddRange(window.Items.Select(i => i.At));
            from = window.Next;
        }
        while (from is not null);

        Assert.Equal(Read().Items.Select(i => i.At), seen);
    }

    // An engine can hold an object that no address can name, such as a PDF field without a name: a window goes on
    // past it, so that next still works as --from.
    [Fact]
    public void A_window_does_not_end_before_an_object_no_address_can_name()
    {
        ToyDoc doc = ToyTable.Sample();
        doc.Pages[0].Shapes.Insert(1, new Shape { Name = "" });

        Window<Item> window = Table.Read(ToyTable.Build(), doc, null, [], null, 3);

        Assert.Equal(4, window.Items.Count);
        Assert.Equal(window.Next, Table.Read(ToyTable.Build(), doc, null, [], window.Next, 3).Items[0].At);
    }

    [Fact]
    public void Next_is_the_address_of_the_first_object_left_out()
    {
        Window<Item> window = Read(limit: 2);

        Assert.Equal(["document", "page/1"], window.Items.Select(i => i.At));
        Assert.Equal(Read().Items[2].At, window.Next);
    }
}
