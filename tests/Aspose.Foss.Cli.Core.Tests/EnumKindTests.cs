using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

// The edge table's page "align" row takes Right and Left only, of Left, Center, Right and Justify.
public class EnumKindTests
{
    [Fact]
    public void A_member_the_kind_does_not_list_is_refused_like_a_malformed_value()
    {
        CliError error = Batches.RefusalWithEdges(ToyTable.Sample(), """{"ops": [{"set": "page/1", "props": {"align": "Center"}}]}""");

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal("Center", (string?)error.Details!["requested"]);
        Assert.Equal(["Right", "Left"], error.Details!["available"]!.Strings());
    }

    [Fact]
    public void A_value_that_is_no_name_is_refused_listing_the_members()
    {
        CliError error = Batches.RefusalWithEdges(ToyTable.Sample(), """{"ops": [{"set": "page/1", "props": {"align": 0}}]}""");

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal("0", (string?)error.Details!["requested"]);
        Assert.Equal(["Right", "Left"], error.Details!["available"]!.Strings());
    }

    [Fact]
    public void The_schema_lists_exactly_the_listed_members_in_the_order_given()
    {
        Assert.Equal(["Right", "Left"], ToyTable.AlignKind.Schema["enum"].Strings());
    }

    [Fact]
    public void Reading_writes_any_member_by_its_name_even_one_the_kind_does_not_list()
    {
        ToyDoc doc = ToyTable.Sample();
        doc.Pages[0].Align = Align.Justify;

        Item page = Table.Read(ToyTable.BuildWithEdges(), doc, "page/1", [], null, 1).Items[0];

        Assert.Equal("Justify", page.Props.Text("align"));
    }

    private enum Aliased
    {
        First = 1,
        Alias = 1,
        Second = 2,
    }

    private enum LargeEnum
    {
        M01, M02, M03, M04, M05, M06, M07, M08, M09, M10,
        M11, M12, M13, M14, M15, M16, M17, M18, M19, M20,
        M21, M22, M23, M24, M25, M26, M27, M28, M29, M30,
        M31, M32, M33, M34, M35, M36, M37, M38, M39, M40,
        M41, M42, M43, M44, M45, M46, M47, M48, M49, M50,
        M51, M52, M53, M54, M55,
    }

    private sealed class EnumHolder<T>
    {
        public T Value { get; set; } = default!;
    }

    private static DocumentTable<EnumHolder<T>> BuildEnumTable<T>(ValueKind<T> kind)
    {
        ObjectKind<EnumHolder<T>> root = new("doc", "Doc.");
        root.Add(new Row<EnumHolder<T>, T>("value", "Value.", kind, h => h.Value) { Set = (h, v) => h.Value = v });
        return new DocumentTable<EnumHolder<T>>(root);
    }

    [Fact]
    public void Aliased_enum_members_are_deduplicated_in_schema_and_errors()
    {
        ValueKind<Aliased> kind = ValueKinds.Enum(Aliased.First, Aliased.Alias, Aliased.Second);

        string[] schemaMembers = kind.Schema["enum"].Strings();
        Assert.Equal(2, schemaMembers.Length);
        Assert.Equal(schemaMembers.Distinct(StringComparer.Ordinal).Count(), schemaMembers.Length);

        DocumentTable<EnumHolder<Aliased>> table = BuildEnumTable(kind);
        CliError error = Assert.Throws<CliError>(() => Table.Parse(table, Json.Parse("""{"ops": [{"set": "doc", "props": {"value": "Nope"}}]}""")));

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(schemaMembers, error.Details!["available"].Strings());
    }

    [Fact]
    public void An_enum_with_more_than_50_members_caps_the_error_message_and_details_at_50_plus_and_N_more()
    {
        ValueKind<LargeEnum> kind = ValueKinds.Enum<LargeEnum>();
        DocumentTable<EnumHolder<LargeEnum>> table = BuildEnumTable(kind);

        CliError error = Assert.Throws<CliError>(() => Table.Parse(table, Json.Parse("""{"ops": [{"set": "doc", "props": {"value": "Bogus"}}]}""")));

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(50, error.Details!["available"].Strings().Length);
        Assert.Equal(55, error.Details["availableCount"]!.GetValue<int>());
        Assert.Contains("and 5 more", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("M51", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("M55", error.Message, StringComparison.Ordinal);
    }
}
