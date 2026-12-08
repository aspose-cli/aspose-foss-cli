using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

/// <summary>The picture of the ops that are written as data.</summary>
internal static class Images
{
    private static readonly Lazy<string> Shared = new(() =>
    {
        string path = Path.Combine(Path.GetTempPath(), "aspose-foss-tests", "cells-picture.png");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, Png.Red(2, 3));
        return path;
    });

    /// <summary>A PNG at a fixed path that lives as long as the test run, for ops written as data.</summary>
    public static string SharedPng => Shared.Value;
}
