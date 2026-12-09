using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// Cells has no edit, and an agent that tries one writes the options an edit would take: it must be
// told the command is unknown and what the commands are, not that --ops is.
public class NoEditCommandTests
{
    [Fact]
    public void Edit_with_the_options_an_edit_takes_is_USAGE_ERROR_naming_edit_and_the_commands_Cells_has()
    {
        using var workspace = new Workspace();
        string book = Book.Write(workspace);
        string ops = workspace.Write("ops.json", Cli.OpsDocument("""{"set": "sheet/Data/cell/A1", "props": {"value": "x"}}"""));
        string output = workspace.PathOf("out.xlsx");

        JsonObject error = Cli.Failure("USAGE_ERROR", 2, "cells", "edit", book, "--ops", ops, "--out", output);

        Assert.Equal("edit", (string?)error["details"]!["requested"]);
        Assert.Equal(["convert", "create", "read", "search"], Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
        Assert.False(File.Exists(output));
    }
}
