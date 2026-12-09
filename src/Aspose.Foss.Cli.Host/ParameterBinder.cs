using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>Turns the words a caller wrote for each parameter into the typed values of <see cref="Args"/>.</summary>
internal static class ParameterBinder
{
    /// <param name="words">For each parameter by name, the words given, in the caller's order; a flag that was set has one.</param>
    public static Args Bind(IReadOnlyList<Parameter> parameters, IReadOnlyDictionary<string, IReadOnlyList<string>> words, Inputs inputs)
    {
        var values = new Dictionary<string, object?>();
        foreach (Parameter parameter in parameters)
        {
            IReadOnlyList<string> given = words[parameter.Name];
            object? value = given.Count == 0 ? Absent(parameter)
                : parameter.Repeatable ? Typed([.. given.Select(word => Value(parameter, word, inputs))])
                : Value(parameter, given[0], inputs);
            if (value is not null)
            {
                values[parameter.Name] = value;
            }
        }

        return new Args(values);
    }

    private static object? Absent(Parameter parameter) => parameter.Kind == ParameterKind.Flag ? false : parameter.Default;

    private static object Value(Parameter parameter, string word, Inputs inputs) => parameter.Kind switch
    {
        ParameterKind.Text => word,
        ParameterKind.Integer => InRange(parameter, word, int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out int integer) ? integer : null),
        ParameterKind.Number => InRange(parameter, word, double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && double.IsFinite(number) ? number : null),
        ParameterKind.Flag => true,
        ParameterKind.Choice => Choice(parameter, word),
        ParameterKind.Format => FormatNamed(parameter, word),
        ParameterKind.InputFile => inputs.Admit(word, parameter.Formats!),
        ParameterKind.Secret => inputs.ReadSecret(word),
        ParameterKind.Json => Json(parameter, word),
    };

    private static object InRange(Parameter parameter, string word, double? number)
    {
        string option = CommandTree.Spelling(parameter);
        if (number is not { } value)
        {
            throw Refusals.Invalid($"{option} expects a {Kind(parameter)}, not '{word}'.", word);
        }

        if (value < parameter.Min || value > parameter.Max)
        {
            var details = new JsonObject { ["requested"] = word };
            if (parameter.Min is { } min)
            {
                details["min"] = min;
            }

            if (parameter.Max is { } max)
            {
                details["max"] = max;
            }

            throw new CliError(ErrorCode.OPTION_INVALID, $"{option} {word} is out of range ({CommandTree.Range(parameter)}).", details);
        }

        return parameter.Kind == ParameterKind.Integer ? (object)(int)value : value;
    }

    private static string Choice(Parameter parameter, string word) => parameter.Choices!.Contains(word)
        ? word
        : throw Refusals.Undeclared(ErrorCode.OPTION_INVALID, $"{CommandTree.Spelling(parameter)} does not accept '{word}'.", word, parameter.Choices!);

    private static Format FormatNamed(Parameter parameter, string word) =>
        parameter.Formats!.FirstOrDefault(format => string.Equals(format.Id, word, StringComparison.OrdinalIgnoreCase))
        ?? throw Refusals.Undeclared(ErrorCode.FORMAT_UNSUPPORTED, $"{CommandTree.Spelling(parameter)} does not support the format '{word}'.",
            word, parameter.Formats!.Select(format => format.Id));

    private static JsonElement Json(Parameter parameter, string word)
    {
        string text = word.StartsWith('{') ? word : ReadText(parameter, word);
        try
        {
            return JsonElement.Parse(text);
        }
        catch (JsonException invalid)
        {
            throw new CliError(ErrorCode.OPTION_INVALID, $"{CommandTree.Spelling(parameter)} is not valid JSON: {invalid.Message}");
        }
    }

    // Strict, so a file saved in another code page is refused instead of read as replacement characters
    // that end up in the document. It has the UTF-8 mark so that StreamReader keeps this encoding, rather
    // than a lenient one, for a file that begins with that mark.
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);

    private static string ReadText(Parameter parameter, string path)
    {
        string full = Inputs.FilePath(path);
        try
        {
            using var reader = new StreamReader(full, Utf8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        catch (DecoderFallbackException)
        {
            throw new CliError(ErrorCode.OPTION_INVALID, $"{CommandTree.Spelling(parameter)} names {full}, which is not UTF-8 text. Save it as UTF-8.");
        }
        catch (Exception cause) when (cause is IOException or UnauthorizedAccessException)
        {
            throw Refusals.FileSystem(ErrorCode.FILE_NOT_FOUND, $"Cannot read {full}.", full, cause);
        }
    }

    private static string Kind(Parameter parameter) => parameter.Kind == ParameterKind.Integer ? "whole number" : "number";

    // Args.All casts to IReadOnlyList<V>, so a repeated value needs an array of its own element type;
    // every value of one parameter has the same type, and a repeated one has at least one value.
    private static Array Typed(object[] items)
    {
        var array = Array.CreateInstance(items[0].GetType(), items.Length);
        Array.Copy(items, array, items.Length);
        return array;
    }
}
