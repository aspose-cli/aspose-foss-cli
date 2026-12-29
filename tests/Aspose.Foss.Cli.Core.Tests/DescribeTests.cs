using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

public class DescribeTests
{
    private static JsonObject Row(string name, string help, ValueKind kind, bool set = false, bool searched = false, string? only = null)
    {
        JsonObject row = new() { ["name"] = name, ["help"] = help, ["value"] = kind.Schema.DeepClone() };
        if (set)
        {
            row["set"] = true;
        }

        if (searched)
        {
            row["searched"] = true;
        }

        if (only is not null)
        {
            row["only"] = only;
        }

        return row;
    }

    private static JsonObject Kind(string name, string help, string address, JsonArray rows, bool listed = false, bool delete = false, bool move = false)
    {
        JsonObject kind = new() { ["name"] = name, ["help"] = help, ["addresses"] = new JsonArray(address) };
        if (listed)
        {
            kind["listed"] = true;
        }

        if (delete)
        {
            kind["delete"] = true;
        }

        if (move)
        {
            kind["move"] = true;
        }

        kind["rows"] = rows;
        return kind;
    }

    private static JsonObject Arg(string name, string help, string form, bool required = true, string? extra = null, JsonNode? extraValue = null)
    {
        JsonObject arg = new() { ["name"] = name, ["help"] = help, ["form"] = form };
        if (required)
        {
            arg["required"] = true;
        }

        if (extra is not null)
        {
            arg[extra] = extraValue;
        }

        return arg;
    }

    private static JsonObject Value(string name, string help, ValueKind kind, bool required = true) =>
        Arg(name, help, "value", required, "value", kind.Schema.DeepClone());

    private static JsonObject Add(string name, string help, string parent, string makes, params JsonObject[] args) =>
        new() { ["name"] = name, ["help"] = help, ["in"] = parent, ["makes"] = makes, ["args"] = new JsonArray(args) };

    private static JsonObject Action(string name, string help, params JsonObject[] args) =>
        new() { ["name"] = name, ["help"] = help, ["args"] = new JsonArray(args) };

    // Order is not part of the shape: arrays of named entries are sorted by name, object members by key.
    private static JsonNode? Canon(JsonNode? node) => node switch
    {
        JsonObject o => new JsonObject(o.OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => KeyValuePair.Create(p.Key, Canon(p.Value)))),
        JsonArray a => new JsonArray([.. a.Select(Canon)
            .OrderBy(e => e is JsonObject eo && eo["name"] is JsonValue v ? v.GetValue<string>() : "", StringComparer.Ordinal)]),
        _ => node?.DeepClone(),
    };

    [Fact]
    public void A_number_is_written_as_a_JSON_number()
    {
        Assert.True(JsonNode.DeepEquals(new JsonObject { ["type"] = "number" }, ValueKinds.Number.Schema));
    }

    [Fact]
    public void The_description_states_every_kind_row_add_action_and_argument_in_the_contract_s_shape()
    {
        JsonObject actual = Table.Describe(ToyTable.Build());

        JsonObject passwordVariable = actual["actions"]!.AsArray()
            .Single(a => a!["name"]!.GetValue<string>() == "append")!["args"]!.AsArray()
            .Single(a => a!["name"]!.GetValue<string>() == "sourcePassword")!.AsObject();
        // The help of a generated argument is the implementation's to word.
        Assert.False(string.IsNullOrEmpty(passwordVariable["help"]!.GetValue<string>()));
        passwordVariable.Remove("help");

        ValueKind text = ValueKinds.Text;
        ValueKind integer = ValueKinds.Integer;
        JsonObject expected = new()
        {
            ["root"] = "document",
            ["kinds"] = new JsonArray(
                Kind("document", "The toy document.", "document", new JsonArray(
                    Row("title", "The title.", text, set: true, searched: true),
                    Row("version", "The format version.", integer)), listed: true),
                Kind("page", "A page.", "page/<ordinal>", new JsonArray(
                    Row("width", "The width.", integer, set: true),
                    Row("margin", "The margin.", ValueKinds.Number, set: true),
                    Row("text", "The body text.", text, set: true, searched: true)), listed: true, delete: true, move: true),
                Kind("shape", "A shape on a page.", "page/<ordinal>/shape/<name>", new JsonArray(
                    Row("name", "The name.", text),
                    Row("x", "The left edge.", integer, set: true),
                    Row("label", "The label of a framed shape.", text, set: true, searched: true),
                    Row("caption", "The caption of a text shape.", text, set: true, searched: true, only: nameof(TextShape)),
                    Row("uri", "The source of an image shape.", text, set: true, only: nameof(ImageShape))), listed: true, delete: true),
                Kind("notes", "The notes of a page.", "page/<ordinal>/notes", new JsonArray(
                    Row("text", "The notes text.", text, set: true, searched: true)), listed: true),
                Kind("cell", "A cell, reached by its reference only.", "cell/<ref>", new JsonArray(
                    Row("value", "The value.", text, set: true, searched: true)))),
            ["adds"] = new JsonArray(
                Add("page", "Appends a page.", "document", "page",
                    Value("width", "The width.", integer), Value("margin", "The margin.", ValueKinds.Number, required: false)),
                Add("shape", "Adds a shape; with a caption it is a text shape.", "page", "shape",
                    Value("name", "The name.", text), Value("caption", "The caption.", text, required: false)),
                Add("image", "Adds an image shape.", "page", "shape",
                    Value("name", "The name.", text), Value("uri", "The source.", text))),
            ["actions"] = new JsonArray(
                Action("stamp", "Appends text to a page's text.",
                    Value("text", "The text.", text), Arg("target", "The page.", "address", extra: "kinds", extraValue: new JsonArray("page"))),
                Action("count", "Counts the pages."),
                Action("attach", "Attaches a file's bytes.", Arg("data", "The file.", "file", extra: "extensions", extraValue: new JsonArray(".bin"))),
                Action("seal", "Attaches a file's bytes and sets the password.",
                    Arg("key", "The variable of the new password.", "passwordEnv"),
                    Arg("data", "The file.", "file", extra: "extensions", extraValue: new JsonArray(".bin"))),
                Action("protect", "Sets the password.", Arg("password", "The variable of the new password.", "passwordEnv")),
                Action("append", "Appends the pages of another document.",
                    Arg("source", "The other document.", "document"),
                    new JsonObject { ["name"] = "sourcePassword", ["form"] = "passwordEnv" })),
        };

        Assert.Equal(Canon(expected)!.ToJsonString(), Canon(actual)!.ToJsonString());
    }

    [Fact]
    public void A_kind_is_listed_only_when_reachable_from_root_through_listed_placements()
    {
        ObjectKind<ToyDoc> document = new("document", "The root.");
        ObjectKind<Page> page = new("page", "Listed under root.");
        ObjectKind<Grid> grid = new("grid", "Unlisted parent under root.");
        ObjectKind<Cell> cell = new("cell", "Listed under unlisted parent.");

        DocumentTable<ToyDoc> table = new(document);
        table.Place(document, page, new Locator<ToyDoc, Page>(
            "page",
            [ValueKinds.Key("ordinal", "^[1-9][0-9]*$")],
            (d, p) => [(d.Pages.IndexOf(p) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)],
            (d, key) => [])
        {
            List = d => d.Pages,
        });
        table.Place(document, grid, new Locator<ToyDoc, Grid>("grid", [], (d, g) => [], (d, key) => []));
        table.Place(grid, cell, new Locator<Grid, Cell>(
            "cell",
            [ValueKinds.Key("ref", "^[A-Z][1-9][0-9]*$")],
            (g, c) => ["A1"],
            (g, key) => [])
        {
            List = g => g.Cells.Values,
        });

        JsonObject actual = Table.Describe(table);
        JsonObject KindOf(string name) => actual["kinds"]!.AsArray()
            .Select(entry => entry!.AsObject())
            .Single(entry => (string?)entry["name"] == name);

        Assert.True((bool?)KindOf("document")["listed"]);
        Assert.True((bool?)KindOf("page")["listed"]);
        Assert.False(KindOf("grid").ContainsKey("listed"));
        Assert.False(KindOf("cell").ContainsKey("listed"));
    }
}
