using System.CommandLine;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>
/// The host's own command: the catalog of products, and every document that can be asked for by id,
/// one per command and one per document a command publishes.
/// </summary>
internal static class SchemaCommand
{
    private const int Contract = 1;

    public static Command Create(IReadOnlyList<ProductDefinition> products, TextWriter output)
    {
        var id = new Argument<string>("id") { Arity = ArgumentArity.ZeroOrOne, Description = "A document to show, such as pdf/read." };
        var command = new Command("schema", "List the products, or show one command or document by id.") { id };
        command.SetAction(parsed =>
        {
            string? requested = parsed.GetValue(id);
            Wire.WriteLine(output, requested is null ? Catalog(products) : Entry(products, requested));
            return 0;
        });
        return command;
    }

    private static JsonObject Catalog(IReadOnlyList<ProductDefinition> products) => new()
    {
        ["version"] = CliHost.Version,
        ["contract"] = Contract,
        ["products"] = new JsonArray([.. products.Select(product => new JsonObject
        {
            ["id"] = product.Id,
            ["description"] = product.Description,
            ["engine"] = product.Engine,
            ["engineVersion"] = product.EngineVersion(),
            ["commands"] = new JsonArray([.. product.Commands.Select(spec => new JsonObject { ["name"] = spec.Name, ["description"] = spec.Description })]),
            ["documents"] = new JsonArray([.. Entries(product).Select(entry => entry.Id).Order(StringComparer.Ordinal).Select(id => (JsonNode)id)]),
        })]),
    };

    private static JsonNode Entry(IReadOnlyList<ProductDefinition> products, string id)
    {
        var entries = products.SelectMany(Entries).ToDictionary(entry => entry.Id, entry => entry.Write);
        return entries.TryGetValue(id, out Func<JsonNode>? write)
            ? write()
            : throw Refusals.Undeclared(ErrorCode.OPTION_INVALID, $"There is no schema document '{id}'.", id, entries.Keys.Order(StringComparer.Ordinal));
    }

    // A command and a published document with the same name: the command wins, as it is listed first.
    private static IEnumerable<(string Id, Func<JsonNode> Write)> Entries(ProductDefinition product) =>
        product.Commands.Select(spec => ($"{product.Id}/{spec.Name}", (Func<JsonNode>)(() => Describe(spec))))
            .Concat(product.Commands.SelectMany(spec => spec.Documents)
                .Select(document => ($"{product.Id}/{document.Key}", (Func<JsonNode>)document.Value)))
            .DistinctBy(entry => entry.Item1);

    private static JsonObject Describe(CommandSpec spec) => new()
    {
        ["description"] = spec.Description,
        ["parameters"] = new JsonArray([.. spec.Parameters.Select(Describe)]),
        ["output"] = Camel(spec.Output),
        ["result"] = JsonSchemaExporter.GetJsonSchemaAsNode(Wire.Options, spec.ResultType),
    };

    private static JsonObject Describe(Parameter parameter)
    {
        var node = new JsonObject
        {
            ["name"] = parameter.Name,
            ["option"] = CommandTree.Spelling(parameter),
            ["kind"] = Camel(parameter.Kind),
            ["help"] = parameter.Help,
        };
        AddIf(node, "positional", parameter.Positional ? true : null);
        AddIf(node, "required", parameter.Required ? true : null);
        AddIf(node, "repeatable", parameter.Repeatable ? true : null);
        AddIf(node, "choices", parameter.Choices is null ? null : new JsonArray([.. parameter.Choices.Select(choice => (JsonNode)choice)]));
        AddIf(node, "formats", parameter.Formats is null ? null : new JsonArray([.. parameter.Formats.Select(Describe)]));
        AddIf(node, "min", parameter.Min);
        AddIf(node, "max", parameter.Max);
        AddIf(node, "default", parameter.Default is null ? null : Wire.ToNode(parameter.Default));
        return node;
    }

    private static JsonObject Describe(Format format)
    {
        var node = new JsonObject { ["id"] = format.Id, ["extensions"] = new JsonArray([.. format.Extensions.Select(extension => (JsonNode)extension)]) };
        AddIf(node, "fileSet", format.FileSet ? true : null);
        return node;
    }

    private static void AddIf(JsonObject node, string name, JsonNode? value)
    {
        if (value is not null)
        {
            node[name] = value;
        }
    }

    private static string Camel<T>(T value)
        where T : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
