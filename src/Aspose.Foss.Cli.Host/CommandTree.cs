using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;
using System.CommandLine.Parsing;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>
/// The command line, generated from the declarations: one command per product, one subcommand per
/// <see cref="CommandSpec"/>, one option or argument per <see cref="Parameter"/>, the output options
/// by <see cref="OutputKind"/>. Every value is read as words; <see cref="ParameterBinder"/> types them,
/// so that a bad value is the binder's <c>OPTION_INVALID</c> rather than the parser's usage error.
/// </summary>
internal static class CommandTree
{
    // What the parser splits an option from its value on, as in --pattern=--bad, which is a value.
    private static readonly char[] Separators = ['=', ':'];

    public static RootCommand Build(IReadOnlyList<ProductDefinition> products, TextWriter output)
    {
        var root = new RootCommand("Read, edit and convert documents with the Aspose FOSS engines.")
        {
            SchemaCommand.Create(products, output),
            SkillCommand.Create(products, output),
        };
        root.Options.OfType<VersionOption>().Single().Action = new PrintVersion(output);
        foreach (ProductDefinition product in products)
        {
            root.Subcommands.Add(ProductCommand(product, output));
        }

        return root;
    }

    /// <summary>How a parameter is written on the command line.</summary>
    public static string Spelling(Parameter parameter) =>
        parameter.Positional ? $"<{parameter.Name}>"
        : parameter.Kind == ParameterKind.Secret ? $"--{parameter.Name}-env"
        : $"--{parameter.Name}";

    /// <summary>Null when the command line is one the parser can act on: a command to run, help or the version.</summary>
    public static CliError? UsageError(ParseResult parsed, IReadOnlyList<string> args)
    {
        Command command = parsed.CommandResult.Command;
        // The words as written are needed: the parser's tokens show neither the separator nor whether a value was a word of its own.
        string[] words = [.. args.TakeWhile(arg => arg != "--")];
        string[] options = [.. words.Where(arg => arg.StartsWith("--", StringComparison.Ordinal))];
        string? stray = StrayOption(parsed, options);
        string? empty = options.FirstOrDefault(option => option.IndexOfAny(Separators) == option.Length - 1);
        string? valueless = Valueless(parsed, words);
        bool group = command.Action is null;
        bool runs = parsed.Action == command.Action;
        // The parser reads --name= as --name alone and takes the next word, if any, as its value, and takes an option
        // name as the value of an option written without one; asked for help or the version, it would not look at the
        // line at all.
        if (empty is null && valueless is null && parsed.Action is not ParseErrorAction && !(runs && (group || stray is not null)))
        {
            return null;
        }

        IEnumerable<string> available = command.Subcommands.Select(subcommand => subcommand.Name)
            .Concat(command.Options.Where(option => option is not (HelpOption or VersionOption)).Select(option => option.Name));
        // Where the parser stops at a group on a word, that word is a command it does not have, and the options
        // after it were written for that command: naming one would send the caller after other option names.
        if (group && parsed.UnmatchedTokens.FirstOrDefault() is { } unknown && !unknown.StartsWith('-'))
        {
            return Refusals.Undeclared(ErrorCode.USAGE_ERROR, $"Unrecognized command '{unknown}'.", unknown, available);
        }

        // Beside an unknown option, that one is named.
        if (stray is null && empty is not null)
        {
            return new CliError(ErrorCode.USAGE_ERROR, $"Option '{empty[..^1]}' has no value after '{empty[^1]}'.");
        }

        if (stray is null && valueless is not null)
        {
            return new CliError(ErrorCode.USAGE_ERROR, $"Option '{valueless}' has no value.");
        }

        string message = stray is not null ? $"Unrecognized option '{stray}'."
            : parsed.Errors.Count > 0 ? string.Join(" ", parsed.Errors.Select(error => error.Message))
            // The parser finds no error in stopping at a group that has no commands.
            : "Required command was not provided.";
        string? requested = stray ?? parsed.UnmatchedTokens.FirstOrDefault();
        if (requested is null && !group)
        {
            return new CliError(ErrorCode.USAGE_ERROR, message);
        }

        return Refusals.Undeclared(ErrorCode.USAGE_ERROR, message, requested, available);
    }

    // The parser takes an unknown --word as a value, of a positional or of the option before it; a caller
    // who wrote it meant an option.
    private static string? StrayOption(ParseResult parsed, IEnumerable<string> options)
    {
        HashSet<string> known = [.. parsed.CommandResult.Command.Options.Concat(parsed.RootCommandResult.Command.Options.Where(option => option.Recursive))
            .SelectMany(option => option.Aliases.Append(option.Name))];
        return options.Select(option => option.Split(Separators)[0]).FirstOrDefault(name => !known.Contains(name));
    }

    // Each time an option that takes a value is written as a word of its own, a value must follow it. The parser says
    // nothing when the line or a lone -- comes first but another occurrence has a value, and takes an option name or a
    // short name of help, such as -h, that follows as the value. A value after = or : is in the option's own word, so it
    // may be any of these.
    private static string? Valueless(ParseResult parsed, string[] words)
    {
        HashSet<string> valued = [.. parsed.CommandResult.Command.Options.Where(option => option.Arity.MinimumNumberOfValues > 0).Select(option => option.Name)];
        // Only the names that start with -: on Linux /h is a path.
        HashSet<string> help = [.. parsed.RootCommandResult.Command.Options.OfType<HelpOption>()
            .SelectMany(option => option.Aliases.Append(option.Name)).Where(name => name.StartsWith('-'))];
        return words.Where((word, at) => valued.Contains(word)
            && (at + 1 == words.Length || words[at + 1].StartsWith("--", StringComparison.Ordinal) || help.Contains(words[at + 1]))).FirstOrDefault();
    }

    private static Command ProductCommand(ProductDefinition product, TextWriter output)
    {
        var command = new Command(product.Id, product.Description);
        foreach (CommandSpec spec in product.Commands)
        {
            command.Subcommands.Add(SpecCommand(product, spec, output));
        }

        return command;
    }

    private static Command SpecCommand(ProductDefinition product, CommandSpec spec, TextWriter output)
    {
        var command = new Command(spec.Name, spec.Description);
        var readers = spec.Parameters.ToDictionary(parameter => parameter.Name, parameter => AddParameter(command, parameter));
        Func<ParseResult, OutputRequest> outputOptions = AddOutputOptions(command, spec);
        command.SetAction(parsed => CommandRunner.Run(product, spec, new Given(
            readers.ToDictionary(reader => reader.Key, reader => reader.Value(parsed)),
            outputOptions(parsed)), output));
        return command;
    }

    private static Func<ParseResult, IReadOnlyList<string>> AddParameter(Command command, Parameter parameter)
    {
        if (parameter.Positional)
        {
            System.CommandLine.Argument argument = parameter.Repeatable
                ? new Argument<string[]>(parameter.Name) { Arity = parameter.Required ? ArgumentArity.OneOrMore : ArgumentArity.ZeroOrMore }
                : new Argument<string>(parameter.Name) { Arity = parameter.Required ? ArgumentArity.ExactlyOne : ArgumentArity.ZeroOrOne };
            argument.Description = Help(parameter);
            command.Arguments.Add(argument);
            return parsed => Words(parsed.GetResult(argument));
        }

        if (parameter.Kind == ParameterKind.Flag)
        {
            var flag = new Option<bool>(Spelling(parameter)) { Description = Help(parameter) };
            command.Options.Add(flag);
            return parsed => parsed.GetValue(flag) ? [bool.TrueString] : [];
        }

        Option option = parameter.Repeatable ? new Option<string[]>(Spelling(parameter)) : new Option<string>(Spelling(parameter));
        option.Description = Help(parameter);
        option.Required = parameter.Required;
        option.HelpName = ValueName(parameter);
        command.Options.Add(option);
        return parsed => Words(parsed.GetResult(option));
    }

    // A command whose format may be a file set takes either output option; which one applies is known only once the format is.
    private static Func<ParseResult, OutputRequest> AddOutputOptions(Command command, CommandSpec spec)
    {
        bool file = spec.Output == OutputKind.File;
        bool directory = spec.Output == OutputKind.Directory || (file && MayWriteFileSet(spec));
        Option<string>? @out = file ? Add(command, new Option<string>("--out") { Required = !directory, HelpName = "path", Description = "The file to write." }) : null;
        Option<bool>? overwrite = file ? Add(command, new Option<bool>("--overwrite") { Description = "Replace the file --out names when it exists." }) : null;
        Option<string>? outDir = directory ? Add(command, new Option<string>("--out-dir") { Required = !file, HelpName = "path", Description = "The new directory to write the files into." }) : null;
        return parsed => new OutputRequest(
            @out is null ? null : parsed.GetValue(@out),
            outDir is null ? null : parsed.GetValue(outDir),
            overwrite is not null && parsed.GetValue(overwrite));
    }

    public static bool MayWriteFileSet(CommandSpec spec) =>
        spec.Parameters.Any(parameter => ChoosesOutput(parameter) && parameter.Formats!.Any(format => format.FileSet));

    /// <summary>Whether the format a caller gives this parameter decides what the command writes; a repeated one names several, so it decides nothing.</summary>
    public static bool ChoosesOutput(Parameter parameter) => parameter.Kind == ParameterKind.Format && !parameter.Repeatable;

    private static T Add<T>(Command command, T option)
        where T : Option
    {
        command.Options.Add(option);
        return option;
    }

    private static IReadOnlyList<string> Words(SymbolResult? result) => result is null ? [] : [.. result.Tokens.Select(token => token.Value)];

    private static string Help(Parameter parameter)
    {
        string? fallback = parameter.Default is null ? null : $"default {parameter.Default}";
        string limits = string.Join("; ", new[] { Range(parameter), fallback }.Where(part => part is not null));
        return limits.Length == 0 ? parameter.Help : $"{parameter.Help} ({limits})";
    }

    /// <summary>The bounds a parameter declares, as its help and its range error name them; null when it declares none.</summary>
    public static string? Range(Parameter parameter) => (parameter.Min, parameter.Max) switch
    {
        ({ } min, { } max) => $"{min} to {max}",
        ({ } min, null) => $"min {min}",
        (null, { } max) => $"max {max}",
        (null, null) => null,
    };

    private static string? ValueName(Parameter parameter) => parameter.Kind switch
    {
        ParameterKind.Choice => string.Join("|", parameter.Choices!),
        ParameterKind.Format => string.Join("|", parameter.Formats!.Select(format => format.Id)),
        ParameterKind.InputFile => "path",
        ParameterKind.Secret => "variable",
        ParameterKind.Json => "path|json",
        ParameterKind.Integer or ParameterKind.Number => "number",
        ParameterKind.Text => "text",
        // A flag's option takes no value to name.
        ParameterKind.Flag => null,
    };

    // The version is the host's own, the one schema reports, whatever executable or test runner is the entry assembly.
    private sealed class PrintVersion(TextWriter output) : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult)
        {
            output.WriteLine(CliHost.Version);
            return 0;
        }
    }
}
