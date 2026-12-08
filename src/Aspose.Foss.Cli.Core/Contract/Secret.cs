namespace Aspose.Foss.Cli.Core;

/// <summary>A password. It never reaches a log, a message or a result by accident: its text form is a mask.</summary>
public sealed class Secret(string value)
{
    /// <summary>The password itself. Call it only on the line that hands it to the engine.</summary>
    public string Reveal() => value;

    public override string ToString() => "***";
}
