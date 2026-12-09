using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;
using Xunit.Sdk;

namespace Aspose.Foss.Cli.Tests;

// Every product's result tests rely on this checker, so it must itself fail on each kind of break.
public class PublishedSchemaToolTests
{
    private static readonly JsonNode Schema = JsonNode.Parse("""
        {"type": "object",
         "properties": {
           "name": {"type": "string", "pattern": "^[a-z]+$"},
           "count": {"type": "integer"},
           "color": {"type": ["string", "null"], "enum": ["red", "green", null]},
           "objects": {"type": "array", "items": {"type": "object", "properties": {"at": {"type": "string"}, "props": {"type": "object"}}, "required": ["at"]}}},
         "required": ["name"]}
        """)!;

    [Fact]
    public void A_value_that_keeps_every_rule_passes_and_an_object_whose_schema_lists_no_properties_takes_any_member() =>
        PublishedSchema.AssertSatisfies(Schema, JsonNode.Parse("""
            {"name": "abc", "count": 1.0, "color": null, "objects": [{"at": "page/1", "props": {"anything": [1, {"x": true}]}}]}
            """));

    [Theory]
    [InlineData("""{"name": "abc", "extra": 1}""", "$.extra is not in the schema")]
    [InlineData("""{"name": "abc", "objects": [{"at": "a", "more": 1}]}""", "$.objects[0].more is not in the schema")]
    [InlineData("""{"count": 1}""", "$.name is required")]
    [InlineData("""{"name": "abc", "objects": [{"at": "a"}, {}]}""", "$.objects[1].at is required")]
    [InlineData("""{"name": "abc", "count": 1.5}""", "$.count is 1.5, the schema wants integer")]
    // Unlike 1.0, which passes above, though a double holds both as 1.
    [InlineData("""{"name": "abc", "count": 1.0000000000000001}""", "$.count is 1.0000000000000001, the schema wants integer")]
    [InlineData("""{"name": "abc", "count": "1"}""", "$.count is \"1\", the schema wants integer")]
    [InlineData("""{"name": null}""", "$.name is null, the schema wants string")]
    [InlineData("""{"name": "abc", "objects": [{"at": 1}]}""", "$.objects[0].at is 1, the schema wants string")]
    [InlineData("""{"name": "ABC"}""", "$.name is \"ABC\", which does not match")]
    [InlineData("""{"name": "abc", "color": "blue"}""", "$.color is \"blue\", not one of")]
    public void A_value_that_breaks_a_rule_fails_naming_where(string value, string expected)
    {
        var failure = Assert.Throws<TrueException>(() => PublishedSchema.AssertSatisfies(Schema, JsonNode.Parse(value)));

        Assert.Contains(expected, failure.Message);
    }

    [Fact]
    public void A_result_schema_without_properties_fails_since_it_would_take_any_result()
    {
        var failure = Assert.Throws<TrueException>(() =>
            PublishedSchema.AssertResultSatisfies(_ => new CliRun(0, """{"result": {"type": "object"}}""", ""), "toy/run", []));

        Assert.Contains("toy/run publishes a result schema without properties", failure.Message);
    }
}
