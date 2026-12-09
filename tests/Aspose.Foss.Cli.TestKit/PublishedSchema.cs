using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit;

namespace Aspose.Foss.Cli.TestKit;

/// <summary>
/// Checks JSON against a schema the CLI publishes, in the keywords those schemas use: type, enum,
/// pattern, required, properties and items. Stricter than JSON Schema in one point: where a schema
/// lists properties, a member it does not list is a violation, since the schema is all a caller is
/// told about the JSON. An object whose schema lists none, such as the props of an object, takes any.
/// </summary>
public static class PublishedSchema
{
    /// <summary>Fails, naming every violation and where it is, unless the value satisfies the schema.</summary>
    public static void AssertSatisfies(JsonNode schema, JsonNode? value, string where = "$")
    {
        string[] violations = [.. Violations(schema, value, where)];
        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }

    /// <summary>Fails unless the result satisfies the result schema its command publishes.</summary>
    /// <param name="command">The command's id in <c>schema</c>, such as <c>pdf/read</c>.</param>
    public static void AssertResultSatisfies(Func<string[], CliRun> cli, string command, JsonObject result)
    {
        JsonNode schema = Expect.Success(cli(["schema", command]))["result"]!;
        // A result schema without properties would take any member, and so prove nothing about the result.
        Assert.True(schema["properties"] is JsonObject, $"{command} publishes a result schema without properties: {schema.ToJsonString()}");
        AssertSatisfies(schema, result, command);
    }

    private static IEnumerable<string> Violations(JsonNode schema, JsonNode? value, string where)
    {
        string[] types = schema["type"] switch
        {
            JsonArray list => Expect.Strings(list),
            JsonNode one => [(string)one!],
            null => [],
        };
        if (types.Length > 0 && !types.Any(type => Is(type, value)))
        {
            yield return $"{where} is {Text(value)}, the schema wants {string.Join(" or ", types)}";
            yield break;
        }

        if (schema["enum"] is JsonArray choices && !choices.Any(choice => JsonNode.DeepEquals(choice, value)))
        {
            yield return $"{where} is {Text(value)}, not one of {choices.ToJsonString()}";
        }

        if (schema["pattern"] is JsonNode pattern && value?.GetValueKind() == JsonValueKind.String && !Regex.IsMatch((string)value!, (string)pattern!))
        {
            yield return $"{where} is {Text(value)}, which does not match {pattern}";
        }

        IEnumerable<string> inner = value switch
        {
            JsonObject item => MemberViolations(schema, item, where),
            JsonArray array when schema["items"] is JsonNode items => array.SelectMany((element, index) => Violations(items, element, $"{where}[{index}]")),
            _ => [],
        };
        foreach (string violation in inner)
        {
            yield return violation;
        }
    }

    private static IEnumerable<string> MemberViolations(JsonNode schema, JsonObject item, string where)
    {
        string[] required = schema["required"] is JsonArray names ? Expect.Strings(names) : [];
        foreach (string name in required.Where(name => !item.ContainsKey(name)))
        {
            yield return $"{where}.{name} is required but absent from {item.ToJsonString()}";
        }

        if (schema["properties"] is not JsonObject properties)
        {
            yield break;
        }

        foreach ((string name, JsonNode? member) in item)
        {
            if (!properties.TryGetPropertyValue(name, out JsonNode? memberSchema))
            {
                yield return $"{where}.{name} is not in the schema";
                continue;
            }

            foreach (string violation in Violations(memberSchema!, member, $"{where}.{name}"))
            {
                yield return violation;
            }
        }
    }

    private static bool Is(string type, JsonNode? value) => (type, value?.GetValueKind()) switch
    {
        ("object", JsonValueKind.Object) or ("array", JsonValueKind.Array) or ("string", JsonValueKind.String) => true,
        ("boolean", JsonValueKind.True or JsonValueKind.False) or ("number", JsonValueKind.Number) => true,
        ("integer", JsonValueKind.Number) => IsInteger(value!.ToJsonString()),
        ("null", null or JsonValueKind.Null) => true,
        _ => false,
    };

    // As in JSON Schema, a number is an integer by its value, so 1.0 is one. Judged on the digits as
    // written, since a double rounds 1.0000000000000001 to 1: no digit other than 0 may be left after
    // the point once the exponent has moved it.
    private static bool IsInteger(string number)
    {
        Match parts = Regex.Match(number, "^-?([0-9]+)(?:\\.([0-9]+))?(?:[eE]([+-]?[0-9]+))?$");
        string digits = parts.Groups[1].Value + parts.Groups[2].Value;
        int point = parts.Groups[1].Length + (parts.Groups[3].Success ? int.Parse(parts.Groups[3].Value, CultureInfo.InvariantCulture) : 0);
        return digits[Math.Clamp(point, 0, digits.Length)..].All(digit => digit == '0');
    }

    private static string Text(JsonNode? value) => value?.ToJsonString() ?? "null";
}
