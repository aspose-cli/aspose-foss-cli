using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

public class BindTests
{
    private const string Ops = """
        {"ops": [
          {"do": "count"},
          {"do": "seal", "args": {"data": "sealed.bin", "key": "KEY"}},
          {"do": "attach", "args": {"data": "logo.bin"}},
          {"do": "protect", "args": {"password": "NEW_PW"}},
          {"do": "append", "args": {"source": "other.toy", "sourcePassword": "SRC_PW"}}
        ]}
        """;

    private sealed class Owner(Action? onDispose = null) : IDisposable
    {
        public int DisposeCount { get; private set; }

        public bool Disposed => DisposeCount > 0;

        public void Dispose()
        {
            DisposeCount++;
            onDispose?.Invoke();
        }
    }

    private static object ValueOf(ResourceRef reference) => reference.Declaration.Name switch
    {
        "data" => new byte[] { 1, 2, 3 },
        "password" or "key" => new Secret("s3cret"),
        "source" => new ToyDoc { Pages = [new Page { Width = 9, Text = "appended" }] },
        _ => throw new InvalidOperationException(reference.Declaration.Name),
    };

    [Fact]
    public void Parse_lists_every_outside_thing_in_operation_then_declaration_order_and_reads_none()
    {
        Plan plan = Table.Parse(ToyTable.Build(), Json.Parse(Ops));

        Assert.Equal(
            [(1, "key", "KEY"), (1, "data", "sealed.bin"), (2, "data", "logo.bin"), (3, "password", "NEW_PW"), (4, "source", "other.toy")],
            plan.References.Select(r => (r.Index, r.Declaration.Name, r.Name)));
    }

    [Theory]
    [InlineData("""{"source": "other.toy", "sourcePassword": "SRC_PW"}""", "SRC_PW")]
    [InlineData("""{"source": "other.toy"}""", null)]
    public void A_second_document_s_password_variable_goes_with_its_reference_and_is_no_reference_of_its_own(string args, string? variable)
    {
        Plan plan = Table.Parse(ToyTable.Build(), Json.Parse($$"""{"ops": [{"do": "append", "args": {{args}} }]}"""));

        ResourceRef reference = Assert.Single(plan.References);
        Assert.Equal(("source", "other.toy", variable), (reference.Declaration.Name, reference.Name, reference.PasswordVariable));
    }

    [Fact]
    public void Bind_fetches_every_outside_thing_in_operation_then_declaration_order_and_each_action_receives_its_value()
    {
        DocumentTable<ToyDoc> table = ToyTable.Build();
        Plan plan = Table.Parse(table, Json.Parse(Ops));
        List<string> fetched = [];

        using BoundBatch batch = Table.Bind(plan, r =>
        {
            fetched.Add(r.Name);
            return (ValueOf(r), null);
        });
        Assert.Equal(["KEY", "sealed.bin", "logo.bin", "NEW_PW", "other.toy"], fetched);

        ToyDoc doc = ToyTable.Sample();
        Table.Apply(table, doc, batch);
        Assert.Equal([Convert.ToBase64String([1, 2, 3]), Convert.ToBase64String([1, 2, 3])], doc.Attachments);
        Assert.Equal("appended", doc.Pages[^1].Text);
    }

    [Fact]
    public void Disposing_the_bound_batch_releases_every_owner()
    {
        List<Owner> owners = [];
        BoundBatch batch = Table.Bind(Table.Parse(ToyTable.Build(), Json.Parse(Ops)), r =>
        {
            Owner owner = new();
            owners.Add(owner);
            return (ValueOf(r), owner);
        });

        batch.Dispose();

        Assert.Equal(5, owners.Count);
        Assert.All(owners, o => Assert.True(o.Disposed));
    }

    [Fact]
    public void Disposing_the_bound_batch_is_idempotent()
    {
        List<Owner> owners = [];
        BoundBatch batch = Table.Bind(Table.Parse(ToyTable.Build(), Json.Parse(Ops)), r =>
        {
            Owner owner = new();
            owners.Add(owner);
            return (ValueOf(r), owner);
        });

        batch.Dispose();
        batch.Dispose();

        Assert.Equal(5, owners.Count);
        Assert.All(owners, o => Assert.Equal(1, o.DisposeCount));
    }

    [Fact]
    public void Disposing_the_bound_batch_still_disposes_remaining_owners_when_an_earlier_dispose_throws()
    {
        List<Owner> owners = [];
        BoundBatch batch = Table.Bind(Table.Parse(ToyTable.Build(), Json.Parse(Ops)), r =>
        {
            Owner owner = owners.Count == 0
                ? new Owner(() => throw new InvalidOperationException("dispose failed"))
                : new Owner();
            owners.Add(owner);
            return (ValueOf(r), owner);
        });

        try
        {
            batch.Dispose();
        }
        catch (Exception)
        {
            // Whether Dispose surfaces or suppresses cleanup errors, every remaining owner must be released.
        }

        Assert.Equal(5, owners.Count);
        Assert.All(owners, o => Assert.Equal(1, o.DisposeCount));
    }

    [Fact]
    public void When_binding_fails_a_throwing_owner_dispose_does_not_mask_the_primary_CliError_and_releases_remaining_owners()
    {
        List<Owner> owners = [];
        Plan plan = Table.Parse(ToyTable.Build(), Json.Parse(Ops));

        CliError error = Assert.Throws<CliError>(() => Table.Bind(plan, r =>
        {
            if (owners.Count == 2)
            {
                throw new CliError(ErrorCode.FILE_NOT_FOUND, "Gone.");
            }

            Owner owner = owners.Count == 0
                ? new Owner(() => throw new InvalidOperationException("dispose failed"))
                : new Owner();
            owners.Add(owner);
            return (ValueOf(r), owner);
        }));

        Assert.Equal(ErrorCode.FILE_NOT_FOUND, error.Code);
        Assert.Equal(2, owners.Count);
        Assert.All(owners, o => Assert.Equal(1, o.DisposeCount));
    }

    [Fact]
    public void When_binding_stops_half_way_the_owners_already_handed_are_released_and_the_error_reaches_the_caller()
    {
        List<Owner> owners = [];
        Plan plan = Table.Parse(ToyTable.Build(), Json.Parse(Ops));

        CliError error = Assert.Throws<CliError>(() => Table.Bind(plan, r =>
        {
            if (owners.Count == 2)
            {
                throw new CliError(ErrorCode.FILE_NOT_FOUND, "Gone.");
            }

            Owner owner = new();
            owners.Add(owner);
            return (ValueOf(r), owner);
        }));

        Assert.Equal(ErrorCode.FILE_NOT_FOUND, error.Code);
        Assert.All(owners, o => Assert.True(o.Disposed));
    }

    private static object BindFailingAt(string name, Exception error)
    {
        Plan plan = Table.Parse(ToyTable.Build(), Json.Parse(Ops));
        return Assert.ThrowsAny<Exception>(() => Table.Bind(plan, r => r.Name == name ? throw error : (ValueOf(r), null)));
    }

    [Fact]
    public void An_error_fetching_an_outside_thing_names_the_operation_of_its_reference()
    {
        CliError error = Assert.IsType<CliError>(BindFailingAt("logo.bin",
            new CliError(ErrorCode.FILE_NOT_FOUND, "Gone.", new System.Text.Json.Nodes.JsonObject { ["path"] = "logo.bin" })));

        Assert.Equal(ErrorCode.FILE_NOT_FOUND, error.Code);
        Assert.Equal("ops[2]: Gone.", error.Message);
        Assert.Equal(2, error.Details!["index"]!.GetValue<int>());
        Assert.Equal("logo.bin", error.Details["path"]!.GetValue<string>());
    }

    public static TheoryData<Exception> NamedErrors() =>
    [
        new CliError(ErrorCode.FILE_NOT_FOUND, "Gone.", new System.Text.Json.Nodes.JsonObject { ["index"] = 7 }),
        new OperationFailure(7, new InvalidOperationException("Broken.")),
    ];

    [Theory]
    [MemberData(nameof(NamedErrors))]
    public void An_error_fetching_an_outside_thing_that_already_names_its_operation_passes_unchanged(Exception thrown)
    {
        Assert.Same(thrown, BindFailingAt("logo.bin", thrown));
    }

    [Fact]
    public void An_engine_failure_fetching_an_outside_thing_reaches_the_caller_with_the_operation_of_its_reference()
    {
        InvalidOperationException thrown = new("Broken.");

        OperationFailure failure = Assert.IsType<OperationFailure>(BindFailingAt("logo.bin", thrown));

        Assert.Equal(2, failure.Index);
        Assert.Same(thrown, failure.InnerException);
    }

    [Fact]
    public void A_password_change_reaches_the_command_and_stays_out_of_the_report()
    {
        (IReadOnlyList<OpReport> reports, Applied applied) = Batches.Edit(ToyTable.Sample(),
            """{"ops": [{"do": "protect", "args": {"password": "NEW_PW"}}]}""", r => (ValueOf(r), null));

        Assert.True(applied.PasswordChanged);
        Assert.Equal("s3cret", applied.Password!.Reveal());
        Assert.DoesNotContain("s3cret", System.Text.Json.JsonSerializer.Serialize(Assert.Single(reports)));
    }
}
