using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Slides.Tests;

public class SchemaTests
{
    // Whether a shape can be moved depends on what the engine persists, which the implementation
    // decides; so the move flag of every kind is left out of the comparison.
    [Fact]
    public void The_ops_schema_lists_exactly_the_kinds_rows_adds_and_actions_of_the_slice()
    {
        JsonObject schema = Slides.Success(Slides.Run("schema", "slides/ops"));

        Assert.Equal("presentation", (string?)schema["root"]);
        Assert.Equal(
            [
                "presentation [presentation] listed | slideCount:integer",
                "shape [slide/<ordinal>/shape/<id>] listed delete | height:number set, name:string set, text:string set searched only, width:number set, x:number set, y:number set",
                "slide [slide/<ordinal>] listed delete | hidden:boolean set, name:string set",
            ],
            schema["kinds"]!.AsArray().Select(kind => Kind(kind!)).Order(StringComparer.Ordinal));
        Assert.Equal(
            [
                "shape in slide makes shape (height:number required, text:string, width:number required, x:number required, y:number required)",
                "slide in presentation makes slide ()",
            ],
            schema["adds"]!.AsArray().Select(add => Add(add!)).Order(StringComparer.Ordinal));
        Assert.Empty(schema["actions"]!.AsArray());
    }

    private static string Kind(JsonNode kind)
    {
        string flags = string.Concat(new[] { "listed", "delete" }.Where(flag => kind[flag] is not null && (bool)kind[flag]!).Select(flag => " " + flag));
        IEnumerable<string> rows = kind["rows"]!.AsArray().Select(row =>
            $"{row!["name"]}:{TypeOf(row["value"]!)}{Flag(row, "set")}{Flag(row, "searched")}{(row["only"] is null ? "" : " only")}");
        return $"{kind["name"]} [{string.Join(", ", Slides.Strings(kind["addresses"]))}]{flags} | {string.Join(", ", rows.Order(StringComparer.Ordinal))}";
    }

    private static string Add(JsonNode add)
    {
        IEnumerable<string> args = add["args"]!.AsArray().Select(arg =>
            $"{arg!["name"]}:{TypeOf(arg["value"]!)}{(arg["required"] is not null && (bool)arg["required"]! ? " required" : "")}");
        return $"{add["name"]} in {add["in"]} makes {add["makes"]} ({string.Join(", ", args.Order(StringComparer.Ordinal))})";
    }

    private static string Flag(JsonNode row, string flag) => row[flag] is not null && (bool)row[flag]! ? " " + flag : "";

    // A nullable form is written as a type list, such as ["number", "null"]; the form is its first type.
    private static string TypeOf(JsonNode schema) =>
        schema["type"] is JsonArray types ? (string)types[0]! : (string)schema["type"]!;
}
