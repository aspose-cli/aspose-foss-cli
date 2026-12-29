namespace Aspose.Foss.Cli.Core;

/// <summary>Everything one invocation of a command is given.</summary>
/// <param name="Args">The bound parameters: an input file is a full path already admitted, a secret is already read.</param>
/// <param name="Stage">When the command writes: a new, empty directory beside the target. The command writes nowhere else.</param>
/// <param name="FileName">When the command writes one file: the name it has at the target. The command writes it under that name in the stage.</param>
/// <param name="Inputs">What an operation document names and the command line did not.</param>
/// <param name="Warn">Reports a condition of a command that still succeeds.</param>
public sealed record Call(Args Args, string? Stage, string? FileName, IInputs Inputs, Action<Warning> Warn)
{
    /// <summary>Where a command that writes one file writes it.</summary>
    public string OutputFile => Path.Combine(Stage!, FileName!);
}

/// <summary>The outside things an operation document names. The host implements it with the checks it makes of the command line.</summary>
public interface IInputs
{
    /// <summary>Checks a path as the host checks an input file of the command line and returns its full path.</summary>
    string Admit(string path, IReadOnlyList<Format> formats);

    byte[] ReadFile(string admittedPath);

    /// <summary>Reads an admitted local text file as strict UTF-8 or the UTF-16/UTF-32 its byte order mark names.</summary>
    string ReadText(string admittedPath);

    /// <summary>The secret an environment variable holds.</summary>
    Secret ReadSecret(string variable);
}
