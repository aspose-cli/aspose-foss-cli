using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Host.Tests;

// An agent that guesses a command writes the whole line it would have run; what it needs to hear
// about is the command, not the first option the guessed command would have taken.
public class UnknownCommandTests
{
    public static TheoryData<string[], string, string[]> Lines => new()
    {
        { ["toy", "edit", "a.txt", "--ops", "ops.json", "--out", "b.txt"], "edit", [.. Toy.Commands.Select(command => command.Name)] },
        { ["word", "edit", "a.docx", "--ops", "ops.json", "--out", "b.docx"], "word", ["schema", "skill", "toy"] },
        { ["skill", "remove", "--dir", "skills"], "remove", ["install"] },
    };

    [Theory]
    [MemberData(nameof(Lines))]
    public void A_name_its_level_lacks_followed_by_options_is_USAGE_ERROR_naming_that_name_and_the_levels_names(string[] args, string requested, string[] available)
    {
        JsonObject error = Expect.Failure(Toy.Run(args), "USAGE_ERROR", 2);

        Assert.Equal(requested, (string?)error["details"]!["requested"]);
        Assert.Equal(available.Order(StringComparer.Ordinal), Expect.Strings(error["details"]!["available"]).Order(StringComparer.Ordinal));
    }

    // Without a command, the line's first unknown word is the option; the word after it is that option's value.
    [Fact]
    public void An_option_written_before_any_command_is_USAGE_ERROR_naming_the_option_not_its_value()
    {
        JsonObject error = Expect.Failure(Toy.Run("toy", "--ops", "ops.json"), "USAGE_ERROR", 2);

        Assert.Equal("--ops", (string?)error["details"]!["requested"]);
    }
}
