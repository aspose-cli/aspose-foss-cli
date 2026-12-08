using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

// The toy's handlers refuse with a CliError that has no index when they meet ToyFaults.Refused.
public class HandlerErrorTests
{
    private static ToyDoc Doc()
    {
        ToyDoc doc = ToyTable.Sample();
        doc.Pages[1].Text = ToyFaults.Refused;
        return doc;
    }

    private static string Second(string op) => $$"""{"ops": [{"set": "page/1", "props": {"width": 1} }, {{op}}]}""";

    [Theory]
    [InlineData("""{"set": "page/3", "props": {"text": "refuse"}}""", "this text")]
    [InlineData("""{"add": "shape", "in": "page/3", "args": {"name": "refuse"}}""", "this shape")]
    [InlineData("""{"delete": "page/2"}""", "to delete this page")]
    [InlineData("""{"move": "page/2", "to": 0}""", "to move this page")]
    [InlineData("""{"do": "fail", "args": {"how": "cli"}}""", "this action")]
    [InlineData("""{"set": "cell/B2", "props": {"value": "refuse"}}""", "to name this cell")]
    public void A_handler_s_error_names_the_operation_that_raised_it_and_keeps_its_code_and_details(string op, string what)
    {
        CliError error = Batches.RefusalWithEdges(Doc(), Second(op));

        Assert.Equal(ErrorCode.FEATURE_UNSUPPORTED, error.Code);
        Assert.Equal($"ops[1]: {ToyFaults.Message(what)}", error.Message);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
        Assert.Equal("toy", error.Details["reason"]!.GetValue<string>());
    }

    [Fact]
    public void A_handler_s_error_that_names_its_index_passes_unchanged()
    {
        CliError error = Batches.RefusalWithEdges(Doc(), Second("""{"do": "fail", "args": {"how": "indexed"}}"""));

        Assert.Equal(ToyFaults.IndexedMessage, error.Message);
        Assert.Equal(ToyFaults.OwnIndex, error.Details!["index"]!.GetValue<int>());
    }

    [Fact]
    public void A_handler_s_other_exception_reaches_the_caller_with_the_operation_that_raised_it()
    {
        OperationFailure failure = Assert.Throws<OperationFailure>(() =>
            Batches.EditWithEdges(Doc(), Second("""{"do": "fail", "args": {"how": "other"}}""")));

        Assert.Equal(1, failure.Index);
        Assert.Equal(ToyFaults.BrokenMessage, Assert.IsType<InvalidOperationException>(failure.InnerException).Message);
    }

    [Fact]
    public void Naming_an_operation_in_an_error_adds_its_index_and_prefix_and_keeps_the_rest()
    {
        CliError named = OperationFailure.Name(ToyFaults.Refuse("this"), 4);

        Assert.Equal(ErrorCode.FEATURE_UNSUPPORTED, named.Code);
        Assert.Equal($"ops[4]: {ToyFaults.Message("this")}", named.Message);
        Assert.Equal([("index", "4"), ("reason", "\"toy\"")], named.Details!.Select(p => (p.Key, p.Value!.ToJsonString())).OrderBy(p => p.Key));
    }
}
