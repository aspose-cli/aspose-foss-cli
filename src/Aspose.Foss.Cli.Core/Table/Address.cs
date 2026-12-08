using System.Text;
using System.Text.Json;

namespace Aspose.Foss.Cli.Core;

internal sealed record Step(Placement Placement, string[] Key);

/// <summary>An address checked against the table, not yet looked up in a document.</summary>
internal sealed record TableAddress(string Text, IKind Kind, IReadOnlyList<Step> Steps);

/// <summary>One step from a parent down to an object it holds.</summary>
internal sealed record Link(Placement Placement, object Parent, object Item);

/// <summary>An object found in a document, with the chain of objects that leads to it from the document.</summary>
internal sealed record Trail(IKind Kind, object Item, IReadOnlyList<Link> Links)
{
    public Trail Then(Link link) => new(link.Placement.Child, link.Item, [.. Links, link]);

    /// <summary>Whether the object is this one or one of its ancestors, which deleting it removes too.</summary>
    public bool Passes(object item) => Links.Any(link => Equals(link.Item, item));

    /// <summary>The address as the document stands now, taken again from every key on the way.</summary>
    public string Address(IKind root) =>
        Links.Count == 0 ? root.Name : string.Join('/', Links.Select(static link => Addresses.Step(link.Placement, link.Parent, link.Item)));
}

/// <summary>The address grammar: segments and keys from the document down, with <c>/</c> and <c>\</c> in a key escaped.</summary>
internal static class Addresses
{
    /// <param name="code">What a malformed address is where it was written: in ops or in an option.</param>
    public static TableAddress Parse(TableModel model, string text, ErrorCode code, int? index = null)
    {
        if (text == model.Root.Name)
        {
            return new TableAddress(text, model.Root, []);
        }

        List<string> tokens = Split(text);
        var steps = new List<Step>();
        IKind kind = model.Root;
        int position = 0;
        while (position < tokens.Count)
        {
            string segment = tokens[position++];
            Placement placement = model.Below(kind).FirstOrDefault(candidate => candidate.Segment == segment)
                ?? throw UnknownSegment(model, kind, steps.Count == 0, segment, text, code, index);
            if (position + placement.Key.Count > tokens.Count)
            {
                throw Refusals.Error(code, $"'{text}' is not an address: '{segment}' is followed by a key of {placement.Key.Count} part(s)", index, text);
            }

            string[] key = [.. tokens.GetRange(position, placement.Key.Count)];
            position += key.Length;
            CheckKey(placement, key, text, code, index);
            steps.Add(new Step(placement, key));
            kind = placement.Child;
        }

        return new TableAddress(text, kind, steps);
    }

    /// <summary>Finds the one object an address names, looking each step up as the document stands now.</summary>
    public static Trail Resolve(TableModel model, object document, TableAddress address, int? index = null)
    {
        var trail = new Trail(model.Root, document, []);
        foreach (Step step in address.Steps)
        {
            object[] found = [.. step.Placement.Find(trail.Item, step.Key)];
            if (found.Length != 1)
            {
                throw NotOne(model, trail, step, found, address.Text, index);
            }

            trail = trail.Then(new Link(step.Placement, trail.Item, found[0]));
        }

        return trail;
    }

    public static string Step(Placement placement, object parent, object item) => Step(placement.Segment, placement.KeyOf(parent, item));

    /// <summary>A step as a description writes it: the segment, and each part of the key by its name.</summary>
    public static string Form(Placement placement) =>
        string.Join('/', [placement.Segment, .. placement.Key.Select(static part => $"<{part.Schema["title"] ?? "key"}>")]);

    /// <summary>The address as a trail writes it, so that the two can be compared as text.</summary>
    public static string Canonical(TableAddress address, IKind root) =>
        address.Steps.Count == 0 ? root.Name : string.Join('/', address.Steps.Select(static step => Step(step.Placement.Segment, step.Key)));

    public static string Below(string parentAddress, IKind root, string step) => parentAddress == root.Name ? step : $"{parentAddress}/{step}";

    private static string Step(string segment, string[] key) => key.Length == 0 ? segment : $"{segment}/{KeyText(key)}";

    private static string KeyText(string[] key) => string.Join('/', key.Select(Escape));

    private static string Escape(string part) => part.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("/", "\\/", StringComparison.Ordinal);

    /// <summary>Splits at each <c>/</c> that is not written <c>\/</c>; <c>\/</c> and <c>\\</c> read back as <c>/</c> and <c>\</c>.</summary>
    private static List<string> Split(string text)
    {
        var tokens = new List<string>();
        var token = new StringBuilder();
        for (int position = 0; position < text.Length; position++)
        {
            char current = text[position];
            if (current == '\\' && position + 1 < text.Length && text[position + 1] is '/' or '\\')
            {
                token.Append(text[++position]);
            }
            else if (current == '/')
            {
                tokens.Add(token.ToString());
                token.Clear();
            }
            else
            {
                token.Append(current);
            }
        }

        tokens.Add(token.ToString());
        return tokens;
    }

    private static void CheckKey(Placement placement, string[] key, string text, ErrorCode code, int? index)
    {
        for (int part = 0; part < key.Length; part++)
        {
            try
            {
                placement.Key[part].DecodeObject(JsonSerializer.SerializeToElement(key[part]));
            }
            catch (FormatException invalid)
            {
                throw Refusals.Error(code, $"'{text}' is not an address: the key of '{placement.Segment}': {invalid.Message}", index, text, key[part]);
            }
        }
    }

    private static CliError UnknownSegment(TableModel model, IKind kind, bool atStart, string segment, string text, ErrorCode code, int? index)
    {
        IEnumerable<string> segments = model.Below(kind).Select(static placement => placement.Segment);
        string where = atStart ? "at the start of an address" : $"below a {kind.Name}";
        return Refusals.Error(code, $"'{text}' is not an address: there is no segment '{segment}' {where}", index, text, segment,
            atStart ? [model.Root.Name, .. segments] : segments);
    }

    private static CliError NotOne(TableModel model, Trail parent, Step step, object[] found, string at, int? index)
    {
        string where = parent.Address(model.Root);
        string requested = step.Key.Length == 0 ? step.Placement.Segment : KeyText(step.Key);
        if (found.Length > 1)
        {
            return Refusals.Error(ErrorCode.ADDRESS_AMBIGUOUS, $"{step.Placement.Segment} '{requested}' in {where} names {found.Length} objects", index, at, requested,
                Keys(step.Placement, parent.Item, found));
        }

        IEnumerable<string>? available = step.Placement.List is { } list ? Keys(step.Placement, parent.Item, list(parent.Item)) : null;
        return Refusals.Error(ErrorCode.ADDRESS_NOT_FOUND, $"no {step.Placement.Segment} '{requested}' in {where}", index, at, requested, available);
    }

    /// <summary>The keys of children, taken only for those a refusal lists: the others are only counted.</summary>
    private static IEnumerable<string> Keys(Placement placement, object parent, IEnumerable<object> children) =>
        children.Select((child, position) => position < Undeclared.Listed ? KeyText(placement.KeyOf(parent, child)) : string.Empty);
}
