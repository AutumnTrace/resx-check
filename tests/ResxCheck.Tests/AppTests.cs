using System.Text;
using ResxCheck.Cli;
using ResxCheck.Tests.Support;

namespace ResxCheck.Tests;

public class AppTests
{
    private static readonly string[] Headline = ["Resources/", "--base", "Strings.resx", "--cultures", "ro,ru"];

    private static (int Exit, string Stdout, string Stderr) Run(string workingDirectory, string[] args, bool colorByDefault = false)
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var exit = App.Run(args, stdout, stderr, workingDirectory, () => colorByDefault);
        return (exit, stdout.ToString(), stderr.ToString());
    }

    [Fact]
    public void Headline_command_prints_the_golden_text_report_and_exits_1()
    {
        var (exit, stdout, stderr) = Run(Repo.ReceiptApp, Headline);

        Assert.Equal(1, exit);
        Assert.Equal(string.Empty, stderr);
        Golden.AssertMatches("receipt-report.txt", stdout);
    }

    [Fact]
    public void Headline_command_prints_the_golden_json_report()
    {
        var (exit, stdout, _) = Run(Repo.ReceiptApp, [.. Headline, "--format", "json"]);

        Assert.Equal(1, exit);
        Golden.AssertMatches("receipt-report.json", stdout);
    }

    [Fact]
    public void Json_report_is_stable_byte_for_byte()
    {
        using var workspace = new Workspace();
        var reportPath = Path.Combine(workspace.Root, "out", "report.json");

        var first = Run(Repo.ReceiptApp, [.. Headline, "--format", "json"]).Stdout;
        var second = Run(Repo.ReceiptApp, ["Resources", "--cultures=ru,ro", "--base=Strings.resx", "--format=json", "--report", reportPath]).Stdout;
        var written = File.ReadAllBytes(reportPath);

        Assert.Equal(first, second);
        Assert.Equal(Encoding.UTF8.GetBytes(first), written);
        Assert.DoesNotContain("\r", first, StringComparison.Ordinal);
        Assert.DoesNotContain(Repo.Root.Replace('\\', '/'), first, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(0xEF, written[0]);
    }

    [Fact]
    public void Text_output_can_be_combined_with_a_json_report_file()
    {
        using var workspace = new Workspace();
        var reportPath = Path.Combine(workspace.Root, "resx-check.json");

        var (exit, stdout, _) = Run(Repo.ReceiptApp, [.. Headline, "--report", reportPath]);

        Assert.Equal(1, exit);
        Assert.StartsWith("resx-check ", stdout, StringComparison.Ordinal);
        Golden.AssertMatches("receipt-report.json", File.ReadAllText(reportPath));
    }

    [Fact]
    public void Clean_run_exits_0()
    {
        var (exit, stdout, _) = Run(Repo.ReceiptApp, ["Resources", "--base", "Strings.resx", "--cultures", "ru"]);

        Assert.Equal(0, exit);
        Assert.EndsWith("No findings. Exit code 0.\n", stdout, StringComparison.Ordinal);
    }

    [Fact]
    public void Unreadable_file_exits_2_and_still_reports_the_other_findings()
    {
        using var workspace = new Workspace();
        workspace
            .Resx("Strings.resx", ("Title", "Receipt"), ("Total", "Total"))
            .Raw("Strings.ro.resx", "<root>\n  <data name=\"Title\"><value>Chitanță</value>\n</root>\n")
            .Resx("Strings.ru.resx", ("Title", "Чек"));

        var (exit, stdout, stderr) = Run(workspace.Root, ["Resources", "--base", "Strings.resx", "--cultures", "ro,ru"]);

        Assert.Equal(2, exit);
        Assert.Equal(string.Empty, stderr);
        Assert.Contains("malformed-xml  Resources/Strings.ro.resx:3:3", stdout, StringComparison.Ordinal);
        Assert.Contains("missing-key  Total  Resources/Strings.ru.resx", stdout, StringComparison.Ordinal);
        Assert.EndsWith("1 file could not be read; 1 finding in ru. Exit code 2.\n", stdout, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(new[] { "Resources", "--cultures", "ro" }, "--base is required")]
    [InlineData(new[] { "Resources", "--base", "Strings.resx" }, "--cultures is required")]
    [InlineData(new[] { "--base", "Strings.resx", "--cultures", "ro" }, "missing <directory>")]
    [InlineData(new[] { "Resources", "Other", "--base", "Strings.resx", "--cultures", "ro" }, "only one directory")]
    [InlineData(new[] { "Resources", "--base", "Strings.resx", "--cultures", "ro", "--strict" }, "unknown option: --strict")]
    [InlineData(new[] { "Resources", "--base", "--cultures", "ro" }, "--base needs a value")]
    [InlineData(new[] { "Resources", "--base", "Strings.resx", "--cultures", "ro", "--format", "sarif" }, "--format must be text or json")]
    [InlineData(new[] { "Resources", "--base", "Strings.resx", "--cultures", "ro", "--format", "1" }, "--format must be text or json")]
    [InlineData(new[] { "Resources", "--base", "Strings.resx", "--cultures", "ro", "--color", "sometimes" }, "--color must be")]
    [InlineData(new[] { "Missing", "--base", "Strings.resx", "--cultures", "ro" }, "directory not found: Missing")]
    [InlineData(new[] { "Resources", "--base", "Strings.resx", "--cultures", ",," }, "at least one culture")]
    public void Invalid_invocations_exit_2_with_a_message_on_stderr(string[] args, string expected)
    {
        var (exit, stdout, stderr) = Run(Repo.ReceiptApp, args);

        Assert.Equal(2, exit);
        Assert.Equal(string.Empty, stdout);
        Assert.StartsWith("resx-check: ", stderr, StringComparison.Ordinal);
        Assert.Contains(expected, stderr, StringComparison.Ordinal);
        Assert.EndsWith("Run 'resx-check --help' for usage.\n", stderr, StringComparison.Ordinal);
    }

    [Fact]
    public void Help_and_version_exit_0()
    {
        var help = Run(Repo.ReceiptApp, ["--help"]);
        var version = Run(Repo.ReceiptApp, ["--version"]);

        Assert.Equal(0, help.Exit);
        Assert.StartsWith("Usage: resx-check <directory>", help.Stdout, StringComparison.Ordinal);
        Assert.Contains("Exit codes: 0 no findings, 1 findings, 2 invalid invocation", help.Stdout, StringComparison.Ordinal);
        Assert.Equal((0, $"resx-check {ToolInfo.Version}\n"), (version.Exit, version.Stdout));
    }

    [Theory]
    [InlineData(new string[0], false, false)]
    [InlineData(new string[0], true, true)]
    [InlineData(new[] { "--color", "always" }, false, true)]
    [InlineData(new[] { "--color", "never" }, true, false)]
    [InlineData(new[] { "--format", "json" }, true, false)]
    public void Colors_follow_the_option_and_the_terminal(string[] extra, bool terminalColor, bool expectEscapes)
    {
        var (_, stdout, _) = Run(Repo.ReceiptApp, [.. Headline, .. extra], terminalColor);

        Assert.Equal(expectEscapes, stdout.Contains('\u001b'));
    }

    [Fact]
    public void Versions_in_the_repository_agree()
    {
        var props = File.ReadAllText(Path.Combine(Repo.Root, "Directory.Build.props"));
        var toolManifest = File.ReadAllText(Path.Combine(Repo.ReceiptApp, ".config", "dotnet-tools.json"));

        Assert.Contains($"<Version>{ToolInfo.Version}</Version>", props, StringComparison.Ordinal);
        Assert.Contains($"\"version\": \"{ToolInfo.Version}\"", toolManifest, StringComparison.Ordinal);
        Assert.Contains($"\"version\": \"{ToolInfo.Version}\"", Golden.Read("receipt-report.json"), StringComparison.Ordinal);
        Assert.StartsWith($"resx-check {ToolInfo.Version}\n", Golden.Read("receipt-report.txt"), StringComparison.Ordinal);
    }
}
