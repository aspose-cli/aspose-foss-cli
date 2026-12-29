using System.CommandLine;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>
/// The host's own command: the catalog of products, and every document that can be asked for by id,
/// one per command and one per document a product publishes.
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

    private static IEnumerable<(string Id, Func<JsonNode> Write)> Entries(ProductDefinition product) =>
        product.Commands.Select(spec => ($"{product.Id}/{spec.Name}", (Func<JsonNode>)(() => Describe(spec))))
            .Concat(product.Documents.Select(document => ($"{product.Id}/{document.Key}", (Func<JsonNode>)document.Value)));

    private static JsonObject Describe(CommandSpec spec)
    {
        string output = spec.Output == OutputKind.File && OutputTarget.MayWriteFileSet(spec)
            ? "fileOrDirectory"
            : Camel(spec.Output);
        IReadOnlyList<Parameter> outputOptions = OutputTarget.OptionsFor(spec);
        var node = new JsonObject
        {
            ["description"] = spec.Description,
            ["parameters"] = new JsonArray([.. spec.Parameters.Select(Describe)]),
            ["output"] = output,
        };
        AddIf(node, "outputOptions", outputOptions.Count == 0 ? null : new JsonArray([.. outputOptions.Select(Describe)]));
        AddIf(node, "writes", spec.Writes is { Count: > 0 } writes ? new JsonArray([.. writes.Select(Describe)]) : null);
        node["result"] = ResultSchema(spec);
        return node;
    }

    // The schema describes the whole result line: the command's properties, then what the host adds.
    private static JsonNode ResultSchema(CommandSpec spec)
    {
        JsonObject schema = JsonSchemaExporter.GetJsonSchemaAsNode(Wire.Options, spec.ResultType,
            new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true, TransformSchemaNode = OmitNullable }).AsObject();

        var properties = (JsonObject)(schema["properties"] ??= new JsonObject());
        var required = (JsonArray)(schema["required"] ??= new JsonArray());
        bool file = spec.Output == OutputKind.File;
        bool fileSet = file && OutputTarget.MayWriteFileSet(spec);
        if (file)
        {
            properties["output"] = Written();
        }

        if (spec.Output == OutputKind.Directory || fileSet)
        {
            properties["outputs"] = ArrayOf(Written());
        }

        // Which of the two a file-set command writes depends on the format chosen, so neither is required then.
        if (file && !fileSet)
        {
            required.Add("output");
        }

        if (spec.Output == OutputKind.Directory)
        {
            required.Add("outputs");
        }

        properties["warnings"] = ArrayOf(ObjectOf(("code", "string"), ("message", "string")));
        return schema;
    }

    private static JsonObject Written() => ObjectOf(("path", "string"), ("sizeBytes", "integer"));

    private static JsonObject ObjectOf(params (string Name, string Type)[] fields) => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject(fields.Select(field => KeyValuePair.Create(field.Name, (JsonNode?)new JsonObject { ["type"] = field.Type }))),
        ["required"] = new JsonArray([.. fields.Select(field => (JsonNode)field.Name)]),
    };

    private static JsonObject ArrayOf(JsonNode items) => new() { ["type"] = "array", ["items"] = items };

    // A null property is never written, so the schema describes it as optional and never null.
    // Whether a property may be null is read from its type, not from the shape the exporter gave it.
    private static JsonNode OmitNullable(JsonSchemaExporterContext context, JsonNode node)
    {
        bool nullable = context.PropertyInfo is { IsGetNullable: true };
        if (node is not JsonObject schema)
        {
            // The exporter describes a property that holds any JSON as true, which null satisfies too.
            return nullable ? new JsonObject { ["type"] = new JsonArray("object", "array", "string", "number", "boolean") } : node;
        }

        if (nullable && schema["type"] is JsonArray types)
        {
            string[] kept = [.. types.Select(static type => type!.GetValue<string>()).Where(static type => type != "null")];
            schema["type"] = kept.Length == 1 ? kept[0] : new JsonArray([.. kept.Select(static type => (JsonNode)type)]);
        }

        if (schema["required"] is JsonArray required)
        {
            HashSet<string> optional = [.. context.TypeInfo.Properties.Where(static property => property.IsGetNullable).Select(static property => property.Name)];
            foreach (JsonNode? name in required.Where(name => optional.Contains(name!.GetValue<string>())).ToList())
            {
                required.Remove(name);
            }
        }

        return schema;
    }

    private static JsonObject Describe(Parameter parameter)
    {
        var node = new JsonObject
        {
            ["name"] = parameter.Name,
            ["option"] = ParameterBinder.Spelling(parameter),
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
