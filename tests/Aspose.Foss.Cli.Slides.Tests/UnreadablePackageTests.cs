using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

// The engine cannot tell a damaged package from one Office protected with a password, so the
// message names every likely cause and the agent asks the user whether there is a password.
public class UnreadablePackageTests
{
    public static TheoryData<string, string> Cases => new()
    {
        { "protected with a password", "read" },
        { "protected with a password", "edit" },
        { "damaged", "read" },
        { "damaged", "edit" },
        { "of another format", "read" },
        { "of another format", "edit" },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void A_file_that_is_no_readable_package_is_FILE_CORRUPT_naming_a_password_as_a_possible_cause(string file, string command)
    {
        using var workspace = new Workspace();
        string input = workspace.PathOf("deck.pptx");
        switch (file)
        {
            case "protected with a password":
                ProtectedPackage.Write(input);
                break;
            case "damaged":
                byte[] whole = File.ReadAllBytes(Deck.MakeStandard(workspace.PathOf("whole.pptx")));
                File.WriteAllBytes(input, whole[..(whole.Length / 2)]);
                break;
            default:
                File.WriteAllText(input, "These are plain notes, not a presentation.");
                break;
        }

        string output = workspace.PathOf("out.pptx");
        string[] args = command == "read"
            ? ["slides", "read", input]
            : ["slides", "edit", input, "--ops", """{"ops": [{"set": "presentation", "props": {"title": "T"}}]}""", "--out", output];

        JsonObject error = Expect.Failure(Slides.Run(args), "FILE_CORRUPT", 3);

        Assert.Contains("password", (string?)error["message"], StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(output));
    }
}
