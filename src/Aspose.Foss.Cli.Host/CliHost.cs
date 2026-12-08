using System.CommandLine;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>Runs one invocation of the CLI over the products the executable lists.</summary>
public static class CliHost
{
    /// <summary>The host's only entry. Returns the exit code.</summary>
    public static int Run(string[] args, IReadOnlyList<ProductDefinition> products, TextWriter output, TextWriter error)
    {
        var schema = new Command("schema", "List the products and the engine each one runs on.");
        schema.SetAction(_ => output.WriteLine(Describe(products).ToJsonString()));

        var root = new RootCommand("Read, edit and convert documents with the Aspose FOSS engines.") { schema };
        return root.Parse(args).Invoke(new InvocationConfiguration { Output = output, Error = error });
    }

    private static JsonObject Describe(IReadOnlyList<ProductDefinition> products) => new()
    {
        ["version"] = typeof(CliHost).Assembly.GetName().Version!.ToString(3),
        ["products"] = new JsonArray([.. products.Select(product => new JsonObject
        {
            ["id"] = product.Id,
            ["description"] = product.Description,
            ["engine"] = product.Engine,
            ["engineVersion"] = product.EngineVersion(),
        })]),
    };
}
