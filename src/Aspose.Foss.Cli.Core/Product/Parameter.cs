namespace Aspose.Foss.Cli.Core;

/// <summary>The forms a command's parameter takes. The host turns each into a command-line option and binds its value.</summary>
public enum ParameterKind
{
    Text,
    Integer,
    Number,
    Flag,
    Choice,
    Format,
    InputFile,
    Secret,
    Json,
}

/// <summary>One parameter of a command. What it accepts is stated here and nowhere else.</summary>
public sealed record Parameter(string Name, string Help, ParameterKind Kind)
{
    public bool Positional { get; init; }

    public bool Required { get; init; }

    /// <summary>The parameter may be given several times; the values keep the caller's order.</summary>
    public bool Repeatable { get; init; }

    /// <summary>Every value a <see cref="ParameterKind.Choice"/> accepts.</summary>
    public IReadOnlyList<string>? Choices { get; init; }

    /// <summary>What an <see cref="ParameterKind.InputFile"/> may be, or what a <see cref="ParameterKind.Format"/> may name.</summary>
    public IReadOnlyList<Format>? Formats { get; init; }

    public double? Min { get; init; }

    public double? Max { get; init; }

    public object? Default { get; init; }
}
