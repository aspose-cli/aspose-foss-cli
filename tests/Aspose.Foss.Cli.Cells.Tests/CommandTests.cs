using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

public sealed class CommandTests : IDisposable
{
    private readonly Workspace workspace = new();

    public void Dispose() => workspace.Dispose();

    [Theory]
    [InlineData("create")]
    [InlineData("edit")]
    public void The_product_has_no_create_or_edit_and_offers_exactly_read_and_search(string command)
    {
        JsonObject error = Cli.Failure("USAGE_ERROR", 2, "cells", command);

        Assert.Equal(command, (string?)error["details"]!["requested"]);
        Assert.Equal(["read", "search"], Cli.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("read")]
    [InlineData("search", "--pattern", "x")]
    public void Neither_command_takes_a_password(string command, params string[] options)
    {
        string book = Book.Write(workspace);

        JsonObject error = Cli.Failure("USAGE_ERROR", 2, ["cells", command, book, .. options, "--password-env", "PATH"]);

        Assert.Equal("--password-env", (string?)error["details"]!["requested"]);
    }

    [Fact]
    public void A_file_that_is_not_a_workbook_is_corrupt()
    {
        string path = workspace.Write("notes.xlsx", "not a workbook");

        Cli.Failure("FILE_CORRUPT", 3, "cells", "read", path);
    }

    [Theory]
    [InlineData(".csv")]
    [InlineData(".xlsm")]
    public void An_extension_other_than_xlsx_is_refused_before_the_file_is_read(string extension)
    {
        string path = workspace.Write("notes" + extension, "not a workbook");

        JsonObject error = Cli.Failure("FORMAT_UNSUPPORTED", 6, "cells", "read", path);

        Assert.Equal(extension, (string?)error["details"]!["requested"]);
        Assert.Equal([".xlsx"], Cli.Strings(error["details"]!["available"]));
    }
}
