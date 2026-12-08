namespace Aspose.Foss.Cli.Core;

/// <summary>A condition of a command that succeeded. An engine's warning uses the engine's own type name as its code.</summary>
public sealed record Warning(string Code, string Message);
