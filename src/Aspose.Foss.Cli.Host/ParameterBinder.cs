using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>Turns the words a caller wrote for each parameter into the typed values of <see cref="Args"/>.</summary>
internal static class ParameterBinder
{
    /// <summary>How a parameter is written on the command line.</summary>
    public static string Spelling(Parameter parameter) =>
        parameter.Positional ? $"<{parameter.Name}>"
        : parameter.Kind == ParameterKind.Secret ? $"--{parameter.Name}-env"
        : $"--{parameter.Name}";

    /// <summary>The bounds a parameter declares, as its help and its range error name them; null when it declares none.</summary>
    public static string? Range(Parameter parameter) => (parameter.Min, parameter.Max) switch
    {
        ({ } min, { } max) => $"{min} to {max}",
        ({ } min, null) => $"min {min}",
        (null, { } max) => $"max {max}",
        (null, null) => null,
    };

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
        ParameterKind.Flag => true,
        ParameterKind.Choice => Choice(parameter, word),
        ParameterKind.Format => FormatNamed(parameter, word),
        ParameterKind.InputFile => inputs.Admit(word, parameter.Formats!),
        ParameterKind.Secret => inputs.ReadSecret(word),
        ParameterKind.Json => Json(parameter, word),
    };

    private static int InRange(Parameter parameter, string word, int? number)
    {
        string option = Spelling(parameter);
        if (number is not { } value)
        {
            throw Refusals.Invalid($"{option} expects a whole number, not '{word}'.", word);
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

            throw new CliError(ErrorCode.OPTION_INVALID, $"{option} {word} is out of range ({Range(parameter)}).", details);
        }

        return value;
    }

    private static string Choice(Parameter parameter, string word) => parameter.Choices!.Contains(word)
        ? word
        : throw Refusals.Undeclared(ErrorCode.OPTION_INVALID, $"{Spelling(parameter)} does not accept '{word}'.", word, parameter.Choices!);

    private static Format FormatNamed(Parameter parameter, string word) =>
        parameter.Formats!.FirstOrDefault(format => string.Equals(format.Id, word, StringComparison.OrdinalIgnoreCase))
        ?? throw Refusals.Undeclared(ErrorCode.FORMAT_UNSUPPORTED, $"{Spelling(parameter)} does not support the format '{word}'.",
            word, parameter.Formats!.Select(format => format.Id));

    private static JsonElement Json(Parameter parameter, string word)
    {
        string option = Spelling(parameter);
        string text = word.AsSpan().TrimStart().StartsWith("{") ? word : Inputs.ReadText(word, option);
        try
        {
            JsonElement parsed = JsonElement.Parse(text);
            // System.Text.Json defers string unescaping until access; validate eagerly so lone surrogates fail here.
            ValidateStrings(parsed);
            return parsed;
        }
        catch (Exception invalid) when (invalid is JsonException or InvalidOperationException)
        {
            throw new CliError(ErrorCode.OPTION_INVALID, $"{option} is not valid JSON: {invalid.Message}");
        }
    }

    private static void ValidateStrings(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                _ = element.GetString();
                break;
            case JsonValueKind.Object:
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    _ = property.Name;
                    ValidateStrings(property.Value);
                }
                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                {
                    ValidateStrings(item);
                }
                break;
        }
    }

    // Args.All casts to IReadOnlyList<V>, so a repeated value needs an array of its own element type;
    // every value of one parameter has the same type, and a repeated one has at least one value.
    private static Array Typed(object[] items)
    {
        var array = Array.CreateInstance(items[0].GetType(), items.Length);
        Array.Copy(items, array, items.Length);
        return array;
    }
}
