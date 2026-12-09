using System.Globalization;
using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

// A strip of slots whose engine gives no stable object: a slot is only a position, and the product
// refuses to name one after an add in front has moved what was there, as Slides does with table rows.
public class StalePositionTests
{
    private const string Moved = "A slot in front was added after this slot was touched.";

    private sealed class Strip
    {
        public List<string> Texts { get; } = [];

        public int Version { get; set; }
    }

    private sealed record Slot(Strip Strip, int Index, int Version);

    private static DocumentTable<Strip> Build()
    {
        ObjectKind<Strip> strip = new("strip", "A strip.");
        ObjectKind<Slot> slot = new("slot", "A slot.");
        slot.Add(new Row<Slot, string>("text", "The text.", ValueKinds.Text, s => s.Strip.Texts[s.Index]) { Set = (s, v) => s.Strip.Texts[s.Index] = v });
        DocumentTable<Strip> table = new(strip);
        table.Place(strip, slot,
            new Locator<Strip, Slot>(
                "slot",
                [ValueKinds.Key("ordinal", "^[1-9][0-9]{0,8}$")],
                (owner, s) => s.Version == owner.Version
                    ? [(s.Index + 1).ToString(CultureInfo.InvariantCulture)]
                    : throw new CliError(ErrorCode.OPS_INVALID, Moved),
                (owner, key) => int.Parse(key[0], CultureInfo.InvariantCulture) is int n && n <= owner.Texts.Count ? [new Slot(owner, n - 1, owner.Version)] : [])
            {
                List = owner => owner.Texts.Select((_, index) => new Slot(owner, index, owner.Version)),
            },
            new Adder<Strip, Slot>("slot", "Puts a slot in front of the others.", [Argument.Value("text", "The text.", ValueKinds.Text)],
                (owner, args) =>
                {
                    owner.Texts.Insert(0, args.Get<string>("text"));
                    owner.Version++;
                    return new Slot(owner, 0, owner.Version);
                }));
        return table;
    }

    private static Strip Of(params string[] texts)
    {
        Strip strip = new();
        strip.Texts.AddRange(texts);
        return strip;
    }

    // The third operation reaches the moved slot again at its new position; the refusal still names the first.
    [Fact]
    public void A_position_made_stale_by_a_later_operation_is_refused_naming_the_operation_that_touched_it_not_a_later_one()
    {
        DocumentTable<Strip> table = Build();
        Plan plan = Table.Parse(table, Json.Parse("""
            {"ops": [
              {"set": "slot/1", "props": {"text": "touched"}},
              {"add": "slot", "in": "strip", "args": {"text": "in front"}},
              {"set": "slot/2", "props": {"text": "touched again"}}
            ]}
            """));
        Strip strip = Of("first", "second");

        CliError error = Assert.Throws<CliError>(() =>
        {
            using BoundBatch batch = Table.Bind(plan, reference => throw new InvalidOperationException($"The batch names {reference.Name}."));
            Applied applied = Table.Apply(table, strip, batch);
            Table.ReadBack(table, Of([.. strip.Texts]), applied);
        });

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(0, error.Details!["index"]!.GetValue<int>());
        Assert.Equal($"ops[0]: {Moved}", error.Message);
    }
}
