using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Pdf.Tests;

public class SchemaTests
{
    [Fact]
    public void The_listing_shows_the_slices_six_commands_and_one_document_each_plus_ops()
    {
        JsonObject listing = Cli.Success(Cli.Run("schema"));

        JsonNode product = Assert.Single(listing["products"]!.AsArray(), item => (string?)item!["id"] == "pdf")!;
        Assert.Equal("Aspose.PDF.FOSS", (string?)product["engine"]);
        Assert.Equal(["create", "edit", "merge", "read", "render", "search"], Cli.Names(product["commands"]).Order(StringComparer.Ordinal));
        Assert.Equal(
            ["pdf/create", "pdf/edit", "pdf/merge", "pdf/ops", "pdf/read", "pdf/render", "pdf/search"],
            Cli.Strings(product["documents"]));
    }

    [Fact]
    public void The_ops_document_has_the_document_and_page_kinds_with_exactly_their_rows()
    {
        JsonObject ops = Cli.Success(Cli.Run("schema", "pdf/ops"));

        Assert.Equal("document", (string?)ops["root"]);
        JsonObject[] kinds = Cli.Objects(ops["kinds"]);
        Assert.Equal(["document", "page"], kinds.Select(kind => (string)kind["name"]!).Order(StringComparer.Ordinal));

        JsonObject document = Kind(kinds, "document");
        Assert.Equal(["document"], Cli.Strings(document["addresses"]));
        Assert.Equal((true, false, false), Flags(document, "listed", "delete", "move"));
        Assert.Equal(
            [("author", "string", true, false), ("pageCount", "integer", false, false), ("title", "string", true, false)],
            Rows(document));

        JsonObject page = Kind(kinds, "page");
        Assert.Equal(["page/<ordinal>"], Cli.Strings(page["addresses"]));
        Assert.Equal((true, true, false), Flags(page, "listed", "delete", "move"));
        Assert.Equal(
            [("height", "number", false, false), ("rotation", "string", true, false), ("text", "string", false, true), ("width", "number", false, false)],
            Rows(page));
        JsonObject rotation = Assert.Single(Cli.Objects(page["rows"]), row => (string?)row["name"] == "rotation");
        Assert.Equal(["None", "on180", "on270", "on90"], Cli.Strings(rotation["value"]!["enum"]).Order(StringComparer.Ordinal));
        Assert.All(kinds.SelectMany(kind => Cli.Objects(kind["rows"])), row => Assert.False(row.ContainsKey("only")));
    }

    [Fact]
    public void The_ops_document_has_one_add_a_page_in_the_document_with_an_optional_width_and_height()
    {
        JsonObject ops = Cli.Success(Cli.Run("schema", "pdf/ops"));

        JsonObject add = Assert.Single(Cli.Objects(ops["adds"]));
        Assert.Equal(("page", "document", "page"), ((string?)add["name"], (string?)add["in"], (string?)add["makes"]));
        Assert.Equal([("width", "value", false), ("height", "value", false)], Arguments(add));
        Assert.All(Cli.Objects(add["args"]), argument => Assert.Contains("number", Types(argument["value"])));
    }

    [Fact]
    public void The_ops_document_has_exactly_the_four_actions_with_their_arguments()
    {
        JsonObject ops = Cli.Success(Cli.Run("schema", "pdf/ops"));

        JsonObject[] actions = Cli.Objects(ops["actions"]);
        Assert.Equal(["add_text", "decrypt", "encrypt", "insert_pages"], actions.Select(action => (string)action["name"]!).Order(StringComparer.Ordinal));

        JsonObject addText = Action(actions, "add_text");
        Assert.Equal([("page", "address", true), ("text", "value", true), ("x", "value", true), ("y", "value", true)], Arguments(addText));
        Assert.Equal(["page"], Cli.Strings(Argument(addText, "page")["kinds"]));
        Assert.Contains("string", Types(Argument(addText, "text")["value"]));
        Assert.Contains("number", Types(Argument(addText, "x")["value"]));
        Assert.Contains("number", Types(Argument(addText, "y")["value"]));

        Assert.Equal([("source", "document", true), ("sourcePasswordEnv", "passwordEnv", false)], Arguments(Action(actions, "insert_pages")));
        Assert.Equal([("passwordEnv", "passwordEnv", true)], Arguments(Action(actions, "encrypt")));
        Assert.Empty(Arguments(Action(actions, "decrypt")));
    }

    [Fact]
    public void Render_takes_a_pdf_a_png_or_jpeg_format_a_dpi_from_72_to_600_pages_and_a_password_and_writes_a_directory()
    {
        JsonObject render = Cli.Success(Cli.Run("schema", "pdf/render"));

        Assert.Equal("directory", (string?)render["output"]);
        Assert.Equal(["dpi", "file", "pages", "password", "to"], Cli.Names(render["parameters"]).Order(StringComparer.Ordinal));
        JsonObject file = Parameter(render, "file");
        Assert.Equal(("inputFile", true, true), ((string?)file["kind"], (bool?)file["positional"], (bool?)file["required"]));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""[{"id": "pdf", "extensions": [".pdf"]}]"""), file["formats"]), file.ToJsonString());
        JsonObject to = Parameter(render, "to");
        Assert.Equal(("format", true), ((string?)to["kind"], (bool?)to["required"]));
        Assert.Equal(["jpeg", "png"], Cli.Objects(to["formats"]).Select(format => (string)format["id"]!).Order(StringComparer.Ordinal));
        JsonObject dpi = Parameter(render, "dpi");
        Assert.Equal(("integer", 72.0, 600.0, 150), ((string?)dpi["kind"], (double)dpi["min"]!, (double)dpi["max"]!, (int)dpi["default"]!));
        Assert.Equal("text", (string?)Parameter(render, "pages")["kind"]);
        Assert.Equal(("secret", "--password-env"), ((string?)Parameter(render, "password")["kind"], (string?)Parameter(render, "password")["option"]));
    }

    [Fact]
    public void Merge_takes_one_repeatable_positional_pdf_input_named_file_and_writes_a_file()
    {
        JsonObject merge = Cli.Success(Cli.Run("schema", "pdf/merge"));

        Assert.Equal("file", (string?)merge["output"]);
        JsonObject input = Assert.Single(Cli.Objects(merge["parameters"]));
        Assert.Equal("file", (string?)input["name"]);
        Assert.Equal(("inputFile", true, true, true), ((string?)input["kind"], (bool?)input["positional"], (bool?)input["repeatable"], (bool?)input["required"]));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""[{"id": "pdf", "extensions": [".pdf"]}]"""), input["formats"]), input.ToJsonString());
    }

    [Theory]
    [InlineData("read", true)]
    [InlineData("search", true)]
    [InlineData("edit", true)]
    [InlineData("create", false)]
    public void The_table_commands_that_open_a_file_take_a_password_variable(string command, bool takesPassword)
    {
        JsonObject document = Cli.Success(Cli.Run("schema", "pdf/" + command));

        JsonObject? password = Cli.Objects(document["parameters"]).SingleOrDefault(parameter => (string?)parameter["name"] == "password");
        Assert.Equal(takesPassword, password is not null);
        if (password is not null)
        {
            Assert.Equal(("secret", "--password-env"), ((string?)password["kind"], (string?)password["option"]));
        }
    }

    private static JsonObject Kind(JsonObject[] kinds, string name) => Assert.Single(kinds, kind => (string?)kind["name"] == name);

    private static JsonObject Action(JsonObject[] actions, string name) => Assert.Single(actions, action => (string?)action["name"] == name);

    private static JsonObject Parameter(JsonObject document, string name) =>
        Assert.Single(Cli.Objects(document["parameters"]), parameter => (string?)parameter["name"] == name);

    private static JsonObject Argument(JsonObject owner, string name) =>
        Assert.Single(Cli.Objects(owner["args"]), argument => (string?)argument["name"] == name);

    private static (bool, bool, bool) Flags(JsonObject entry, string first, string second, string third) =>
        (Flag(entry, first), Flag(entry, second), Flag(entry, third));

    /// <summary>The CLI writes a boolean only when it is true.</summary>
    private static bool Flag(JsonObject entry, string name) => entry.ContainsKey(name) && (bool)entry[name]!;

    /// <summary>Each row as its name, the non-null JSON type of its value, whether it is set and whether it is searched.</summary>
    private static (string, string, bool, bool)[] Rows(JsonObject kind) =>
        [.. Cli.Objects(kind["rows"])
            .Select(row => ((string)row["name"]!, Assert.Single(Types(row["value"]), type => type != "null"), Flag(row, "set"), Flag(row, "searched")))
            .OrderBy(row => row.Item1, StringComparer.Ordinal)];

    private static (string, string, bool)[] Arguments(JsonObject owner) =>
        [.. Cli.Objects(owner["args"]).Select(argument => ((string)argument["name"]!, (string)argument["form"]!, Flag(argument, "required")))];

    /// <summary>The JSON types a value's schema admits, whether written as one name or as a list.</summary>
    private static string[] Types(JsonNode? value) => value!["type"] switch
    {
        JsonArray list => [.. list.Select(type => (string)type!)],
        JsonNode one => [(string)one!],
        null => [],
    };
}
