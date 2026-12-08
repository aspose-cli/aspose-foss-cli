using System.Globalization;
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
                : parameter.Repeatable ? Typed(parameter.Kind, [.. given.Select(word => Value(parameter, word, inputs))])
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
            throw new CliError(ErrorCode.OPTION_INVALID, $"{option} must be between {parameter.Min?.ToString() ?? "-inf"} and {parameter.Max?.ToString() ?? "+inf"}; got {word}.",
                new JsonObject { ["requested"] = word, ["min"] = parameter.Min, ["max"] = parameter.Max });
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
        string text = word.StartsWith('{') ? word : ReadText(word);
        try
        {
            return JsonElement.Parse(text);
        }
        catch (JsonException invalid)
        {
            throw new CliError(ErrorCode.OPTION_INVALID, $"{CommandTree.Spelling(parameter)} is not valid JSON: {invalid.Message}");
        }
    }

    private static string ReadText(string path)
    {
        string full = Path.GetFullPath(path);
        try
        {
            return File.ReadAllText(full);
        }
        catch (Exception cause) when (cause is IOException or UnauthorizedAccessException)
        {
            throw Refusals.FileSystem(ErrorCode.FILE_NOT_FOUND, $"Cannot read {full}.", full, cause);
        }
    }

    private static string Kind(Parameter parameter) => parameter.Kind == ParameterKind.Integer ? "whole number" : "number";

    // Args.All casts to IReadOnlyList<V>, so a repeated value needs an array of its own element type.
    private static Array Typed(ParameterKind kind, object[] items)
    {
        Type element = kind switch
        {
            ParameterKind.Integer => typeof(int),
            ParameterKind.Number => typeof(double),
            ParameterKind.Flag => typeof(bool),
            ParameterKind.Format => typeof(Format),
            ParameterKind.Secret => typeof(Secret),
            ParameterKind.Json => typeof(JsonElement),
            ParameterKind.Text or ParameterKind.Choice or ParameterKind.InputFile => typeof(string),
        };
        var array = Array.CreateInstance(element, items.Length);
        Array.Copy(items, array, items.Length);
        return array;
    }
}
