using System.Text.Json.Nodes;
using Aspose.Foss.Cli.Core;

namespace Aspose.Foss.Cli.Host;

/// <summary>What the caller wrote for one command: the words of each parameter and the output options.</summary>
internal sealed record Given(IReadOnlyDictionary<string, IReadOnlyList<string>> Words, OutputRequest Output);

/// <summary>The one path every command takes: bind, check the output, stage, run, publish, report.</summary>
internal static class CommandRunner
{
    public static int Run(ProductDefinition product, CommandSpec spec, Given given, TextWriter output)
    {
        var inputs = new Inputs();
        Args args = ParameterBinder.Bind(spec.Parameters, given.Words, inputs);
        OutputTarget? target = PlanOutput(spec, args, given.Output);

        var warnings = new List<Warning>();
        JsonObject result = target is null
            ? Wire.Serialize(Execute(product, spec, new Call(args, null, null, inputs, warnings.Add)), spec.ResultType)
            : target.Produce(stage => Wire.Serialize(Execute(product, spec, new Call(args, stage, target.FileName, inputs, warnings.Add)), spec.ResultType));

        warnings.AddRange(NetworkGate.Blocked());
        if (warnings.Count > 0)
        {
            result["warnings"] = new JsonArray([.. warnings.Select(Wire.ToNode)]);
        }

        Wire.WriteLine(output, result);
        return 0;
    }

    // What a command throws is a boundary: an engine's exception becomes the product's error or ENGINE_ERROR.
    private static object Execute(ProductDefinition product, CommandSpec spec, Call call)
    {
        try
        {
            return spec.Run(call);
        }
        catch (Exception thrown) when (thrown is not CliError)
        {
            var failed = thrown as OperationFailure;
            Exception cause = failed?.InnerException ?? thrown;
            CliError error = product.Translate(cause) ?? EngineError(cause);
            throw failed is null ? error : OperationFailure.Name(error, failed.Index);
        }
    }

    private static CliError EngineError(Exception thrown)
    {
        var details = new JsonObject { ["type"] = thrown.GetType().FullName, ["message"] = thrown.Message };
        // An engine can wrap what went wrong in a message that does not say it, such as a missing system library.
        if (thrown.InnerException is not null)
        {
            details["cause"] = thrown.GetBaseException().Message;
        }

        return new CliError(ErrorCode.ENGINE_ERROR, thrown.Message, details);
    }

    // The caller's chosen format decides what is written; a format that writes a set of files turns a file output into a directory.
    private static OutputTarget? PlanOutput(CommandSpec spec, Args args, OutputRequest request)
    {
        Format? chosen = spec.Parameters
            .Where(parameter => parameter.Kind == ParameterKind.Format && !parameter.Repeatable && args.Has(parameter.Name))
            .Select(parameter => args.Get<Format>(parameter.Name))
            .FirstOrDefault();
        OutputKind kind = spec.Output == OutputKind.File && chosen is { FileSet: true } ? OutputKind.Directory : spec.Output;
        return OutputTarget.Plan(kind, request, chosen ?? spec.Writes);
    }
}
