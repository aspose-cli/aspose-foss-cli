using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit;

namespace Aspose.Foss.Cli.TestKit;

/// <summary>
/// Checks JSON against a schema the CLI publishes, in the keywords those schemas use: type, enum, anyOf,
/// pattern, minimum, exclusiveMinimum, maximum, minLength, maxLength, required, properties and items.
/// Stricter than JSON Schema in one point: where a schema lists properties, a member it does not list
/// is a violation, since the schema is all a caller is told about the JSON. An object whose schema
/// lists none, such as the props of an object, takes any.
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

    /// <summary>Fails unless every command the product declares in <c>schema</c> is covered, and no unknown command is.</summary>
    public static void AssertAllCommandsCovered(Func<string[], CliRun> cli, string productId, IEnumerable<string> testedCommands) =>
        AssertAllCommandsCovered(Expect.Success(cli(["schema"])), productId, testedCommands);

    /// <inheritdoc cref="AssertAllCommandsCovered(Func{string[], CliRun}, string, IEnumerable{string})"/>
    public static void AssertAllCommandsCovered(JsonObject schema, string productId, IEnumerable<string> testedCommands)
    {
        JsonObject product = schema["products"]!.AsArray()
            .Select(item => item!.AsObject())
            .Single(item => (string?)item["id"] == productId);
        string[] declared = [.. product["commands"]!.AsArray().Select(command => (string)command!["name"]!)];
        string[] tested = [.. testedCommands.Distinct(StringComparer.Ordinal)];
        string[] missing = [.. declared.Except(tested, StringComparer.Ordinal)];
        string[] undeclared = [.. tested.Except(declared, StringComparer.Ordinal)];
        Assert.True(
            missing.Length == 0 && undeclared.Length == 0,
            $"{productId}: commands without a test: [{string.Join(", ", missing)}]; tested commands not declared: [{string.Join(", ", undeclared)}]");
    }

    /// <summary>
    /// Fails unless every <c>objects[*].props</c> and <c>ops[*].now</c> entry in <paramref name="result"/>
    /// is declared on its kind in <c>schema &lt;product&gt;/ops</c> and satisfies that row's <c>value</c> schema.
    /// </summary>
    public static void AssertPropsSatisfyOps(Func<string[], CliRun> cli, string productId, JsonObject result) =>
        AssertPropsSatisfyOps(Expect.Success(cli(["schema", $"{productId}/ops"])), result, productId);

    /// <inheritdoc cref="AssertPropsSatisfyOps(Func{string[], CliRun}, string, JsonObject)"/>
    public static void AssertPropsSatisfyOps(JsonObject opsSchema, JsonObject result, string where = "$")
    {
        Dictionary<string, Dictionary<string, JsonNode>> rowsByKind = [];
        Dictionary<string, string[][]> formsByKind = [];
        foreach (JsonNode? entry in opsSchema["kinds"]!.AsArray())
        {
            JsonObject kind = entry!.AsObject();
            string name = (string)kind["name"]!;
            rowsByKind[name] = kind["rows"]!.AsArray()
                .ToDictionary(row => (string)row!["name"]!, row => row!["value"]!, StringComparer.Ordinal);
            formsByKind[name] = [.. kind["addresses"]!.AsArray().Select(form => ((string)form!).Split('/'))];
        }

        List<string> violations = [];
        if (result["objects"] is JsonArray objects)
        {
            foreach ((int index, JsonNode? entry) in objects.Index())
            {
                JsonObject item = entry!.AsObject();
                if (item["props"] is not JsonObject props)
                {
                    continue;
                }

                string kind = (string?)item["kind"] ?? "";
                violations.AddRange(PropsViolations(rowsByKind, kind, props, $"{where}.objects[{index}].props"));
            }
        }

        if (result["ops"] is JsonArray ops)
        {
            foreach ((int index, JsonNode? entry) in ops.Index())
            {
                JsonObject report = entry!.AsObject();
                if (report["now"] is not JsonObject now)
                {
                    continue;
                }

                string? at = (string?)report["at"];
                string? kind = at is null ? null : KindOf(at, formsByKind);
                if (kind is null)
                {
                    violations.Add($"{where}.ops[{index}].at '{at}' does not match any kind in the ops schema");
                    continue;
                }

                violations.AddRange(PropsViolations(rowsByKind, kind, now, $"{where}.ops[{index}].now"));
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    private static IEnumerable<string> PropsViolations(Dictionary<string, Dictionary<string, JsonNode>> rowsByKind, string kind, JsonObject props, string where)
    {
        if (!rowsByKind.TryGetValue(kind, out Dictionary<string, JsonNode>? rows))
        {
            yield return $"{where}: kind '{kind}' is not in the ops schema";
            yield break;
        }

        foreach ((string name, JsonNode? value) in props)
        {
            if (!rows.TryGetValue(name, out JsonNode? rowSchema))
            {
                yield return $"{where}.{name} is not declared on kind '{kind}'";
                continue;
            }

            foreach (string violation in Violations(rowSchema, value, $"{where}.{name}"))
            {
                yield return violation;
            }
        }
    }

    private static string? KindOf(string address, Dictionary<string, string[][]> formsByKind)
    {
        string[] tokens = [.. SplitAddress(address)];
        foreach ((string kind, string[][] forms) in formsByKind)
        {
            if (forms.Any(form => MatchesForm(tokens, 0, tokens.Length, form, 0, formsByKind)))
            {
                return kind;
            }
        }

        return null;
    }

    private static bool MatchesForm(string[] tokens, int start, int end, string[] form, int index, Dictionary<string, string[][]> formsByKind)
    {
        if (index == form.Length)
        {
            return start == end;
        }

        if (start >= end)
        {
            return false;
        }

        string part = form[index];
        if (part.Length > 2 && part[0] == '{' && part[^1] == '}')
        {
            if (!formsByKind.TryGetValue(part[1..^1], out string[][]? nested))
            {
                return false;
            }

            int remaining = form.Length - index - 1;
            int maxSplit = Math.Min(end - remaining, end - 1);
            for (int split = start + 1; split <= maxSplit; split++)
            {
                if (nested.Any(candidate => MatchesForm(tokens, start, split, candidate, 0, formsByKind))
                    && MatchesForm(tokens, split, end, form, index + 1, formsByKind))
                {
                    return true;
                }
            }

            return false;
        }

        bool matches = part.Length > 2 && part[0] == '<' && part[^1] == '>'
            || string.Equals(tokens[start], part, StringComparison.Ordinal);
        return matches && MatchesForm(tokens, start + 1, end, form, index + 1, formsByKind);
    }

    private static List<string> SplitAddress(string text)
    {
        var tokens = new List<string>();
        var token = new StringBuilder();
        for (int i = 0; i < text.Length; i++)
        {
            char current = text[i];
            if (current == '\\' && i + 1 < text.Length && text[i + 1] is '/' or '\\')
            {
                token.Append(text[++i]);
            }
            else if (current == '/')
            {
                tokens.Add(token.ToString());
                token.Clear();
            }
            else
            {
                token.Append(current);
            }
        }

        tokens.Add(token.ToString());
        return tokens;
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

        if (schema["anyOf"] is JsonArray branches && !branches.Any(branch => !Violations(branch!, value, where).Any()))
        {
            yield return $"{where} is {Text(value)}, matching none of {branches.ToJsonString()}";
        }

        if (value?.GetValueKind() == JsonValueKind.String)
        {
            string text = (string)value!;
            if (schema["pattern"] is JsonNode pattern && !Regex.IsMatch(text, (string)pattern!))
            {
                yield return $"{where} is {Text(value)}, which does not match {pattern}";
            }

            if (schema["minLength"] is JsonNode minLength && text.EnumerateRunes().Count() < int.Parse(minLength.ToJsonString(), CultureInfo.InvariantCulture))
            {
                yield return $"{where} is {Text(value)}, which is shorter than minLength {minLength}";
            }

            if (schema["maxLength"] is JsonNode maxLength && text.EnumerateRunes().Count() > int.Parse(maxLength.ToJsonString(), CultureInfo.InvariantCulture))
            {
                yield return $"{where} is {Text(value)}, which is longer than maxLength {maxLength}";
            }
        }

        if (value?.GetValueKind() == JsonValueKind.Number)
        {
            double number = Number(value);
            if (schema["minimum"] is JsonNode minimum && number < Number(minimum))
            {
                yield return $"{where} is {Text(value)}, which is less than minimum {minimum}";
            }

            if (schema["exclusiveMinimum"] is JsonNode exclusiveMinimum && number <= Number(exclusiveMinimum))
            {
                yield return $"{where} is {Text(value)}, which is not greater than exclusiveMinimum {exclusiveMinimum}";
            }

            if (schema["maximum"] is JsonNode maximum && number > Number(maximum))
            {
                yield return $"{where} is {Text(value)}, which is greater than maximum {maximum}";
            }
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

    private static double Number(JsonNode value) => double.Parse(value.ToJsonString(), CultureInfo.InvariantCulture);

    private static string Text(JsonNode? value) => value?.ToJsonString() ?? "null";
}
