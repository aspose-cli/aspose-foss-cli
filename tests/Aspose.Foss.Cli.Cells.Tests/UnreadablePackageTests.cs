using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Cells.Tests;

// The engine cannot tell a damaged package from one Excel protected with a password, so the message
// names every likely cause and the agent asks the user whether there is a password.
public class UnreadablePackageTests
{
    public static TheoryData<string, string> Cases => new()
    {
        { "protected with a password", "read" },
        { "protected with a password", "convert" },
        { "damaged", "read" },
        { "damaged", "convert" },
        { "of another format", "read" },
        { "of another format", "convert" },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void A_file_that_is_no_readable_package_is_FILE_CORRUPT_naming_a_password_as_a_possible_cause(string file, string command)
    {
        using var workspace = new Workspace();
        string input = workspace.PathOf("book.xlsx");
        switch (file)
        {
            case "protected with a password":
                ProtectedPackage.Write(input);
                break;
            case "damaged":
                byte[] whole = File.ReadAllBytes(Book.Write(workspace, "whole.xlsx"));
                File.WriteAllBytes(input, whole[..(whole.Length / 2)]);
                break;
            default:
                File.WriteAllText(input, "These are plain notes, not a workbook.");
                break;
        }

        string output = workspace.PathOf("book.pdf");
        string[] args = command == "read" ? ["cells", "read", input] : ["cells", "convert", input, "--to", "pdf", "--out", output];

        JsonObject error = Cli.Failure("FILE_CORRUPT", 3, args);

        Assert.Contains("password", (string?)error["message"], StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(output));
    }
}
