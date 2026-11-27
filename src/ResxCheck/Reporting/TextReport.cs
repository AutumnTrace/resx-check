using System.Text;

namespace ResxCheck.Reporting;

/// <summary>The terminal report: one section for the neutral file, one per culture, one summary line.</summary>
internal sealed class TextReport
{
    private const int Width = 100;
    private const string Indent = "         ";

    private readonly StringBuilder output = new();
    private readonly bool color;

    private TextReport(bool color) => this.color = color;

    public static string Render(CheckResult result, bool color)
    {
        var report = new TextReport(color);
        report.Write(result);
        return report.output.ToString();
    }

    private void Write(CheckResult result)
    {
        Line($"{Bold("resx-check")} {ToolInfo.Version}");

        var neutralDiagnostics = result.Diagnostics.Where(d => d.Culture is null).ToList();
        var neutral = result.Neutral;
        var detail = neutral.Status == FileStatus.Unreadable
            ? Red("not readable")
            : $"{Plural(neutral.StringEntries, "string")}{Skipped(neutral)}, {FormattedSummary(result)}";
        Line($"{Pad("neutral")}{Dim(neutral.File)}  {detail}");
        foreach (var diagnostic in neutralDiagnostics)
        {
            WriteDiagnostic(diagnostic);
        }

        foreach (var culture in result.Cultures)
        {
            Line();
            var diagnostics = result.Diagnostics.Where(d => d.Culture == culture.Culture).ToList();
            var findings = diagnostics.Count(d => !d.IsInputError);
            var status = culture.Status switch
            {
                FileStatus.Missing => Red("missing"),
                FileStatus.Unreadable => Red("not readable"),
                FileStatus.NotCompared when findings == 0 => Yellow("not compared") + ": the neutral file could not be read",
                FileStatus.NotCompared => Red(Plural(findings, "finding")) + "; " + Yellow("not compared") + ": the neutral file could not be read",
                _ when findings > 0 => Red(Plural(findings, "finding")),
                _ => Green("pass") + $"  {Plural(culture.StringEntries, "string")}{Skipped(culture)}{Compared(culture)}",
            };
            Line($"{Pad(culture.Culture!)}{Dim(culture.File)}  {status}");
            foreach (var diagnostic in diagnostics)
            {
                WriteDiagnostic(diagnostic);
            }
        }

        Line();
        Line(Summary(result));
    }

    private void WriteDiagnostic(Diagnostic diagnostic)
    {
        var key = diagnostic.Key is null ? string.Empty : $"{Bold(diagnostic.Key)}  ";
        Line($"  {Red("error")}  {diagnostic.Rule}  {key}{Dim(diagnostic.Location.ToString())}");
        foreach (var line in Wrap(diagnostic.Message, Width - Indent.Length))
        {
            Line(Indent + line);
        }

        var e = diagnostic.Evidence;
        var label = diagnostic.Culture ?? "neutral";
        if (e.NeutralIndices is not null && e.Indices is not null)
        {
            var neutralText = Quote(e.NeutralText!);
            var text = Quote(e.Text!);
            var width = Math.Max(neutralText.Length, text.Length);
            var labelWidth = Math.Max("neutral".Length, label.Length) + 2;
            Line($"{Indent}{"neutral".PadRight(labelWidth)}{neutralText.PadRight(width)}  uses {Indices(e.NeutralIndices)}");
            Line($"{Indent}{label.PadRight(labelWidth)}{text.PadRight(width)}  uses {Indices(e.Indices)}");
        }
        else
        {
            if (e.NeutralText is not null && diagnostic.Culture is not null)
            {
                Line($"{Indent}neutral  {Quote(e.NeutralText)}{(e.NeutralLocation is null ? string.Empty : "  " + Dim(e.NeutralLocation.ToString()))}");
            }

            if (e.Text is not null)
            {
                Line($"{Indent}{label}  {Quote(e.Text)}");
            }
            else if (e.NeutralText is not null && diagnostic.Culture is null)
            {
                Line($"{Indent}neutral  {Quote(e.NeutralText)}");
            }
        }

        if (e.FirstDefinition is not null)
        {
            Line($"{Indent}first definition  {Dim(e.FirstDefinition.ToString())}");
        }

        if (e.ParserMessage is not null)
        {
            foreach (var line in Wrap("parser: " + e.ParserMessage, Width - Indent.Length))
            {
                Line(Indent + line);
            }
        }

        if (e.Note is not null)
        {
            foreach (var line in Wrap("note: " + e.Note, Width - Indent.Length))
            {
                Line(Indent + line);
            }
        }
    }

    private string Summary(CheckResult result)
    {
        var exit = $"Exit code {result.ExitCode}.";
        if (result.ExitCode == 0)
        {
            return $"{Green("No findings.")} {exit}";
        }

        var parts = new List<string>();
        if (result.InputErrors > 0)
        {
            parts.Add(Red($"{Plural(result.InputErrors, "file")} could not be read"));
        }

        if (result.Findings > 0)
        {
            var where = result.Diagnostics
                .Where(d => !d.IsInputError)
                .Select(d => d.Culture ?? "neutral")
                .Distinct()
                .ToList();
            parts.Add(Red($"{Plural(result.Findings, "finding")} in {string.Join(", ", where)}"));
        }

        return $"{string.Join("; ", parts)}. {exit}";
    }

    private static string FormattedSummary(CheckResult result) => result.Manifest switch
    {
        null => $"no {Manifest.DefaultFileName}, so no placeholder checks",
        { FormattedKeys.Count: 0 } m => $"0 formatted ({m.File} lists none for this file)",
        var m => $"{m.FormattedKeys.Count} formatted ({m.File})",
    };

    private static string Compared(FileResult file) =>
        file.FormattedCompared == 0 ? string.Empty : $"; placeholders match in {Plural(file.FormattedCompared, "formatted key")}";

    private static string Skipped(FileResult file) =>
        file.SkippedEntries == 0 ? string.Empty : $" ({file.SkippedEntries} non-string skipped)";

    private static string Pad(string label) => label.PadRight(9);

    private static string Quote(string text) => $"\"{text.ReplaceLineEndings("\\n")}\"";

    private static string Indices(IReadOnlyList<int> indices) =>
        indices.Count == 0 ? "none" : string.Join(" ", indices.Select(i => $"{{{i}}}"));

    private static string Plural(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    private static IEnumerable<string> Wrap(string text, int width)
    {
        var line = new StringBuilder();
        foreach (var word in text.Split(' '))
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > width)
            {
                yield return line.ToString();
                line.Clear();
            }

            if (line.Length > 0)
            {
                line.Append(' ');
            }

            line.Append(word);
        }

        if (line.Length > 0)
        {
            yield return line.ToString();
        }
    }

    private void Line(string text = "") => output.Append(text).Append('\n');

    private string Bold(string text) => Paint("1", text);

    private string Dim(string text) => Paint("2", text);

    private string Red(string text) => Paint("1;31", text);

    private string Green(string text) => Paint("1;32", text);

    private string Yellow(string text) => Paint("33", text);

    private string Paint(string code, string text) => color ? $"\u001b[{code}m{text}\u001b[0m" : text;
}
