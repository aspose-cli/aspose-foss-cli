using System.Text;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Host.Tests;

// An ops document is a file an agent writes; on Chinese Windows the default encoding is GBK, which
// the host must refuse rather than read as UTF-8 and write the garbage into a document.
public class JsonFileEncodingTests
{
    private const string Spec = """{"text":"中文 – é 𠮷"}""";

    private static readonly Encoding Utf32BigEndian = new UTF32Encoding(bigEndian: true, byteOrderMark: true);

    public static TheoryData<string> Encodings =>
        ["UTF-8", "UTF-8 with a BOM", "UTF-16 little endian with a BOM", "UTF-16 big endian with a BOM", "UTF-32 little endian with a BOM", "UTF-32 big endian with a BOM"];

    [Theory]
    [MemberData(nameof(Encodings))]
    public void A_json_file_in_UTF_8_or_in_the_encoding_its_BOM_names_is_read_as_its_text(string encoding)
    {
        using var workspace = new Workspace();
        byte[] bytes = encoding switch
        {
            "UTF-8" => Encoding.UTF8.GetBytes(Spec),
            "UTF-8 with a BOM" => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(Spec)],
            "UTF-16 little endian with a BOM" => [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(Spec)],
            "UTF-32 little endian with a BOM" => [.. Encoding.UTF32.GetPreamble(), .. Encoding.UTF32.GetBytes(Spec)],
            "UTF-32 big endian with a BOM" => [.. Utf32BigEndian.GetPreamble(), .. Utf32BigEndian.GetBytes(Spec)],
            _ => [.. Encoding.BigEndianUnicode.GetPreamble(), .. Encoding.BigEndianUnicode.GetBytes(Spec)],
        };

        JsonObject result = Expect.Success(Toy.Run("toy", "bind", "--spec", workspace.Write("spec.json", bytes)));

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Spec), result["spec"]), result.ToJsonString());
    }

    [Fact]
    public void A_json_file_that_is_not_UTF_8_is_OPTION_INVALID_saying_to_save_it_as_UTF_8()
    {
        using var workspace = new Workspace();
        // {"text":"中文"} in GBK: D6 D0 and CE C4 are no UTF-8 sequences.
        byte[] gbk = [.. "{\"text\":\""u8, 0xD6, 0xD0, 0xCE, 0xC4, .. "\"}"u8];

        JsonObject error = Expect.Failure(Toy.Run("toy", "bind", "--spec", workspace.Write("spec.json", gbk)), "OPTION_INVALID", 2);

        Assert.Contains("UTF-8", (string?)error["message"]);
    }
}
