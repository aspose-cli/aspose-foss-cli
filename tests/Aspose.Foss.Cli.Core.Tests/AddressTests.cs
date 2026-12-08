using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

public class AddressTests
{
    private static Item ReadOne(ToyDoc doc, string at) =>
        Table.Read(ToyTable.Build(), doc, at, [], null, 500).Items[0];

    [Fact]
    public void The_document_is_addressed_by_the_root_kind_name()
    {
        Item item = ReadOne(ToyTable.Sample(), "document");

        Assert.Equal(("document", "document"), (item.At, item.Kind));
        Assert.Equal("Quarterly report", item.Props.Text("title"));
    }

    [Fact]
    public void Segments_and_keys_lead_down_from_the_root()
    {
        Item item = ReadOne(ToyTable.Sample(), "page/2/shape/star");

        Assert.Equal(("page/2/shape/star", "shape"), (item.At, item.Kind));
        Assert.Equal(3, item.Props.Int("x"));
    }

    [Fact]
    public void A_segment_without_a_key_is_written_alone()
    {
        Item item = ReadOne(ToyTable.Sample(), "page/1/notes");

        Assert.Equal(("page/1/notes", "notes"), (item.At, item.Kind));
    }

    [Fact]
    public void A_slash_and_a_backslash_in_a_key_are_escaped_both_ways()
    {
        Item item = ReadOne(ToyTable.Sample(), ToyTable.ShapeAddressWithSlashes);

        Assert.Equal(ToyTable.ShapeAddressWithSlashes, item.At);
        Assert.Equal(ToyTable.ShapeNameWithSlashes, item.Props.Text("name"));
    }

    [Fact]
    public void An_unknown_segment_in_ops_is_refused_with_what_is_available()
    {
        CliError error = Batches.Refusal(ToyTable.Sample(), """{"ops": [{"set": "sheet/1", "props": {"x": 1}}]}""");

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal("sheet", error.Details!["requested"]!.GetValue<string>());
        Assert.Contains("page", error.Details["available"].Strings());
    }

    [Theory]
    [InlineData("page/first")]
    [InlineData("page/1\\n")]
    public void A_key_of_the_wrong_form_in_ops_is_an_invalid_batch(string written)
    {
        CliError error = Batches.Refusal(ToyTable.Sample(), $$"""{"ops": [{"set": "{{written}}", "props": {"width": 1} }]}""");

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(0, error.Details!["index"]!.GetValue<int>());
    }

    private static CliError ReadRefused(string address, bool asFrom)
    {
        ToyDoc doc = ToyTable.Sample();
        doc.Pages[1].Shapes.Add(new Shape { Name = "star", X = 9 });
        return Assert.Throws<CliError>(() =>
            Table.Read(ToyTable.Build(), doc, asFrom ? null : address, [], asFrom ? address : null, 50));
    }

    [Theory]
    [InlineData("page/first", false)]
    [InlineData("cell/b2", false)]
    [InlineData("page/1\n", false)]
    [InlineData("page/1\n", true)]
    [InlineData("page/first", true)]
    public void A_key_of_the_wrong_form_in_at_or_from_is_an_invalid_option(string address, bool asFrom)
    {
        Assert.Equal(ErrorCode.OPTION_INVALID, ReadRefused(address, asFrom).Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_unknown_segment_in_at_or_from_is_an_invalid_option_with_what_is_available(bool asFrom)
    {
        CliError error = ReadRefused("sheet/1", asFrom);

        Assert.Equal(ErrorCode.OPTION_INVALID, error.Code);
        Assert.Equal("sheet", error.Details!["requested"]!.GetValue<string>());
        Assert.Contains("page", error.Details["available"].Strings());
    }

    [Theory]
    [InlineData("page/9", false, ErrorCode.ADDRESS_NOT_FOUND)]
    [InlineData("page/9", true, ErrorCode.ADDRESS_NOT_FOUND)]
    [InlineData("page/2/shape/star", false, ErrorCode.ADDRESS_AMBIGUOUS)]
    [InlineData("page/2/shape/star", true, ErrorCode.ADDRESS_AMBIGUOUS)]
    public void An_at_or_from_that_names_no_single_object_is_not_found_or_ambiguous(string address, bool asFrom, ErrorCode code)
    {
        Assert.Equal(code, ReadRefused(address, asFrom).Code);
    }

    [Fact]
    public void An_address_that_names_nothing_is_not_found_with_the_operation_and_address()
    {
        CliError error = Batches.Refusal(ToyTable.Sample(),
            """{"ops": [{"set": "page/1", "props": {"width": 1}}, {"set": "page/9", "props": {"width": 1}}]}""");

        Assert.Equal(ErrorCode.ADDRESS_NOT_FOUND, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
        Assert.Equal("page/9", error.Details["at"]!.GetValue<string>());
    }

    [Fact]
    public void A_refusal_lists_at_most_50_available_entries_and_then_gives_their_count()
    {
        ToyDoc doc = ToyTable.Sample();
        doc.Pages.AddRange(Enumerable.Range(0, 57).Select(i => new Page { Width = i }));

        CliError error = Batches.Refusal(doc, """{"ops": [{"set": "page/99", "props": {"width": 1}}]}""");

        Assert.Equal(ErrorCode.ADDRESS_NOT_FOUND, error.Code);
        Assert.Equal(50, error.Details!["available"].Strings().Length);
        Assert.Equal(60, error.Details["availableCount"]!.GetValue<int>());
    }

    [Fact]
    public void A_refusal_with_50_or_fewer_available_entries_lists_them_all_without_a_count()
    {
        CliError error = Batches.Refusal(ToyTable.Sample(), """{"ops": [{"set": "page/9", "props": {"width": 1}}]}""");

        Assert.Equal(ErrorCode.ADDRESS_NOT_FOUND, error.Code);
        Assert.Equal(3, error.Details!["available"].Strings().Length);
        Assert.False(error.Details.ContainsKey("availableCount"));
    }

    [Fact]
    public void An_address_that_names_several_objects_is_ambiguous()
    {
        ToyDoc doc = ToyTable.Sample();
        doc.Pages[1].Shapes.Add(new Shape { Name = "star", X = 9 });

        CliError error = Batches.Refusal(doc, """{"ops": [{"set": "page/2/shape/star", "props": {"x": 1}}]}""");

        Assert.Equal(ErrorCode.ADDRESS_AMBIGUOUS, error.Code);
        Assert.Equal(0, error.Details!["index"]!.GetValue<int>());
        Assert.Equal("page/2/shape/star", error.Details["at"]!.GetValue<string>());
    }
}
