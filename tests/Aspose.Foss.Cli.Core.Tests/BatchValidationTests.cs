using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

public class BatchValidationTests
{
    private const string Valid = """{"set": "page/1", "props": {"width": 1}}""";

    private static CliError Parse(string op) =>
        Assert.Throws<CliError>(() => Table.Parse(ToyTable.Build(), Json.Parse($$"""{"ops": [{{Valid}}, {{op}}]}""")));

    [Theory]
    [InlineData("""{"add": "widget", "in": "document"}""", "widget", "page")]
    [InlineData("""{"set": "page/1", "props": {"colour": 1}}""", "colour", "width")]
    [InlineData("""{"do": "explode"}""", "explode", "count")]
    [InlineData("""{"do": "stamp", "args": {"text": "x", "target": "page/1", "colour": 1}}""", "colour", "text")]
    [InlineData("""{"add": "shape", "in": "page/1", "args": {"name": "s", "colour": 1}}""", "colour", "caption")]
    public void An_unknown_name_refuses_the_batch_with_what_was_requested_and_what_is_available(string op, string requested, string available)
    {
        CliError error = Parse(op);

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
        Assert.Equal(requested, error.Details["requested"]!.GetValue<string>());
        Assert.Contains(available, error.Details["available"].Strings());
    }

    [Fact]
    public void A_read_only_row_cannot_be_set()
    {
        CliError error = Parse("""{"set": "document", "props": {"version": 4}}""");

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("""{"set": "page/1", "props": {"width": "wide"}}""")]
    [InlineData("""{"add": "page", "in": "document", "args": {"width": "wide"}}""")]
    [InlineData("""{"do": "stamp", "args": {"text": 5, "target": "page/1"}}""")]
    public void A_value_not_in_its_declared_form_refuses_the_batch(string op)
    {
        CliError error = Parse(op);

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("""{"add": "page", "in": "document"}""")]
    [InlineData("""{"do": "stamp", "args": {"text": "x"}}""")]
    [InlineData("""{"do": "append", "args": {"sourcePassword": "SRC_PW"}}""")]
    public void A_missing_required_argument_refuses_the_batch(string op)
    {
        CliError error = Parse(op);

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("""{"set": "page/1"}""")]
    [InlineData("""{"set": "page/1", "props": {}}""")]
    public void A_set_without_props_refuses_the_batch(string op)
    {
        CliError error = Parse(op);

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("""{"delete": "cell/B2"}""")]
    [InlineData("""{"delete": "page/1/notes"}""")]
    [InlineData("""{"move": "page/1/shape/logo", "to": 0}""")]
    [InlineData("""{"move": "cell/B2", "to": 0}""")]
    public void Deleting_or_moving_a_kind_that_cannot_be_refuses_the_batch(string op)
    {
        CliError error = Parse(op);

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
    }

    [Fact]
    public void An_empty_batch_is_refused()
    {
        CliError error = Assert.Throws<CliError>(() => Table.Parse(ToyTable.Build(), Json.Parse("""{"ops": []}""")));

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
    }

    [Theory]
    [InlineData("""{"set": "page/1", "props": {"margin": null}}""")]
    [InlineData("""{"add": "page", "in": "document", "args": {"width": 1, "margin": null}}""")]
    public void A_null_is_no_number(string op)
    {
        CliError error = Parse(op);

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
    }

    [Fact]
    public void An_operation_of_no_known_shape_refuses_the_batch()
    {
        CliError error = Parse("""{"to": 0, "rename": "page/1"}""");

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
        Assert.Equal("rename", error.Details["requested"]?.GetValue<string>());
        Assert.Equal(["add", "delete", "do", "move", "set"], error.Details["available"].Strings().Order());
    }
}
