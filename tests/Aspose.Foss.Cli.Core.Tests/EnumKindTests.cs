using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

// The edge table's page "align" row takes Right and Left only, of Left, Center, Right and Justify.
public class EnumKindTests
{
    [Fact]
    public void A_member_the_kind_does_not_list_is_refused_like_a_malformed_value()
    {
        CliError error = Batches.RefusalWithEdges(ToyTable.Sample(), """{"ops": [{"set": "page/1", "props": {"align": "Center"}}]}""");

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal("Center", (string?)error.Details!["requested"]);
        Assert.Equal(["Right", "Left"], error.Details!["available"]!.Strings());
    }

    [Fact]
    public void A_value_that_is_no_name_is_refused_listing_the_members()
    {
        CliError error = Batches.RefusalWithEdges(ToyTable.Sample(), """{"ops": [{"set": "page/1", "props": {"align": 0}}]}""");

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal("0", (string?)error.Details!["requested"]);
        Assert.Equal(["Right", "Left"], error.Details!["available"]!.Strings());
    }

    [Fact]
    public void The_schema_lists_exactly_the_listed_members_in_the_order_given()
    {
        Assert.Equal(["Right", "Left"], ToyTable.AlignKind.Schema["enum"].Strings());
    }

    [Fact]
    public void Reading_writes_any_member_by_its_name_even_one_the_kind_does_not_list()
    {
        ToyDoc doc = ToyTable.Sample();
        doc.Pages[0].Align = Align.Justify;

        Item page = Table.Read(ToyTable.BuildWithEdges(), doc, "page/1", [], null, 1).Items[0];

        Assert.Equal("Justify", page.Props.Text("align"));
    }
}
