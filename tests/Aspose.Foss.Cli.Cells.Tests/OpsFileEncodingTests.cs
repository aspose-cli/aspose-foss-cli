using System.Text;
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

    // A file whose BOM names UTF-16 or UTF-32 is decoded as strictly as UTF-8: a lone surrogate or a
    // code point past U+10FFFF would otherwise be written into the workbook as a replacement character.
    [Theory]
    [InlineData("UTF-16 little endian, a lone high surrogate")]
    [InlineData("UTF-16 big endian, a lone low surrogate")]
    [InlineData("UTF-32 little endian, a code point past U+10FFFF")]
    public void Create_with_an_ops_file_that_does_not_decode_in_the_encoding_its_BOM_names_is_OPTION_INVALID_and_writes_nothing(string encoding)
    {
        using var workspace = new Workspace();
        const string Before = "{\"ops\": [{\"set\": \"sheet/Sheet1/cell/A1\", \"props\": {\"value\": \"";
        const string After = "\"}}]}";
        (Encoding text, byte[] broken) = encoding switch
        {
            "UTF-16 little endian, a lone high surrogate" => (Encoding.Unicode, new byte[] { 0x42, 0xD8 }),
            "UTF-16 big endian, a lone low surrogate" => (Encoding.BigEndianUnicode, new byte[] { 0xDC, 0x00 }),
            _ => (Encoding.UTF32, new byte[] { 0x00, 0x00, 0x11, 0x00 }),
        };
        byte[] ops = [.. text.GetPreamble(), .. text.GetBytes(Before), .. broken, .. text.GetBytes(After)];
        string book = workspace.PathOf("book.xlsx");

        Cli.Failure("OPTION_INVALID", 2, "cells", "create", "--ops", workspace.Write("ops.json", ops), "--out", book);

        Assert.False(File.Exists(book));
    }
}
