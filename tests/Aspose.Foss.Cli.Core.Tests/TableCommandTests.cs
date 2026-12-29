using System.Text.RegularExpressions;
using Aspose.Foss.Cli.Core.Tests.Toy;

namespace Aspose.Foss.Cli.Core.Tests;

public sealed class TableCommandTests : IDisposable
{
    private readonly string dir = Directory.CreateTempSubdirectory("aspose-foss-core-tests-").FullName;

    private readonly ToyEngine engine = new();

    private readonly List<Warning> warnings = [];

    private readonly FakeInputs inputs = new(new() { ["NEW_PW"] = "s3cret", ["SRC_PW"] = "src" });

    public TableCommandTests()
    {
        Directory.CreateDirectory(Stage);
        ToyFile.Write(Input, ToyTable.Sample());
    }

    private string Stage => Path.Combine(dir, "stage");

    private string Input => Path.Combine(dir, "input.toy");

    public void Dispose() => Directory.Delete(dir, recursive: true);

    private static CommandSpec[] All(DocumentAccess<ToyDoc> access) =>
        [TableCommands.Read(access), TableCommands.Search(access), TableCommands.Create(access), TableCommands.Edit(access)];

    private Call CallWith(Dictionary<string, object?> values, string? fileName = null) =>
        new(new Args(values), fileName is null ? null : Stage, fileName, inputs, warnings.Add);

    private object Run(CommandSpec command, Dictionary<string, object?> values, string? fileName = null) =>
        command.Run(CallWith(values, fileName));

    private EditResult Edit(string ops, string fileName = "out.toy", Secret? password = null)
    {
        Dictionary<string, object?> values = new() { ["file"] = Input, ["ops"] = Json.Parse(ops) };
        if (password is not null)
        {
            values["password"] = password;
        }

        return (EditResult)Run(TableCommands.Edit(engine.Access()), values, fileName);
    }

    private CliError EditRefused(string ops, string fileName = "out.toy") =>
        Assert.Throws<CliError>(() => Edit(ops, fileName));

    private object RunAt(CommandSpec command, string? at, Dictionary<string, object?> values)
    {
        if (at is not null)
        {
            values["at"] = at;
        }

        return Run(command, values);
    }

    // The address forms the one NOT_LISTED warning gives, sorted; nothing when there is no warning.
    private string NotListed()
    {
        if (warnings.Count == 0)
        {
            return "";
        }

        Warning warning = Assert.Single(warnings);
        Assert.Equal("NOT_LISTED", warning.Code);
        Assert.Contains("--at", warning.Message);
        return string.Join(' ', Regex.Matches(warning.Message, @"\w+(/[\w<>]+)+").Select(form => form.Value).Order(StringComparer.Ordinal));
    }

    private string[] Staged() => [.. Directory.EnumerateFileSystemEntries(Stage).Select(p => Path.GetFileName(p))];

    [Fact]
    public void The_four_commands_declare_the_parameters_and_output_of_the_contract()
    {
        CommandSpec[] commands = All(engine.Access(passwords: true));

        Assert.Equal(
            [
                ("read", OutputKind.None, "at file from kind limit password"),
                ("search", OutputKind.None, "at file from limit match-case password pattern regex"),
                ("create", OutputKind.File, "ops"),
                ("edit", OutputKind.File, "file ops password"),
            ],
            commands.Select(c => (c.Name, c.Output, string.Join(' ', c.Parameters.Select(p => p.Name).Order(StringComparer.Ordinal)))));
    }

    [Fact]
    public void Without_passwords_no_command_takes_a_password()
    {
        Assert.All(All(engine.Access(passwords: false)), c => Assert.DoesNotContain(c.Parameters, p => p.Name == "password"));
    }

    [Fact]
    public void The_parameters_take_the_forms_the_contract_states()
    {
        CommandSpec[] commands = All(engine.Access());
        Parameter Of(string command, string name) => commands.Single(c => c.Name == command).Parameters.Single(p => p.Name == name);

        Parameter file = Of("read", "file");
        Assert.Equal((ParameterKind.InputFile, true, true), (file.Kind, file.Positional, file.Required));
        Assert.Equal(new[] { ToyFormats.Toy, ToyFormats.ToyX }, file.Formats!);
        Assert.Equal((ParameterKind.Text, true), (Of("read", "kind").Kind, Of("read", "kind").Repeatable));
        Parameter limit = Of("read", "limit");
        Assert.Equal((ParameterKind.Integer, 1, 500), (limit.Kind, limit.Min, limit.Max));
        Assert.Equal(50, Assert.IsType<int>(limit.Default));
        Assert.Equal((ParameterKind.Text, true), (Of("search", "pattern").Kind, Of("search", "pattern").Required));
        Assert.Equal((ParameterKind.Flag, ParameterKind.Flag), (Of("search", "regex").Kind, Of("search", "match-case").Kind));
        Assert.Equal((ParameterKind.Json, false), (Of("create", "ops").Kind, Of("create", "ops").Required));
        Assert.Equal((ParameterKind.Json, true), (Of("edit", "ops").Kind, Of("edit", "ops").Required));
        Assert.Equal(ParameterKind.Secret, Of("edit", "password").Kind);
    }

    [Fact]
    public void Read_returns_the_input_s_format_and_objects()
    {
        ReadResult result = (ReadResult)Run(TableCommands.Read(engine.Access()), new() { ["file"] = Input, ["at"] = "page/2", ["limit"] = 50 });

        Assert.Equal(("toy", false, null), (result.Format, result.Encrypted, result.Next));
        Assert.Equal(["page/2", "page/2/shape/star"], result.Objects.Select(o => o.At));
        Assert.All(engine.Leases, l => Assert.True(l.Disposed));
    }

    [Fact]
    public void Search_returns_the_input_s_format_and_hits()
    {
        SearchResult result = (SearchResult)Run(TableCommands.Search(engine.Access()),
            new() { ["file"] = Input, ["pattern"] = "d", ["regex"] = false, ["match-case"] = false, ["limit"] = 2 });

        Assert.Equal(("toy", false), (result.Format, result.Encrypted));
        Assert.Equal(["page/1", "page/2"], result.Hits.Select(h => h.At));
        Assert.NotNull(result.Next);
        Assert.All(engine.Leases, l => Assert.True(l.Disposed));
    }

    // The table reaches the cells of the document only by address, and the cells of a page only through its grid, which is not listed.
    [Theory]
    [InlineData(null, "cell/<ref> page/<ordinal>/grid", "")]
    [InlineData("page/1", "page/1/grid", "")]
    [InlineData("page/1/notes", "", "")]
    [InlineData("page/1/grid", "", "page/1/grid/cell/A1")]
    [InlineData("cell/B2", "", "cell/B2")]
    public void A_search_warns_of_the_searchable_kinds_it_did_not_reach(string? at, string notListed, string hits)
    {
        Dictionary<string, object?> values = new() { ["file"] = Input, ["pattern"] = "hello (cell|grid)", ["regex"] = true, ["match-case"] = false, ["limit"] = 50 };

        SearchResult result = (SearchResult)RunAt(TableCommands.Search(engine.Access(table: ToyTable.BuildWithEdges)), at, values);

        Assert.Equal(hits, string.Join(' ', result.Hits.Select(h => h.At)));
        Assert.Equal(notListed, NotListed());
    }

    [Theory]
    [InlineData(null, "", "")]
    [InlineData(null, "page", "")]
    [InlineData(null, "grid", "page/<ordinal>/grid")]
    [InlineData(null, "page cell", "cell/<ref> page/<ordinal>/grid")]
    [InlineData("page/2", "cell", "page/2/grid")]
    [InlineData("page/1/grid", "cell", "")]
    [InlineData("cell/B2", "cell", "")]
    public void A_read_warns_of_the_kinds_it_was_asked_for_and_did_not_reach(string? at, string kinds, string notListed)
    {
        Dictionary<string, object?> values = new() { ["file"] = Input, ["limit"] = 50 };
        if (kinds != "")
        {
            values["kind"] = kinds.Split(' ');
        }

        RunAt(TableCommands.Read(engine.Access(table: ToyTable.BuildWithEdges)), at, values);

        Assert.Equal(notListed, NotListed());
    }

    [Fact]
    public void Edit_writes_the_stage_file_and_reports_what_the_reopened_file_holds()
    {
        EditResult result = Edit("""{"ops": [{"set": "page/1", "props": {"width": 5000}}]}""");

        Assert.Equal(["out.toy"], Staged());
        Assert.Equal(ToyFile.MaxWidth, ToyFile.Read(Path.Combine(Stage, "out.toy")).Doc.Pages[0].Width);
        Assert.Equal(("toy", false), (result.Format, result.Encrypted));
        Assert.Equal(ToyFile.MaxWidth, Assert.Single(result.Ops).Now.Int("width"));
    }

    [Theory]
    [InlineData("new.toy", "toy")]
    [InlineData("new.toyx", "toyx")]
    public void Create_without_ops_writes_an_empty_document_of_the_output_s_format(string fileName, string format)
    {
        EditResult result = (EditResult)Run(TableCommands.Create(engine.Access()), new(), fileName);

        Assert.Equal(format, Assert.Single(engine.Creates).Id);
        Assert.Equal([fileName], Staged());
        Assert.Equal(format, ToyFile.Read(Path.Combine(Stage, fileName)).Format);
        Assert.Equal((format, false), (result.Format, result.Encrypted));
        Assert.Empty(result.Ops);
    }

    [Fact]
    public void Create_with_ops_applies_them_to_the_new_document_and_reads_them_back()
    {
        EditResult result = (EditResult)Run(TableCommands.Create(engine.Access()),
            new() { ["ops"] = Json.Parse("""{"ops": [{"add": "page", "in": "document", "args": {"width": 40}}]}""") }, "new.toy");

        Assert.Equal(40, Assert.Single(ToyFile.Read(Path.Combine(Stage, "new.toy")).Doc.Pages).Width);
        OpReport report = Assert.Single(result.Ops);
        Assert.Equal(("page/1", 40), (report.At, report.Now.Int("width")));
    }

    [Fact]
    public void Edit_to_an_extension_of_another_format_is_refused_before_anything_is_opened()
    {
        CliError error = EditRefused("""{"ops": [{"set": "page/1", "props": {"width": 1}}]}""", "out.toyx");

        Assert.Equal(ErrorCode.FORMAT_UNSUPPORTED, error.Code);
        Assert.Empty(engine.Opens);
        Assert.Empty(Staged());
    }

    [Fact]
    public void Create_and_edit_declare_the_products_formats_as_written()
    {
        DocumentAccess<ToyDoc> access = engine.Access();

        Assert.Equal(access.Formats, TableCommands.Create(access).Writes);
        Assert.Equal(access.Formats, TableCommands.Edit(access).Writes);
    }

    [Fact]
    public void Read_refuses_a_kind_the_table_does_not_have_with_what_is_available()
    {
        CliError error = Assert.Throws<CliError>(() =>
            Run(TableCommands.Read(engine.Access()), new() { ["file"] = Input, ["kind"] = new[] { "page", "widget" }, ["limit"] = 50 }));

        Assert.Equal(ErrorCode.OPTION_INVALID, error.Code);
        Assert.Equal("widget", error.Details!["requested"]!.GetValue<string>());
        Assert.Contains("cell", error.Details["available"].Strings());
    }

    [Fact]
    public void An_invalid_batch_is_refused_before_the_input_or_any_outside_thing_is_read()
    {
        CliError error = EditRefused($$"""
            {"ops": [
              {"do": "attach", "args": {"data": "{{Json.PathIn(Path.Combine(dir, "missing.bin"))}}"} },
              {"set": "document", "props": {"version": 4} }
            ]}
            """);

        Assert.Equal(ErrorCode.OPS_INVALID, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
        Assert.Empty(engine.Opens);
        Assert.Empty(inputs.Admitted);
        Assert.Empty(Staged());
    }

    [Theory]
    [InlineData("""{"delete": "page/9"}""", ErrorCode.ADDRESS_NOT_FOUND)]
    [InlineData("""{"set": "page/3/shape/pic", "props": {"caption": "x"}}""", ErrorCode.OPS_INVALID)]
    [InlineData("""{"set": "page/1/shape/logo", "props": {"label": "x"}}""", ErrorCode.OPS_INVALID)]
    [InlineData("""{"set": "page/3/shape/pic", "props": {"x": 5}}""", ErrorCode.ENGINE_ERROR)]
    [InlineData("""{"add": "image", "in": "page/3", "args": {"name": "new", "uri": "b.png"}, "props": {"x": 5}}""", ErrorCode.ENGINE_ERROR)]
    public void A_failing_operation_saves_nothing(string last, ErrorCode code)
    {
        ToyDoc doc = ToyTable.Sample();
        doc.Pages[2].Shapes.Add(new ImageShape { Name = "pic", Uri = "a.png" });
        ToyFile.Write(Input, doc);
        string before = File.ReadAllText(Input);

        CliError error = EditRefused($$"""{"ops": [{"set": "page/1", "props": {"width": 1} }, {{last}}]}""");

        Assert.Equal(code, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
        Assert.Empty(engine.Saves);
        Assert.Empty(Staged());
        Assert.Equal(before, File.ReadAllText(Input));
    }

    [Fact]
    public void An_action_that_changes_the_password_makes_the_reopen_use_the_new_one()
    {
        EditResult result = Edit("""{"ops": [{"do": "protect", "args": {"password": "NEW_PW"}}]}""");

        Assert.Equal("s3cret", engine.Opens[^1].Password!.Reveal());
        Assert.Equal("s3cret", ToyFile.Read(Path.Combine(Stage, "out.toy")).Password);
        Assert.True(result.Encrypted);
    }

    [Fact]
    public void An_action_that_clears_the_password_reopens_without_one()
    {
        ToyFile.Write(Input, ToyTable.Sample(), password: "pw");

        var result = (EditResult)Run(
            TableCommands.Edit(engine.Access(table: ToyTable.BuildWithEdges)),
            new() { ["file"] = Input, ["ops"] = Json.Parse("""{"ops": [{"do": "unprotect"}]}"""), ["password"] = new Secret("pw") },
            "out.toy");

        Assert.Null(engine.Opens[^1].Password);
        Assert.Null(ToyFile.Read(Path.Combine(Stage, "out.toy")).Password);
        Assert.False(result.Encrypted);
    }

    [Fact]
    public void An_encrypted_input_reopens_with_the_password_it_was_opened_with()
    {
        ToyFile.Write(Input, ToyTable.Sample(), password: "pw");

        EditResult result = Edit("""{"ops": [{"set": "page/1", "props": {"width": 1}}]}""", password: new Secret("pw"));

        Assert.Equal("pw", engine.Opens[^1].Password!.Reveal());
        Assert.Equal("pw", ToyFile.Read(Path.Combine(Stage, "out.toy")).Password);
        Assert.True(result.Encrypted);
    }

    [Fact]
    public void An_unencrypted_input_reopens_without_a_password_even_when_one_was_given()
    {
        EditResult result = Edit("""{"ops": [{"set": "page/1", "props": {"width": 1}}]}""", password: new Secret("pw"));

        Assert.Null(engine.Opens[^1].Password);
        Assert.Null(ToyFile.Read(Path.Combine(Stage, "out.toy")).Password);
        Assert.False(result.Encrypted);
    }

    [Fact]
    public void Outside_things_reach_their_actions_through_the_inputs_and_the_product_s_open()
    {
        string data = Path.Combine(dir, "logo.bin");
        File.WriteAllBytes(data, [1, 2, 3]);
        string source = Path.Combine(dir, "other.toy");
        ToyFile.Write(source, new ToyDoc { Pages = [new Page { Width = 9, Text = "appended" }] });

        EditResult result = Edit($$"""
            {"ops": [
              {"do": "attach", "args": {"data": "{{Json.PathIn(data)}}"} },
              {"do": "append", "args": {"source": "{{Json.PathIn(source)}}"} }
            ]}
            """);

        ToyDoc saved = ToyFile.Read(Path.Combine(Stage, "out.toy")).Doc;
        Assert.Equal(Convert.ToBase64String([1, 2, 3]), Assert.Single(saved.Attachments));
        Assert.Equal("appended", saved.Pages[^1].Text);
        Assert.Equal(3, result.Ops[0].Returned!.GetValue<int>());
        Assert.Contains(engine.Opens, o => o.Path == source);
    }

    [Fact]
    public void An_object_the_save_did_not_keep_fails_the_edit_with_the_operation_and_address()
    {
        CliError error = EditRefused($$"""
            {"ops": [
              {"set": "page/1", "props": {"width": 1} },
              {"add": "shape", "in": "page/3", "args": {"name": "{{ToyFile.Volatile}}"} }
            ]}
            """);

        Assert.Equal(ErrorCode.ENGINE_ERROR, error.Code);
        Assert.Equal(1, error.Details!["index"]!.GetValue<int>());
        Assert.Equal($"page/3/shape/{ToyFile.Volatile}", error.Details["at"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_second_document_opens_with_its_own_password_variable_which_its_action_never_sees(bool encrypted)
    {
        string source = Path.Combine(dir, "other.toy");
        ToyFile.Write(source, new ToyDoc { Pages = [new Page { Width = 9, Text = "appended" }] }, password: encrypted ? "src" : null);
        string variable = encrypted ? """, "sourcePassword": "SRC_PW" """ : "";

        EditResult result = Edit($$"""{"ops": [{"do": "append", "args": {"source": "{{Json.PathIn(source)}}"{{variable}} } }]}""");

        Assert.Equal(encrypted ? "src" : null, engine.Opens.Single(o => o.Path == source).Password?.Reveal());
        Assert.False(Assert.Single(result.Ops).Returned!.GetValue<bool>());
        Assert.Equal("appended", ToyFile.Read(Path.Combine(Stage, "out.toy")).Doc.Pages[^1].Text);
    }

    [Theory]
    [InlineData("""{"set": "page/1", "props": {"width": 1}}""")]
    [InlineData("""{"delete": "page/9"}""")]
    public void Every_lease_is_disposed_whether_the_edit_succeeds_or_fails(string last)
    {
        string source = Path.Combine(dir, "other.toy");
        ToyFile.Write(source, new ToyDoc { Pages = [new Page { Width = 9 }] });

        try
        {
            Edit($$"""{"ops": [{"do": "append", "args": {"source": "{{Json.PathIn(source)}}"} }, {{last}}]}""");
        }
        catch (CliError error) when (error.Code == ErrorCode.ADDRESS_NOT_FOUND)
        {
            // The failing batch: what matters is what it leaves behind.
        }

        Assert.True(engine.Leases.Count >= 2);
        Assert.All(engine.Leases, l => Assert.True(l.Disposed));
    }

    [Fact]
    public void A_second_document_admits_its_path_before_reading_its_password_variable()
    {
        string missing = Path.Combine(dir, "missing.toy");

        CliError error = EditRefused($$"""
            {"ops": [{"do": "append", "args": {"source": "{{Json.PathIn(missing)}}", "sourcePassword": "MISSING_PW"} }]}
            """);

        Assert.Equal(ErrorCode.FILE_NOT_FOUND, error.Code);
        Assert.Equal([Json.PathIn(missing)], inputs.Admitted);
        Assert.Empty(inputs.SecretsRead);
    }

    [Fact]
    public void Edit_disposes_bound_leases_before_reopening_the_saved_file_for_read_back()
    {
        string source = Path.Combine(dir, "other.toy");
        ToyFile.Write(source, new ToyDoc { Pages = [new Page { Width = 9, Text = "appended" }] });

        ToyDoc? sourceDoc = null;
        bool? sourceDisposedAtReadBack = null;
        List<OpenRequest> opens = [];
        DocumentAccess<ToyDoc> inner = engine.Access();
        DocumentAccess<ToyDoc> access = new(
            inner.Table,
            inner.Formats,
            inner.Passwords,
            request =>
            {
                opens.Add(request);
                if (request.Path == Path.Combine(Stage, "out.toy"))
                {
                    sourceDisposedAtReadBack = sourceDoc?.Disposed;
                }

                Lease<ToyDoc> lease = inner.Open(request);
                if (request.Path == source)
                {
                    sourceDoc = lease.Document;
                }

                return lease;
            },
            inner.Create,
            inner.Save);

        Run(TableCommands.Edit(access),
            new() { ["file"] = Input, ["ops"] = Json.Parse($$"""{"ops": [{"do": "append", "args": {"source": "{{Json.PathIn(source)}}"} }]}""") },
            "out.toy");

        Assert.True(sourceDisposedAtReadBack);
        Assert.True(opens.Single(o => o.Path == Input).ForWrite);
        Assert.False(opens.Single(o => o.Path == source).ForWrite);
        Assert.False(opens.Single(o => o.Path == Path.Combine(Stage, "out.toy")).ForWrite);
    }
}
