using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

// The edge table's "framed" row decides whether a shape has a "label": star is framed, logo is not.
public class RowOrderTests
{
    [Fact]
    public void A_row_that_an_earlier_row_of_the_same_set_takes_away_is_refused()
    {
        CliError error = Batches.RefusalWithEdges(ToyTable.Sample(),
            """{"ops": [{"set": "page/1", "props": {"width": 1}}, {"set": "page/2/shape/star", "props": {"framed": false, "label": "x"}}]}""");

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
        Assert.Equal("page/2/shape/star", error.Details["at"]!.GetValue<string>());
        Assert.Equal("label", error.Details["requested"]!.GetValue<string>());
        // The rows it can set once unframed: not "label", and not the read-only "name".
        Assert.Equal(["framed", "x"], error.Details["available"].Strings().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_row_that_an_earlier_row_of_the_same_set_brings_into_being_can_be_set()
    {
        ToyDoc doc = ToyTable.Sample();

        OpReport report = Assert.Single(Batches.EditWithEdges(doc,
            """{"ops": [{"set": "page/1/shape/logo", "props": {"framed": true, "label": "framed logo"}}]}"""));

        Assert.Equal("framed logo", doc.Pages[0].Shapes[0].Label);
        Assert.Equal("framed logo", report.Now.Text("label"));
    }
}
