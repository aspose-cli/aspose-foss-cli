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
            : Produce(product, spec, new Call(args, null, target.FileName, inputs, warnings.Add), target);

        warnings.AddRange(NetworkGate.Blocked());
        if (warnings.Count > 0)
        {
            result["warnings"] = new JsonArray([.. warnings.Select(Wire.ToNode)]);
        }

        Wire.WriteLine(output, result);
        return 0;
    }

    private static JsonObject Produce(ProductDefinition product, CommandSpec spec, Call call, OutputTarget target)
    {
        string stage = target.CreateStage();
        try
        {
            object value = Execute(product, spec, call with { Stage = stage });
            // Serialized before publishing, so a result that cannot be written never leaves a published target behind.
            JsonObject result = Wire.Serialize(value, spec.ResultType);
            target.Publish(stage, result);
            return result;
        }
        finally
        {
            OutputTarget.Remove(stage);
        }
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
            CliError error = product.Translate(cause) ?? new CliError(ErrorCode.ENGINE_ERROR, cause.Message, new JsonObject
            {
                ["type"] = cause.GetType().FullName,
                ["message"] = cause.Message,
            });
            throw failed is null ? error : OperationFailure.Name(error, failed.Index);
        }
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
