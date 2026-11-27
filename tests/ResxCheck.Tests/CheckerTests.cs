using System.Globalization;
using ResxCheck.Resx;
using ResxCheck.Tests.Support;

namespace ResxCheck.Tests;

public class CheckerTests
{
    private static CheckResult CheckReceiptExample() =>
        Checker.Run(new CheckRequest("Resources/", "Strings.resx", ["ro", "ru"], null, Repo.ReceiptApp));

    [Fact]
    public void Receipt_example_reports_exactly_one_missing_index_for_Romanian()
    {
        var result = CheckReceiptExample();

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(Rules.MissingIndex, diagnostic.Rule);
        Assert.Equal("ro", diagnostic.Culture);
        Assert.Equal("Receipt", diagnostic.Key);
        Assert.Equal(new SourceLocation("Resources/Strings.ro.resx", 19, 5), diagnostic.Location);
        Assert.Equal(0, diagnostic.Evidence.Index);
        Assert.Equal("Paid {0:C2} to {1}.", diagnostic.Evidence.NeutralText);
        Assert.Equal([0, 1], diagnostic.Evidence.NeutralIndices);
        Assert.Equal("Ați plătit către {1}.", diagnostic.Evidence.Text);
        Assert.Equal([1], diagnostic.Evidence.Indices);
        Assert.Equal(new SourceLocation("Resources/Strings.resx", 19, 5), diagnostic.Evidence.NeutralLocation);
        Assert.Equal(1, result.ExitCode);
    }

    [Fact]
    public void Receipt_example_accepts_the_reordered_Russian_text_and_the_plain_text_braces()
    {
        var result = CheckReceiptExample();

        Assert.Equal(0, result.FindingsFor("ru"));
        Assert.All(result.Cultures, c => Assert.Equal(FileStatus.Checked, c.Status));
        Assert.Equal(["Receipt"], result.Manifest!.FormattedKeys);
        Assert.Equal(3, result.Neutral.StringEntries);
    }

    [Fact]
    public void Receipt_example_bug_is_silent_at_runtime()
    {
        // The reason for the check: the Romanian text formats without an exception and simply loses the amount.
        var ro = Value("Strings.ro.resx", "Receipt");
        var ru = Value("Strings.ru.resx", "Receipt");

        var roOutput = string.Format(CultureInfo.GetCultureInfo("ro-RO"), ro, 42.5m, "Corner Bakery");
        var ruOutput = string.Format(CultureInfo.GetCultureInfo("ru-RU"), ru, 42.5m, "Corner Bakery");

        Assert.Equal("Ați plătit către Corner Bakery.", roOutput);
        Assert.Contains("42,50", ruOutput, StringComparison.Ordinal);
        Assert.StartsWith("Получатель Corner Bakery: оплачено", ruOutput, StringComparison.Ordinal);

        static string Value(string file, string key) =>
            ResxReader.Read(Path.Combine(Repo.ReceiptApp, "Resources", file)).Document!.Entries.Single(e => e.Name == key).Value;
    }

    [Fact]
    public void Escaped_braces_are_literal_text_not_placeholders()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Hint", "Write {{0}} to show {0}."))
            .Resx("Strings.ro.resx", ("Hint", "Scrieți {{0}} ca să apară {0}."))
            .Resx("Strings.ru.resx", ("Hint", "Напишите {{0}}, чтобы показать значение."))
            .Manifest("Hint");

        var result = workspace.Check("ro", "ru");

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal((Rules.MissingIndex, "ru", 0), (diagnostic.Rule, diagnostic.Culture, diagnostic.Evidence.Index));
        Assert.Equal<int>([], diagnostic.Evidence.Indices!);
    }

    [Fact]
    public void Repeated_and_reordered_placeholders_are_valid()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Transfer", "{0} sent {1} to {2}."))
            .Resx("Strings.ro.resx", ("Transfer", "{2} a primit {1} de la {0} ({0})."))
            .Resx("Strings.ru.resx", ("Transfer", "{2}, {2}: {1}"))
            .Manifest("Transfer");

        var result = workspace.Check("ro", "ru");

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal((Rules.MissingIndex, "ru", 0), (diagnostic.Rule, diagnostic.Culture, diagnostic.Evidence.Index));
        Assert.Equal([1, 2], diagnostic.Evidence.Indices);
    }

    [Fact]
    public void Alignment_and_format_specifiers_are_accepted_and_not_compared()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Row", "{0,8:N2}|{1,-10}|{2:yyyy-MM-dd}"))
            .Resx("Strings.ro.resx", ("Row", "{2:dd.MM.yyyy}|{1,-12}|{0,10:N3}"))
            .Resx("Strings.ru.resx", ("Row", "{0}|{1}|{2}"))
            .Manifest("Row");

        var result = workspace.Check("ro", "ru");

        Assert.Empty(result.Diagnostics);
        Assert.Equal(0, result.ExitCode);
    }

    [Fact]
    public void Malformed_format_reports_the_runtime_parser_message()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Row", "{0,8:N2} of {1}"))
            .Resx("Strings.ro.resx", ("Row", "{0,8:N2 din {1}"))
            .Manifest("Row");

        var result = workspace.Check("ro");

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(Rules.MalformedFormat, diagnostic.Rule);
        Assert.Equal("{0,8:N2 din {1}", diagnostic.Evidence.Text);
        Assert.False(string.IsNullOrWhiteSpace(diagnostic.Evidence.ParserMessage));
        Assert.Equal(1, result.ExitCode);
    }

    [Fact]
    public void Plain_text_with_braces_passes_unless_declared_as_formatted()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("TemplateHint", "Type {name} where the name goes."), ("Receipt", "Paid {0:C2} to {1}."))
            .Resx("Strings.ro.resx", ("TemplateHint", "Scrieți {name} unde apare numele."), ("Receipt", "Ați plătit {0:C2} către {1}."))
            .Manifest("Receipt");

        Assert.Empty(workspace.Check("ro").Diagnostics);

        workspace.Manifest("Receipt", "TemplateHint");
        var diagnostic = Assert.Single(workspace.Check("ro").Diagnostics);
        Assert.Equal((Rules.MalformedFormat, null, "TemplateHint"), (diagnostic.Rule, diagnostic.Culture, diagnostic.Key));
    }

    [Fact]
    public void Without_a_manifest_no_placeholder_checks_run()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Receipt", "Paid {0:C2} to {1}."))
            .Resx("Strings.ro.resx", ("Receipt", "Ați plătit către {1}."));

        var result = workspace.Check("ro");

        Assert.Empty(result.Diagnostics);
        Assert.Null(result.Manifest);
    }

    [Fact]
    public void Duplicate_keys_point_at_the_ignored_definition()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Title", "Receipt"), ("Total", "Total"))
            .Resx("Strings.ro.resx", ("Title", "Chitanță"), ("Total", "Total"), ("Title", "Bon"), ("TOTAL", "TOTAL"));

        var result = workspace.Check("ro");

        Assert.Equal(2, result.Diagnostics.Count);
        Assert.All(result.Diagnostics, d => Assert.Equal(Rules.DuplicateKey, d.Rule));
        var exact = result.Diagnostics[0];
        Assert.Equal("Title", exact.Key);
        Assert.Equal(new SourceLocation("Resources/Strings.ro.resx", 3, 3), exact.Evidence.FirstDefinition);
        Assert.Equal(9, exact.Location.Line);
        Assert.Null(exact.Evidence.Note);
        var byCase = result.Diagnostics[1];
        Assert.Equal("TOTAL", byCase.Key);
        Assert.Contains("only by case", byCase.Evidence.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void Duplicate_keys_in_the_neutral_file_are_reported_without_a_culture()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Title", "Receipt"), ("Title", "Bill"))
            .Resx("Strings.ro.resx", ("Title", "Chitanță"));

        var diagnostic = Assert.Single(workspace.Check("ro").Diagnostics);

        Assert.Equal((Rules.DuplicateKey, null), (diagnostic.Rule, diagnostic.Culture));
    }

    [Fact]
    public void Missing_locale_file_is_a_finding_and_other_cultures_are_still_checked()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Title", "Receipt"))
            .Resx("Strings.ru.resx", ("Title", "Чек"), ("Old", "Старое"));

        var result = workspace.Check("ro", "ru");

        Assert.Equal(1, result.ExitCode);
        Assert.Collection(
            result.Diagnostics,
            d => Assert.Equal((Rules.MissingLocaleFile, "ro", "Resources/Strings.ro.resx"), (d.Rule, d.Culture, d.Location.File)),
            d => Assert.Equal((Rules.ExtraKey, "ru", "Old"), (d.Rule, d.Culture, d.Key)));
        Assert.Equal(FileStatus.Missing, result.Cultures.Single(c => c.Culture == "ro").Status);
    }

    [Fact]
    public void Missing_and_extra_keys_compare_names_exactly()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Title", "Receipt"), ("Receipt", "Paid {0:C2} to {1}."))
            .Resx("Strings.ro.resx", ("Title", "Chitanță"), ("receipt", "Ați plătit {0:C2} către {1}."));

        var result = workspace.Check("ro");

        Assert.Collection(
            result.Diagnostics,
            d =>
            {
                Assert.Equal((Rules.MissingKey, "Receipt", null), (d.Rule, d.Key, d.Location.Line));
                Assert.Equal("Paid {0:C2} to {1}.", d.Evidence.NeutralText);
            },
            d =>
            {
                Assert.Equal((Rules.ExtraKey, "receipt"), (d.Rule, d.Key));
                Assert.Contains("'Receipt'", d.Evidence.Note, StringComparison.Ordinal);
            });
    }

    [Fact]
    public void Extra_index_explains_the_runtime_consequence()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Short", "Hello {0}."), ("Gap", "{0} and {2}"))
            .Resx("Strings.ro.resx", ("Short", "Bună {0}, {1}."), ("Gap", "{0}, {1} și {2}"))
            .Manifest("Short", "Gap");

        var result = workspace.Check("ro");

        Assert.All(result.Diagnostics, d => Assert.Equal((Rules.ExtraIndex, 1), (d.Rule, d.Evidence.Index)));
        Assert.Contains("FormatException", result.Diagnostics.Single(d => d.Key == "Short").Message, StringComparison.Ordinal);
        Assert.Contains("leaves out", result.Diagnostics.Single(d => d.Key == "Gap").Message, StringComparison.Ordinal);
        Assert.Throws<FormatException>(() => string.Format("Bună {0}, {1}.", "Ana"));
    }

    [Fact]
    public void Typed_resources_and_file_references_are_skipped()
    {
        using var workspace = new Workspace();
        workspace.Raw("Strings.resx", Workspace.Document([
            Workspace.Data("Title", "Receipt"),
            """  <data name="Logo" type="System.Resources.ResXFileRef, System.Windows.Forms"><value>logo.png;System.Byte[], mscorlib</value></data>""",
            """  <data name="Pixel" type="System.Byte[], mscorlib" mimetype="application/x-microsoft.net.object.bytearray.base64"><value>AAAA</value></data>""",
        ]));
        workspace.Resx("Strings.ro.resx", ("Title", "Chitanță"));
        workspace.Manifest("Logo");

        var result = workspace.Check("ro");

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal((Rules.ManifestUnknownKey, "Logo"), (diagnostic.Rule, diagnostic.Key));
        Assert.Contains("not a string entry", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal((1, 2), (result.Neutral.StringEntries, result.Neutral.SkippedEntries));
    }

    [Fact]
    public void Malformed_xml_keeps_the_findings_from_readable_files()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Title", "Receipt"), ("Total", "Total"))
            .Raw("Strings.ro.resx", "<?xml version=\"1.0\"?>\n<root>\n  <data name=\"Title\">\n    <value>Chitanță</value>\n  </data\n</root>\n")
            .Resx("Strings.ru.resx", ("Title", "Чек"));

        var result = workspace.Check("ro", "ru");

        Assert.Equal(2, result.ExitCode);
        Assert.Collection(
            result.Diagnostics,
            d =>
            {
                Assert.Equal((Rules.MalformedXml, "ro"), (d.Rule, d.Culture));
                Assert.Equal(6, d.Location.Line);
                Assert.NotNull(d.Location.Column);
                Assert.False(string.IsNullOrWhiteSpace(d.Evidence.ParserMessage));
            },
            d => Assert.Equal((Rules.MissingKey, "ru", "Total"), (d.Rule, d.Culture, d.Key)));
        Assert.Equal((1, 1), (result.Findings, result.InputErrors));
        Assert.Equal(FileStatus.Unreadable, result.Cultures.Single(c => c.Culture == "ro").Status);
    }

    [Fact]
    public void Malformed_neutral_file_still_checks_culture_files_for_duplicates()
    {
        using var workspace = new Workspace();
        workspace
            .Raw("Strings.resx", "<root><data name=\"Title\"><value>Receipt</value></data>")
            .Resx("Strings.ro.resx", ("Title", "Chitanță"), ("Title", "Bon"));

        var result = workspace.Check("ro");

        Assert.Equal(2, result.ExitCode);
        Assert.Equal([Rules.MalformedXml, Rules.DuplicateKey], result.Diagnostics.Select(d => d.Rule));
        Assert.Equal(FileStatus.NotCompared, result.Cultures.Single().Status);
    }

    [Fact]
    public void Manifest_keys_must_exist_in_the_neutral_file()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Receipt", "Paid {0:C2} to {1}."))
            .Resx("Strings.ro.resx", ("Receipt", "Ați plătit {0:C2} către {1}."))
            .Manifest("Receipt", "Reciept");

        var diagnostic = Assert.Single(workspace.Check("ro").Diagnostics);

        Assert.Equal((Rules.ManifestUnknownKey, "Reciept", "Resources/resx-check.json"), (diagnostic.Rule, diagnostic.Key, diagnostic.Location.File));
    }

    [Theory]
    [InlineData("{ \"formatted\": { \"Strings.resx\": [\"Receipt\"] ", "not valid JSON")]
    [InlineData("{ \"formated\": {} }", "unknown property \"formated\"")]
    [InlineData("{ \"formatted\": [\"Receipt\"] }", "must map a .resx file name")]
    [InlineData("{ \"formatted\": { \"Strings.resx\": \"Receipt\" } }", "must be an array of keys")]
    [InlineData("{ \"formatted\": { \"Strings.resx\": [1] } }", "only non-empty strings")]
    public void Invalid_manifest_stops_the_check(string manifest, string expected)
    {
        using var workspace = new Workspace();
        workspace.Resx("Strings.resx", ("Receipt", "x")).Resx("Strings.ro.resx", ("Receipt", "x")).Raw("resx-check.json", manifest);

        var error = Assert.Throws<InvocationException>(() => workspace.Check("ro"));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
        Assert.StartsWith("Resources/resx-check.json", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Manifest_may_be_given_explicitly_and_may_contain_comments()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Receipt", "Paid {0:C2} to {1}."))
            .Resx("Strings.ro.resx", ("Receipt", "Ați plătit către {1}."));
        File.WriteAllText(Path.Combine(workspace.Root, "formats.json"), "{\n  // keys passed to string.Format\n  \"formatted\": { \"Strings.resx\": [\"Receipt\",] },\n}\n");

        var result = Checker.Run(new CheckRequest("Resources", "Strings.resx", ["ro"], "formats.json", workspace.Root));

        Assert.Equal("formats.json", result.Manifest!.File);
        Assert.Equal(Rules.MissingIndex, Assert.Single(result.Diagnostics).Rule);
    }

    [Theory]
    [InlineData("Missing", "Strings.resx", new[] { "ro" }, "directory not found")]
    [InlineData("Resources", "Other.resx", new[] { "ro" }, "neutral file not found: Resources/Other.resx")]
    [InlineData("Resources", "sub/Strings.resx", new[] { "ro" }, "not a path")]
    [InlineData("Resources", "Strings.txt", new[] { "ro" }, "must name a .resx file")]
    [InlineData("Resources", "Strings.resx", new string[0], "at least one culture")]
    [InlineData("Resources", "Strings.resx", new[] { "ro", "RO" }, "culture listed twice")]
    [InlineData("Resources", "Strings.resx", new[] { "ro_RO" }, "not a culture name")]
    [InlineData("Resources", "Strings.resx", new[] { "" }, "not a culture name")]
    public void Unusable_requests_are_invocation_errors(string directory, string baseName, string[] cultures, string expected)
    {
        using var workspace = new Workspace();
        workspace.Resx("Strings.resx", ("Title", "Receipt"));

        var error = Assert.Throws<InvocationException>(() =>
            Checker.Run(new CheckRequest(directory, baseName, cultures, null, workspace.Root)));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Results_do_not_depend_on_the_order_cultures_are_given()
    {
        var forward = Checker.Run(new CheckRequest("Resources", "Strings.resx", ["ro", "ru"], null, Repo.ReceiptApp));
        var backward = Checker.Run(new CheckRequest("Resources", "Strings.resx", ["ru", "ro"], null, Repo.ReceiptApp));

        Assert.Equal(forward.Cultures.Select(c => c.Culture), backward.Cultures.Select(c => c.Culture));
        Assert.Equal(forward.Diagnostics.Select(d => d.ToString()), backward.Diagnostics.Select(d => d.ToString()));
    }
}
