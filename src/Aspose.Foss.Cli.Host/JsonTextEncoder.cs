using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;

namespace Aspose.Foss.Cli.Host;

/// <summary>
/// Escapes only what JSON requires: the quote, the backslash and control characters. A caller reads a
/// document's text straight from the line, and the encoders of System.Text.Json escape every character
/// outside the basic plane, emoji and rarer CJK included. A lone surrogate is escaped too, since it
/// cannot be written as UTF-8.
/// </summary>
internal sealed unsafe class JsonTextEncoder : JavaScriptEncoder
{
    public static JsonTextEncoder Instance { get; } = new();

    public override int MaxOutputCharactersPerInputCharacter => 6;

    public override bool WillEncode(int unicodeScalar) => unicodeScalar < 0x20 || unicodeScalar is '"' or '\\' || !Rune.IsValid(unicodeScalar);

    public override int FindFirstCharacterToEncode(char* text, int textLength)
    {
        var span = new ReadOnlySpan<char>(text, textLength);
        for (int index = 0; index < span.Length;)
        {
            if (Rune.DecodeFromUtf16(span[index..], out Rune rune, out int used) != OperationStatus.Done || WillEncode(rune.Value))
            {
                return index;
            }

            index += used;
        }

        return -1;
    }

    public override bool TryEncodeUnicodeScalar(int unicodeScalar, char* buffer, int bufferLength, out int numberOfCharactersWritten)
    {
        string escaped = unicodeScalar switch
        {
            '"' => "\\\"",
            '\\' => "\\\\",
            '\n' => "\\n",
            '\r' => "\\r",
            '\t' => "\\t",
            _ => $"\\u{unicodeScalar:X4}",
        };
        bool fits = escaped.AsSpan().TryCopyTo(new Span<char>(buffer, bufferLength));
        numberOfCharactersWritten = fits ? escaped.Length : 0;
        return fits;
    }
}
