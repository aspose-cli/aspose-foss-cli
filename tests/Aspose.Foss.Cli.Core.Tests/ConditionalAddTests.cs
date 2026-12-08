using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

// The toy's "notes" add is taken only by a page that has no notes yet; page/1 has notes, page/3 has none.
public class ConditionalAddTests
{
    private const string NotesOnPage1 =
        """{"ops": [{"set": "page/2", "props": {"width": 1}}, {"add": "notes", "in": "page/1", "args": {"text": "new"}}]}""";

    [Fact]
    public void An_add_a_parent_does_not_take_is_refused_when_the_batch_runs_with_the_adds_that_parent_takes()
    {
        CliError error = Batches.RefusalWithEdges(ToyTable.Sample(), NotesOnPage1);

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
        Assert.Equal("page/1", error.Details["at"]!.GetValue<string>());
        Assert.Equal("notes", error.Details["requested"]!.GetValue<string>());
        Assert.Equal(["image", "shape"], error.Details["available"].Strings().Order());
    }

    [Fact]
    public void A_refused_add_does_not_reach_the_engine()
    {
        ToyDoc doc = ToyTable.Sample();

        Batches.RefusalWithEdges(doc, NotesOnPage1);

        Assert.Equal("speaker hello", doc.Pages[0].Notes!.Text);
    }

    [Fact]
    public void A_parent_that_takes_a_conditional_add_gets_the_object()
    {
        ToyDoc doc = ToyTable.Sample();

        OpReport report = Assert.Single(Batches.EditWithEdges(doc, """{"ops": [{"add": "notes", "in": "page/3", "args": {"text": "new"}}]}"""));

        Assert.Equal("new", doc.Pages[2].Notes!.Text);
        Assert.Equal("page/3/notes", report.At);
        Assert.Equal("new", report.Now.Text("text"));
    }
}
