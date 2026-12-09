using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;
using Aspose.Foss.Cli.TestKit;

// The host swaps the process's default proxies and fixes its culture, and some tests set the
// current directory, an environment variable or the culture before a call. So the tests of this
// assembly run one at a time, every test that changes process state restores it in a finally,
// and every listener is a test's own, on its own port, so no test counts another's connections.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Aspose.Foss.Cli.Host.Tests;

/// <summary>A product that exists only to exercise the host: each command shows the caller one thing the host did.</summary>
public static class Toy
{
    public static readonly Format Txt = new("txt", ".txt");
    public static readonly Format Csv = new("csv", ".csv");
    public static readonly Format Pages = new("pages", ".page") { FileSet = true };

    public static readonly IReadOnlyList<Parameter> BindParameters =
    [
        new("text", "Any text.", ParameterKind.Text),
        new("count", "A whole number from 1 to 10.", ParameterKind.Integer) { Min = 1, Max = 10 },
        new("ratio", "A number from 0 to 1.", ParameterKind.Number) { Min = 0, Max = 1 },
        new("loud", "A switch.", ParameterKind.Flag),
        new("color", "One of two colors.", ParameterKind.Choice) { Choices = ["red", "green"] },
        new("to", "A format.", ParameterKind.Format) { Formats = [Txt, Csv] },
        new("password", "A password.", ParameterKind.Secret),
        new("spec", "A JSON object.", ParameterKind.Json),
        new("tag", "A tag; give it several times.", ParameterKind.Text) { Repeatable = true },
        new("level", "A level that has a default.", ParameterKind.Integer) { Default = 3 },
    ];

    public static readonly IReadOnlyList<string> ManyChoices = [.. Enumerable.Range(1, 51).Select(number => $"c{number:00}")];

    public const string RaceStaged = "staged", RaceRival = "rival";

    public static readonly IReadOnlyList<CommandSpec> Commands =
    [
        new CommandSpec<Bound>("bind", "Shows every parameter as the host bound it.", BindParameters, OutputKind.None, Bind)
        {
            Documents = new Dictionary<string, Func<JsonObject>> { ["guide"] = Guide },
        },
        new CommandSpec<Taken>("take", "Takes input files.",
            [new("file", "Files to take.", ParameterKind.InputFile) { Positional = true, Required = true, Repeatable = true, Formats = [Txt, Csv] }],
            OutputKind.None, call => new Taken(call.Args.All<string>("file"))),
        new CommandSpec<Staged>("write", "Writes text into one file.",
            [new("text", "What to write.", ParameterKind.Text)], OutputKind.File, Write),
        new CommandSpec<Staged>("pack", "Writes text into one csv file.",
            [new("text", "What to write.", ParameterKind.Text)], OutputKind.File, Write)
        {
            Writes = Csv,
        },
        new CommandSpec<Done>("race", "Stages its file while a rival invocation creates the target.", [], OutputKind.File, Race),
        new CommandSpec<Done>("race-dir", "Stages a file while a rival invocation creates the target directory.",
            [
                new("rival", "The directory the rival creates: the target, since a directory command is not told it.", ParameterKind.Text) { Required = true },
                new("with-file", "The rival also puts a file in it.", ParameterKind.Flag),
            ],
            OutputKind.Directory, RaceDirectory),
        new CommandSpec<Done>("pick", "Takes one of many choices.",
            [new("value", "One of c01 to c51.", ParameterKind.Choice) { Choices = ManyChoices }], OutputKind.None, _ => new Done()),
        new CommandSpec<Staged>("render", "Writes a.bin, b.bin, c.bin and sub/d.bin into a directory.", [], OutputKind.Directory, Render),
        new CommandSpec<Converted>("convert", "Copies a text file into a format.",
            [
                new("file", "The file to convert.", ParameterKind.InputFile) { Positional = true, Required = true, Formats = [Txt] },
                new("to", "The target format.", ParameterKind.Format) { Required = true, Formats = [Txt, Pages] },
            ],
            OutputKind.File, Convert),
        new CommandSpec<Done>("fail", "Writes into its stage, then throws.", [], OutputKind.File, Fail),
        new CommandSpec<Done>("hold", "Writes into its stage and keeps the stage from being removed until the test calls Release.",
            [new("then", "What happens next, when anything does: it fails, or a rival invocation creates the target.", ParameterKind.Choice) { Choices = ["fail", "rival"] }],
            OutputKind.File, Hold),
        new CommandSpec<Done>("fail-op", "Writes into its stage, then fails at operation 2 of a batch.",
            [new("cause", "What the engine threw: plain, wrapped, or corrupt (which the product names).", ParameterKind.Choice) { Required = true, Choices = ["plain", "wrapped", "corrupt"] }],
            OutputKind.File, FailOperation),
        new CommandSpec<Done>("raise", "Throws what it is told to.",
            [new("as", "An error code, or corrupt, plain, wrapped or chinese.", ParameterKind.Choice) { Required = true, Choices = [.. Enum.GetNames<ErrorCode>(), "corrupt", "plain", "wrapped", "chinese"] }],
            OutputKind.None, Raise),
        new CommandSpec<Done>("warn", "Warns twice.", [], OutputKind.None, Warn),
        new CommandSpec<Admitted>("admit", "Reads a file and a secret through the inputs of an operation document.",
            [
                new("path", "A path as an operation document would name it.", ParameterKind.Text) { Required = true },
                new("secret-var", "An environment variable as an operation document would name it.", ParameterKind.Text),
            ],
            OutputKind.None, Admit),
        new CommandSpec<Done>("http-get", "Requests a URL with HttpClient.", FetchParameters, OutputKind.None, HttpGet),
        new CommandSpec<Done>("web-get", "Requests a URL with WebRequest.", FetchParameters, OutputKind.None, WebGet),
        new CommandSpec<CultureSeen>("culture", "Shows the culture it runs in.", [], OutputKind.None,
            _ => new CultureSeen(CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name)),
        new CommandSpec<Shape>("shape", "Returns a result with nested, nullable and multi-word properties.",
            [new("missing", "The value of the nullable properties; null when not given.", ParameterKind.Text)], OutputKind.None,
            call =>
            {
                string? missing = call.Args.Has("missing") ? call.Args.Get<string>("missing") : null;
                return new Shape("Toy", missing, 3, new ShapeInner(missing, true));
            }),
    ];

    public static readonly ProductDefinition Product = new(
        "toy", "A product that exists only to exercise the host.", "Toy.Engine", () => "9.8.7", Commands,
        exception => exception is ToyCorruptException ? new CliError(ErrorCode.FILE_CORRUPT, exception.Message) : null);

    public static CliRun Run(params string[] args) => InProcessCli.Run([Product], args);

    /// <summary>Runs with the process's current directory set to <paramref name="directory"/>, and restores it.</summary>
    public static CliRun RunIn(string directory, params string[] args) => RunIn(directory, [Product], args);

    public static CliRun RunIn(string directory, IReadOnlyList<ProductDefinition> products, params string[] args)
    {
        string before = Environment.CurrentDirectory;
        Environment.CurrentDirectory = directory;
        try
        {
            return InProcessCli.Run(products, args);
        }
        finally
        {
            Environment.CurrentDirectory = before;
        }
    }

    public const string ChineseMessage = "不支持这个功能：页面“第一页”。";

    public static JsonObject Guide() => new() { ["title"] = "Toy guide", ["steps"] = new JsonArray(1, 2) };

    private static IReadOnlyList<Parameter> FetchParameters =>
    [
        new("url", "A URL to request; give it several times.", ParameterKind.Text) { Required = true, Repeatable = true },
        new("then-fail", "Throw after the request.", ParameterKind.Flag),
    ];

    // Every value is taken only when present, with the type the contract states, so a wrong type
    // fails only the test of that kind.
    private static Bound Bind(Call call)
    {
        Args a = call.Args;
        return new Bound(
            [.. BindParameters.Select(parameter => parameter.Name).Where(a.Has)],
            a.Has("text") ? a.Get<string>("text") : null,
            a.Has("count") ? a.Get<int>("count") : null,
            a.Has("ratio") ? a.Get<double>("ratio") : null,
            a.Has("loud") ? a.Get<bool>("loud") : null,
            a.Has("color") ? a.Get<string>("color") : null,
            a.Has("to") ? a.Get<Format>("to").Id : null,
            a.Has("password") ? a.Get<Secret>("password").Reveal().Length : null,
            a.Has("spec") ? a.Get<JsonElement>("spec") : null,
            a.Has("tag") ? a.All<string>("tag") : null,
            a.Has("level") ? a.Get<int>("level") : null);
    }

    private static Staged Write(Call call)
    {
        bool empty = IsEmpty(call.Stage!);
        File.WriteAllText(Path.Combine(call.Stage!, call.FileName!), call.Args.Has("text") ? call.Args.Get<string>("text") : "");
        return new Staged(call.Stage!, call.FileName, empty);
    }

    private static Staged Render(Call call)
    {
        bool empty = IsEmpty(call.Stage!);
        File.WriteAllText(Path.Combine(call.Stage!, "b.bin"), "22");
        File.WriteAllText(Path.Combine(call.Stage!, "c.bin"), "333");
        File.WriteAllText(Path.Combine(call.Stage!, "a.bin"), "1");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(call.Stage!, "sub")).FullName, "d.bin"), "4444");
        return new Staged(call.Stage!, call.FileName, empty);
    }

    private static Converted Convert(Call call)
    {
        string text = File.ReadAllText(call.Args.Get<string>("file"));
        if (call.FileName is null)
        {
            File.WriteAllText(Path.Combine(call.Stage!, "page-1.page"), text);
            File.WriteAllText(Path.Combine(call.Stage!, "page-2.page"), text + text);
        }
        else
        {
            File.WriteAllText(Path.Combine(call.Stage!, call.FileName), text);
        }

        return new Converted(call.Args.Get<Format>("to").Id);
    }

    // The target is beside the stage under the stage's file name; a concurrent invocation would create it there.
    private static Done Race(Call call)
    {
        File.WriteAllText(Path.Combine(call.Stage!, call.FileName!), RaceStaged);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(call.Stage!)!, call.FileName!), RaceRival);
        return new Done();
    }

    private static Done RaceDirectory(Call call)
    {
        File.WriteAllText(Path.Combine(call.Stage!, "staged.bin"), RaceStaged);
        string rival = Directory.CreateDirectory(call.Args.Get<string>("rival")).FullName;
        if (call.Args.Get<bool>("with-file"))
        {
            File.WriteAllText(Path.Combine(rival, "rival.bin"), RaceRival);
        }

        return new Done();
    }

    private static Done Fail(Call call)
    {
        File.WriteAllText(Path.Combine(call.Stage!, call.FileName!), "partial");
        throw new InvalidOperationException("The toy failed after staging.");
    }

    private static FileStream? held;

    private static Done Hold(Call call)
    {
        File.WriteAllText(Path.Combine(call.Stage!, call.FileName!), RaceStaged);
        string directory = Directory.CreateDirectory(Path.Combine(call.Stage!, "held")).FullName;
        held = File.Open(Path.Combine(directory, "open.bin"), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        if (!OperatingSystem.IsWindows())
        {
            // Only Windows keeps an open file from being removed; elsewhere a directory that may not be written does.
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        string? then = call.Args.Has("then") ? call.Args.Get<string>("then") : null;
        if (then == "fail")
        {
            throw new CliError(ErrorCode.ADDRESS_NOT_FOUND, "The toy failed while its stage was held.");
        }

        if (then == "rival")
        {
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(call.Stage!)!, call.FileName!), RaceRival);
        }

        return new Done();
    }

    /// <summary>Lets go of the stage that "hold" left, so that the test can remove it.</summary>
    public static void Release()
    {
        if (held is null)
        {
            return;
        }

        held.Dispose();
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Path.GetDirectoryName(held.Name)!, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        held = null;
    }

    private static Done FailOperation(Call call)
    {
        File.WriteAllText(Path.Combine(call.Stage!, call.FileName!), "partial");
        Exception cause = call.Args.Get<string>("cause") switch
        {
            "corrupt" => new ToyCorruptException(),
            "wrapped" => Wrapped(),
            _ => new InvalidOperationException("A plain failure."),
        };
        throw new OperationFailure(OperationIndex, cause);
    }

    public const int OperationIndex = 2;

    // Two levels deep, as a missing system library arrives: the exception in the middle does not name it either.
    private static InvalidOperationException Wrapped() =>
        new("Failed to save.", new TypeInitializationException("Toy.Fonts", new DllNotFoundException("The library libtoy is missing.")));

    private static Done Raise(Call call)
    {
        string what = call.Args.Get<string>("as");
        if (what == "corrupt")
        {
            throw new ToyCorruptException();
        }

        if (what == "plain")
        {
            throw new InvalidOperationException("A plain failure.");
        }

        if (what == "wrapped")
        {
            throw Wrapped();
        }

        if (what == "chinese")
        {
            throw new CliError(ErrorCode.FEATURE_UNSUPPORTED, ChineseMessage);
        }

        throw new CliError(Enum.Parse<ErrorCode>(what), "Raised by the toy.", new JsonObject { ["index"] = 1, ["at"] = "page/9" });
    }

    private static Done Warn(Call call)
    {
        call.Warn(new Warning("TOY_FIRST", "The first warning."));
        call.Warn(new Warning("TOY_SECOND", "The second warning."));
        return new Done();
    }

    private static Admitted Admit(Call call)
    {
        string path = call.Inputs.Admit(call.Args.Get<string>("path"), [Txt]);
        string content = Encoding.UTF8.GetString(call.Inputs.ReadFile(path));
        int? secretLength = call.Args.Has("secret-var") ? call.Inputs.ReadSecret(call.Args.Get<string>("secret-var")).Reveal().Length : null;
        return new Admitted(path, content, secretLength);
    }

    private static Done HttpGet(Call call)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        foreach (string url in call.Args.All<string>("url"))
        {
            try
            {
                client.GetAsync(url).GetAwaiter().GetResult().Dispose();
            }
            catch (Exception)
            {
                // An engine treats a refused request as being offline and goes on.
            }
        }

        return ThenMaybeFail(call);
    }

#pragma warning disable SYSLIB0014 // An engine may still reach the network through WebRequest, so the host must stop it too.
    private static Done WebGet(Call call)
    {
        foreach (string url in call.Args.All<string>("url"))
        {
            WebRequest request = WebRequest.Create(url);
            request.Timeout = 10_000;
            try
            {
                request.GetResponse().Dispose();
            }
            catch (Exception)
            {
                // An engine treats a refused request as being offline and goes on.
            }
        }

        return ThenMaybeFail(call);
    }
#pragma warning restore SYSLIB0014

    private static Done ThenMaybeFail(Call call) =>
        call.Args.Has("then-fail") && call.Args.Get<bool>("then-fail") ? throw new InvalidOperationException("Failed after the request.") : new Done();

    private static bool IsEmpty(string directory) => !Directory.EnumerateFileSystemEntries(directory).Any();
}

public sealed record Bound(
    IReadOnlyList<string> Present,
    string? Text,
    int? Count,
    double? Ratio,
    bool? Loud,
    string? Color,
    string? To,
    int? PasswordLength,
    JsonElement? Spec,
    IReadOnlyList<string>? Tag,
    int? Level);

public sealed record Taken(IReadOnlyList<string> Files);

public sealed record Staged(string Stage, string? FileName, bool StageWasEmpty);

public sealed record Converted(string Format);

public sealed record Admitted(string Path, string Content, int? SecretLength);

public sealed record CultureSeen(string Name, string UiName);

public sealed record Shape(string DisplayName, string? Missing, int PageCount, ShapeInner Inner);

public sealed record ShapeInner(string? Note, bool IsReady);

public sealed record Done;

public sealed class ToyCorruptException() : Exception("The toy file is corrupt.");
