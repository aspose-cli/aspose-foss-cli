using System.Reflection;

namespace Aspose.Foss.Cli.Core;

/// <summary>A text file built into an assembly: every <c>Skill/*.md</c> of a project is, under its file name.</summary>
public static class EmbeddedText
{
    /// <summary>The text with LF line ends, whatever the checkout it was built from had.</summary>
    public static string Read(Assembly assembly, string name)
    {
        using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }
}
