using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Host.Tests;

public class OptionValueTests
{
    // The word after an empty value is never taken in its place: "--at= document" does not read the document.
    // Help and the version are options too: an empty one is not a request for them, and a later --help
    // does not hide the empty value before it.
    [Theory]
    [InlineData("toy bind --text=")]
    [InlineData("toy bind --text= word")]
    [InlineData("toy bind --count= 3")]
    [InlineData("toy bind --spec= {}")]
    [InlineData("toy bind --text= --loud")]
    [InlineData("--version=")]
    [InlineData("toy bind --help=")]
    [InlineData("toy bind --text= word --help")]
    [InlineData("toy bind --help= --bad")]
    public void An_option_with_nothing_after_its_equals_sign_is_USAGE_ERROR_whatever_follows_it(string line)
    {
        Expect.Failure(Toy.Run(line.Split(' ')), "USAGE_ERROR", 2);
    }

    // Shaped like pdf split: a part per occurrence, so a dropped occurrence would silently write fewer parts.
    private static readonly CommandSpec Parts = new CommandSpec<Done>(
        "parts", "Writes one file per part, numbered in the order given.",
        [new("part", "A part; give it once for each part.", ParameterKind.Text) { Required = true, Repeatable = true }],
        OutputKind.Directory,
        call =>
        {
            IReadOnlyList<string> parts = call.Args.All<string>("part");
            for (int index = 0; index < parts.Count; index++)
            {
                File.WriteAllText(Path.Combine(call.Stage!, $"{index + 1}.txt"), parts[index]);
            }

            return new Done();
        });

    private static CliRun RunParts(string target, string parts) =>
        InProcessCli.Run([Toy.Product with { Commands = [Parts] }], ["toy", "parts", "--out-dir", target, .. parts.Split(' ')]);

    // An occurrence without its own value is never dropped while the others go through: the call
    // fails as a whole, and neither the directory nor a stage beside it is left.
    [Theory]
    [InlineData("--part a --part")]
    [InlineData("--part a --part --part b")]
    [InlineData("--part a --part --")]
    [InlineData("--part a --part --part b --help")]
    [InlineData("--part -h")]
    [InlineData("--part a --part -?")]
    public void Every_occurrence_of_an_option_that_takes_a_value_needs_one_and_nothing_is_written_without_it(string parts)
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("parts");

        JsonObject error = Expect.Failure(RunParts(target, parts), "USAGE_ERROR", 2);

        Assert.Contains("--part", (string)error["message"]!, StringComparison.Ordinal);
        Assert.False(error.ContainsKey("details"), error.ToJsonString());
        Assert.False(Directory.Exists(target));
        Assert.Empty(Expect.Stages(workspace.Root));
    }

    [Theory]
    [InlineData("--part b --part a", new[] { "b", "a" })]
    [InlineData("--part=b", new[] { "b" })]
    [InlineData("--part=--a --part b", new[] { "--a", "b" })]
    [InlineData("--part b --part=--a", new[] { "b", "--a" })]
    [InlineData("--part=-h --part:-?", new[] { "-h", "-?" })]
    public void Each_occurrence_with_its_own_value_is_one_part_in_the_order_given(string parts, string[] expected)
    {
        using var workspace = new Workspace();
        string target = workspace.PathOf("parts");

        Expect.Success(RunParts(target, parts));

        Assert.Equal(
            expected,
            Enumerable.Range(1, Directory.GetFiles(target).Length).Select(number => File.ReadAllText(Path.Combine(target, $"{number}.txt"))));
    }

    [Fact]
    public void A_value_after_an_equals_sign_is_everything_after_the_first_one()
    {
        JsonObject result = Expect.Success(Toy.Run("toy", "bind", "--text=a=b"));

        Assert.Equal("a=b", (string?)result["text"]);
    }

    private static readonly IReadOnlyList<Parameter> Bounded =
    [
        new("both", "Help.", ParameterKind.Integer) { Min = 1, Max = 10 },
        new("lower", "Help.", ParameterKind.Integer) { Min = 1 },
        new("upper", "Help.", ParameterKind.Number) { Max = 9 },
    ];

    private static CliRun RunBounded(string option, string value)
    {
        var command = new CommandSpec<Done>("bounded", "Has bounded numbers.", Bounded, OutputKind.None, _ => new Done());
        return InProcessCli.Run([Toy.Product with { Commands = [command] }], "toy", "bounded", option, value);
    }

    [Theory]
    [InlineData("--both", "11", "max min requested")]
    [InlineData("--lower", "0", "min requested")]
    [InlineData("--upper", "9.5", "max requested")]
    public void A_number_out_of_range_gives_the_bounds_that_are_declared_and_no_other(string option, string value, string facts)
    {
        JsonObject error = Expect.Failure(RunBounded(option, value), "OPTION_INVALID", 2);

        JsonObject details = error["details"]!.AsObject();
        Assert.Equal(facts, string.Join(' ', details.Select(fact => fact.Key).Order(StringComparer.Ordinal)));
        Assert.All(details, fact => Assert.NotNull(fact.Value));
        Parameter declared = Bounded.Single(parameter => "--" + parameter.Name == option);
        Assert.Equal(declared.Min, (double?)details["min"]);
        Assert.Equal(declared.Max, (double?)details["max"]);
    }

    // A message that names a bound nobody declared gives it as a number, an infinity or null, or puts
    // the declared one "between" it and something.
    [Theory]
    [InlineData("--lower", "0", "1")]
    [InlineData("--upper", "9.5", "9")]
    public void The_message_of_a_one_sided_range_names_only_the_bound_that_is_declared(string option, string value, string bound)
    {
        string message = (string)Expect.Failure(RunBounded(option, value), "OPTION_INVALID", 2)["message"]!;

        string[] numbers = [.. System.Text.RegularExpressions.Regex.Matches(message, @"\d+(\.\d+)?").Select(number => number.Value)];
        Assert.Contains(bound, numbers);
        Assert.All(numbers, number => Assert.True(number == bound || number == value, $"{number} in: {message}"));
        Assert.All(new[] { "null", "inf", "∞", "between" }, word => Assert.DoesNotContain(word, message, StringComparison.OrdinalIgnoreCase));
    }
}
