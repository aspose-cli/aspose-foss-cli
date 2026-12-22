using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>What a product declares about itself. The host derives everything it shows from it.</summary>
/// <param name="EngineVersion">Read on use: only <c>schema</c> asks for it.</param>
/// <param name="Commands">The one list of what the product does. A command that is not listed does not exist.</param>
/// <param name="Translate">
/// Names an exception the engine threw, such as a wrong password. Null leaves it an
/// <see cref="ErrorCode.ENGINE_ERROR"/> with the engine's own words.
/// </param>
public sealed record ProductDefinition(
    string Id,
    string Description,
    string Engine,
    Func<string> EngineVersion,
    IReadOnlyList<CommandSpec> Commands,
    Func<Exception, CliError?> Translate)
{
    /// <summary>
    /// The product's page of the agent Skill, in Markdown: what an agent needs to know that the schema
    /// cannot say. Read on use: only <c>skill install</c> asks for it. Without it the Skill has no such page.
    /// </summary>
    public Func<string>? SkillPage { get; init; }

    /// <summary>Further documents this product publishes through <c>schema</c>, by name, such as <c>ops</c>.</summary>
    public IReadOnlyDictionary<string, Func<JsonObject>> Documents { get; init; } = new Dictionary<string, Func<JsonObject>>();
}
