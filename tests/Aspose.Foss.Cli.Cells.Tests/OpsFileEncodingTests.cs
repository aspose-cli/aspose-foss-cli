using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

public class OpsFileEncodingTests
{
    // An ops file saved by Chinese Windows' default encoding, GBK, was read as UTF-8 and its garbage
    // written into the workbook: the whole document is refused before anything is written.
    [Fact]
    public void Create_with_an_ops_file_that_is_not_UTF_8_is_OPTION_INVALID_and_writes_nothing()
    {
        using var workspace = new Workspace();
        // The value is 中文 in GBK: D6 D0 and CE C4 are no UTF-8 sequences.
        byte[] gbk = [.. "{\"ops\": [{\"set\": \"sheet/Sheet1/cell/A1\", \"props\": {\"value\": \""u8, 0xD6, 0xD0, 0xCE, 0xC4, .. "\"}}]}"u8];
        string book = workspace.PathOf("book.xlsx");

        Cli.Failure("OPTION_INVALID", 2, "cells", "create", "--ops", workspace.Write("ops.json", gbk), "--out", book);

        Assert.False(File.Exists(book));
    }
}
