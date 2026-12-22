using System.CommandLine;
using System.CommandLine.Invocation;
using System.Globalization;
using System.Reflection;
using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>Runs one invocation of the CLI over the products the executable lists.</summary>
public static class CliHost
{
    // The informational version carries any pre-release label (e.g. 0.2.0-rc.1) followed by +<commit>; strip build metadata only.
    internal static string Version { get; } =
        typeof(CliHost).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    /// <summary>The host's only entry. Returns the exit code.</summary>
    public static int Run(string[] args, IReadOnlyList<ProductDefinition> products, TextWriter output, TextWriter error)
    {
        // Both happen before any engine code runs: no connection can predate the gate, and no
        // result may depend on the machine's regional settings.
        NetworkGate.Close();
        FixCulture();

        try
        {
            RootCommand root = CommandTree.Build(products, output);
            // A response file would make the parser read a file the caller never named as an input.
            ParseResult parsed = root.Parse(args, new ParserConfiguration { ResponseFileTokenReplacer = null });
            if (CommandTree.UsageError(parsed, args) is { } usage)
            {
                throw usage;
            }

            return parsed.Invoke(new InvocationConfiguration { Output = output, Error = error, EnableDefaultExceptionHandler = false });
        }
        catch (CliError failure)
        {
            return Wire.Fail(failure, error);
        }
        catch (Exception bug)
        {
            return Wire.Fail(new CliError(ErrorCode.INTERNAL_ERROR, bug.Message, new JsonObject { ["type"] = bug.GetType().FullName }), error);
        }
    }

    private static void FixCulture()
    {
        CultureInfo culture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
