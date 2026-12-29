using System.Diagnostics;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Host.Tests;

public class InputTests
{
    private const long Limit = 512L * 1024 * 1024;

    [Fact]
    public void An_http_address_is_OPTION_INVALID_and_never_requested()
    {
        using var listener = new LoopbackListener();

        Expect.Failure(Toy.Run("toy", "take", listener.Url + "a.txt"), "OPTION_INVALID", 2);

        Assert.Equal(0, listener.Connections);
    }

    [Fact]
    public void A_file_address_is_OPTION_INVALID_even_when_the_file_exists()
    {
        using var workspace = new Workspace();
        string path = workspace.Write("a.txt", "a");

        Expect.Failure(Toy.Run("toy", "take", new Uri(path).AbsoluteUri), "OPTION_INVALID", 2);
    }

    [Fact]
    public void A_missing_file_is_FILE_NOT_FOUND_before_its_extension_is_checked()
    {
        using var workspace = new Workspace();

        Expect.Failure(Toy.Run("toy", "take", workspace.PathOf("missing.doc")), "FILE_NOT_FOUND", 3);
    }

    [Fact]
    public void A_scheme_without_two_slashes_is_a_relative_path()
    {
        using var workspace = new Workspace();

        Expect.Failure(Toy.RunIn(workspace.Root, "toy", "take", "file:/a.txt"), "FILE_NOT_FOUND", 3);
    }

    [Fact]
    public void A_file_that_cannot_be_opened_is_FILE_ACCESS_DENIED()
    {
        using var workspace = new Workspace();
        string path = workspace.Write("locked.txt", "a");
        CliRun run;
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            run = Toy.Run("toy", "take", path);
        }

        Expect.Failure(run, "FILE_ACCESS_DENIED", 3);
    }

    [Fact]
    public void An_extension_not_declared_is_FORMAT_UNSUPPORTED_naming_the_extensions()
    {
        using var workspace = new Workspace();

        JsonObject error = Expect.Failure(Toy.Run("toy", "take", workspace.Write("a.doc", "a")), "FORMAT_UNSUPPORTED", 6);

        Assert.Equal(".doc", (string?)error["details"]!["requested"]);
        Assert.Equal([".csv", ".txt"], Expect.Strings(error["details"]!["available"]).Order());
    }

    [Fact]
    public void A_file_without_an_extension_is_FORMAT_UNSUPPORTED_requesting_an_empty_extension()
    {
        using var workspace = new Workspace();

        JsonObject error = Expect.Failure(Toy.Run("toy", "take", workspace.Write("noextension", "a")), "FORMAT_UNSUPPORTED", 6);

        Assert.Equal("", (string?)error["details"]!["requested"]);
    }

    [Fact]
    public void An_extension_is_admitted_whatever_its_case()
    {
        using var workspace = new Workspace();

        Expect.Success(Toy.Run("toy", "take", workspace.Write("UPPER.TXT", "a")));
    }

    [Fact]
    public void An_extension_not_declared_is_refused_before_the_size_is_checked()
    {
        using var workspace = new Workspace();

        Expect.Failure(Toy.Run("toy", "take", Sized(workspace, "big.doc", Limit + 1)), "FORMAT_UNSUPPORTED", 6);
    }

    [Fact]
    public void A_file_over_512_MiB_is_FILE_TOO_LARGE()
    {
        using var workspace = new Workspace();

        Expect.Failure(Toy.Run("toy", "take", Sized(workspace, "big.txt", Limit + 1)), "FILE_TOO_LARGE", 3);
    }

    [Fact]
    public void A_file_of_exactly_512_MiB_is_admitted()
    {
        using var workspace = new Workspace();

        Expect.Success(Toy.Run("toy", "take", Sized(workspace, "big.txt", Limit)));
    }

    [Fact]
    public void Inputs_admits_a_relative_path_against_the_current_directory_and_reads_it()
    {
        using var workspace = new Workspace();
        workspace.Write("note.txt", "hello");

        JsonObject result = Expect.Success(Toy.RunIn(workspace.Root, "toy", "admit", "--path", "note.txt"));

        Assert.Equal(workspace.PathOf("note.txt"), (string?)result["path"]);
        Assert.Equal("hello", (string?)result["content"]);
    }

    [Fact]
    public void Inputs_refuses_an_address_as_the_command_line_does_and_never_requests_it()
    {
        using var listener = new LoopbackListener();

        Expect.Failure(Toy.Run("toy", "admit", "--path", listener.Url + "a.txt"), "OPTION_INVALID", 2);

        Assert.Equal(0, listener.Connections);
    }

    [Fact]
    public void Inputs_reads_a_secret_from_the_named_variable()
    {
        using var workspace = new Workspace();
        string path = workspace.Write("note.txt", "hello");
        string variable = "ASPOSE_FOSS_TEST_" + Guid.NewGuid().ToString("N");
        Environment.SetEnvironmentVariable(variable, "four");
        CliRun run;
        try
        {
            run = Toy.Run("toy", "admit", "--path", path, "--secret-var", variable);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }

        Assert.Equal(4, (int)Expect.Success(run)["secretLength"]!);
    }

    // Setting the length allocates without writing, so a file this large costs no time.
    [Fact]
    public void Inputs_refuses_a_secret_variable_that_does_not_exist_as_OPTION_INVALID()
    {
        using var workspace = new Workspace();
        string path = workspace.Write("note.txt", "hello");
        string variable = "ASPOSE_FOSS_TEST_" + Guid.NewGuid().ToString("N");

        Expect.Failure(Toy.Run("toy", "admit", "--path", path, "--secret-var", variable), "OPTION_INVALID", 2);
    }

    [Theory]
    [InlineData("delete", "FILE_NOT_FOUND")]
    [InlineData("lock", "FILE_ACCESS_DENIED")]
    public void Inputs_ReadFile_translates_post_admit_failure_to_a_file_error(string fault, string expectedCode)
    {
        using var workspace = new Workspace();
        string path = workspace.Write("note.txt", "hello");
        var command = new CommandSpec<Done>(
            "read-after-admit",
            "Admits a file, breaks access, then reads it.",
            [new("path", "Path.", ParameterKind.Text) { Required = true }],
            OutputKind.None,
            call =>
            {
                string admitted = call.Inputs.Admit(call.Args.Get<string>("path"), [Toy.Txt]);
                if (fault == "delete")
                {
                    File.Delete(admitted);
                    _ = call.Inputs.ReadFile(admitted);
                }
                else
                {
                    using var locked = new FileStream(admitted, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                    _ = call.Inputs.ReadFile(admitted);
                }

                return new Done();
            });

        CliRun run = InProcessCli.Run([Toy.Product with { Commands = [command] }], "toy", "read-after-admit", "--path", path);

        Expect.Failure(run, expectedCode, 3);
    }

    [Fact]
    public void A_non_seekable_unix_fifo_input_is_OPTION_INVALID_never_INTERNAL_ERROR()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Named FIFO inputs apply to Unix.");
            return;
        }

        using var workspace = new Workspace();
        string fifo = workspace.PathOf("stream.txt");
        using (Process mkfifo = Process.Start(new ProcessStartInfo("mkfifo", fifo) { UseShellExecute = false })!)
        {
            mkfifo.WaitForExit();
            Assert.Equal(0, mkfifo.ExitCode);
        }

        // Open O_RDWR so the CLI's read-only open does not block waiting for a writer.
        using var keepAlive = new FileStream(fifo, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

        Expect.Failure(Toy.Run("toy", "take", fifo), "OPTION_INVALID", 2);
    }

    private static string Sized(Workspace workspace, string name, long length)
    {
        string path = workspace.PathOf(name);
        using FileStream file = File.Create(path);
        file.SetLength(length);
        return path;
    }
}
