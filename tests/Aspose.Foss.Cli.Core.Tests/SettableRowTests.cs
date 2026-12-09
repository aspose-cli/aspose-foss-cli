using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

// Every shape has the read-only row "name"; pic is an image shape, logo is not framed, star is.
public class SettableRowTests
{
    [Theory]
    [InlineData("""{"set": "page/3/shape/pic", "props": {"caption": "x"}}""", "caption", "framed uri x")]
    [InlineData("""{"set": "page/1/shape/logo", "props": {"label": "x"}}""", "label", "framed x")]
    [InlineData("""{"set": "page/2/shape/star", "props": {"framed": false, "label": "x"}}""", "label", "framed x")]
    public void Setting_a_row_the_object_does_not_have_offers_only_the_rows_it_can_set(string op, string requested, string available)
    {
        ToyDoc doc = ToyTable.Sample();
        doc.Pages[2].Shapes.Add(new ImageShape { Name = "pic", Uri = "a.png" });

        CliError error = Batches.RefusalWithEdges(doc, $$"""{"ops": [{{op}}]}""");

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(requested, error.Details!["requested"]!.GetValue<string>());
        Assert.Equal(available, string.Join(' ', error.Details["available"].Strings().Order(StringComparer.Ordinal)));
    }
}
