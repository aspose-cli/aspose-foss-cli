using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

public sealed class CommandTests : IDisposable
{
    private readonly Workspace workspace = new();

    public void Dispose() => workspace.Dispose();

    [Fact]
    public void The_product_offers_read_search_create_and_convert_and_no_edit()
    {
        JsonObject error = Cli.Failure("USAGE_ERROR", 2, "cells", "edit");

        Assert.Equal("edit", (string?)error["details"]!["requested"]);
        Assert.Equal(["convert", "create", "read", "search"], Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Create_takes_no_input_workbook_so_no_existing_workbook_is_written_again()
    {
        JsonArray parameters = Cli.Success("schema", "cells/create")["parameters"]!.AsArray();

        Assert.Equal(["ops"], parameters.Select(parameter => (string)parameter!["name"]!));
        JsonObject error = Cli.Failure("USAGE_ERROR", 2, "cells", "create", Book.Write(workspace), "--out", workspace.PathOf("copy.xlsx"));
        Assert.False(File.Exists(workspace.PathOf("copy.xlsx")), error.ToJsonString());
    }

    [Theory]
    [InlineData("read")]
    [InlineData("search", "--pattern", "hello")]
    public void Reading_or_searching_a_workbook_leaves_its_bytes_as_they_were(string command, params string[] options)
    {
        string book = RichBook.Write(workspace.PathOf("rich.xlsx"));
        byte[] before = File.ReadAllBytes(book);
        DateTime written = File.GetLastWriteTimeUtc(book);

        Cli.Success(["cells", command, book, .. options]);
        Cli.Success(["cells", command, book, "--at", $"sheet/{RichBook.Sheet}/range/A1:J30", .. options]);

        Assert.Equal(before, File.ReadAllBytes(book));
        Assert.Equal(written, File.GetLastWriteTimeUtc(book));
        Assert.Equal(["rich.xlsx"], Directory.GetFileSystemEntries(workspace.Root).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("read")]
    [InlineData("search", "--pattern", "x")]
    [InlineData("convert", "--to", "pdf", "--out", "out.pdf")]
    public void No_command_takes_a_password(string command, params string[] options)
    {
        string book = Book.Write(workspace);

        JsonObject error = Cli.Failure("USAGE_ERROR", 2, ["cells", command, book, .. options, "--password-env", "PATH"]);

        Assert.Equal("--password-env", (string?)error["details"]!["requested"]);
    }

    [Fact]
    public void Create_writes_xlsx_only_and_refuses_another_extension_before_writing()
    {
        string csv = workspace.PathOf("new.csv");

        JsonObject error = Cli.Failure("FORMAT_UNSUPPORTED", 6, "cells", "create", "--out", csv);

        Assert.Equal((".csv", ".xlsx"), ((string?)error["details"]!["requested"], Assert.Single(Expect.Strings(error["details"]!["available"]))));
        Assert.False(File.Exists(csv));
    }

    [Fact]
    public void A_created_workbook_is_the_engine_s_new_workbook_reported_as_unencrypted_xlsx()
    {
        string book = workspace.PathOf("new.xlsx");

        JsonObject result = Cli.Success("cells", "create", "--out", book);

        Assert.Equal(("xlsx", false), ((string?)result["format"], (bool)result["encrypted"]!));
        Assert.Empty(result["ops"]!.AsArray());
        using var workbook = new Aspose.Cells_FOSS.Workbook(book);
        Assert.Equal(["Sheet1"], workbook.Worksheets.Select(sheet => sheet.Name));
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
        Assert.Equal([".xlsx"], Expect.Strings(error["details"]!["available"]));
    }
}
