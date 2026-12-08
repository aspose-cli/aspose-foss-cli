namespace Aspose.Foss.Cli.Core;

/// <summary>What a product declares about itself. The host derives everything it shows from it.</summary>
/// <param name="EngineVersion">Read on use, so that listing the products loads no engine.</param>
public sealed record ProductDefinition(
    string Id,
    string Description,
    string Engine,
    Func<string> EngineVersion);
