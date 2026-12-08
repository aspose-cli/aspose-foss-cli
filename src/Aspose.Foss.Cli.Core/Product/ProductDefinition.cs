namespace Aspose.Foss.Cli.Core;

/// <summary>What a product declares about itself. The host derives everything it shows from it.</summary>
/// <param name="EngineVersion">Read on use, so that running one product loads no other product's engine.</param>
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
    Func<Exception, CliError?> Translate);
