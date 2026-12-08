using System.Text.Json.Nodes;

namespace Aspose.Foss.Cli.Core;

/// <summary>What a command writes. The host adds the output options and publishes what the command staged.</summary>
public enum OutputKind
{
    None,
    File,
    Directory,
}

/// <summary>
/// One command: what it takes, what it writes and what it returns. The command line, the help,
/// <c>schema</c> and every refusal of something undeclared come from this declaration.
/// </summary>
/// <param name="Output">A command whose chosen target format is a file set writes a directory instead of a file.</param>
public abstract record CommandSpec(string Name, string Description, IReadOnlyList<Parameter> Parameters, OutputKind Output)
{
    /// <summary>Known before the command runs, so the schema of its result can be published.</summary>
    public abstract Type ResultType { get; }

    public abstract object Run(Call call);

    /// <summary>
    /// The format of the file the command writes, when it is always the same one. With it, or with a
    /// <see cref="ParameterKind.Format"/> parameter, the host refuses an output of another extension.
    /// </summary>
    public Format? Writes { get; init; }

    /// <summary>Further documents this command publishes through <c>schema</c>, by name, such as <c>ops</c>.</summary>
    public IReadOnlyDictionary<string, Func<JsonObject>> Documents { get; init; } = new Dictionary<string, Func<JsonObject>>();
}

/// <inheritdoc/>
public sealed record CommandSpec<R>(
    string Name,
    string Description,
    IReadOnlyList<Parameter> Parameters,
    OutputKind Output,
    Func<Call, R> Handler) : CommandSpec(Name, Description, Parameters, Output)
    where R : notnull
{
    public override Type ResultType => typeof(R);

    public override object Run(Call call) => Handler(call);
}
