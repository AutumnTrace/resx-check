namespace ResxCheck.Cli;

internal enum OutputFormat
{
    Text,
    Json,
}

internal enum ColorMode
{
    Auto,
    Always,
    Never,
}

internal sealed record Options(
    string Directory,
    string BaseFileName,
    IReadOnlyList<string> Cultures,
    string? ManifestPath,
    OutputFormat Format,
    string? ReportPath,
    ColorMode Color);

internal abstract record ParseResult
{
    public sealed record Run(Options Options) : ParseResult;

    public sealed record ShowHelp : ParseResult;

    public sealed record ShowVersion : ParseResult;

    public sealed record Invalid(string Message) : ParseResult;
}

internal static class CommandLine
{
    public const string Usage =
        """
        Usage: resx-check <directory> --base <file.resx> --cultures <list> [options]

        Compares each <name>.<culture>.resx in <directory> with the neutral <name>.resx:
        missing locale files, missing, extra and duplicate keys, and, for keys listed in
        resx-check.json, composite format syntax and the set of placeholder indices.

        Options:
          --base <file.resx>        Neutral file name inside <directory> (required)
          --cultures <list>         Comma-separated cultures to check, e.g. ro,ru (required)
          --manifest <file>         Keys that are composite format strings
                                    (default: <directory>/resx-check.json if it exists)
          --format text|json        What to print on stdout (default: text)
          --report <file>           Also write the JSON report to <file>
          --color auto|always|never Colored text output (default: auto; NO_COLOR turns it off)
          -h, --help                Show this help
          --version                 Show the version

        Exit codes: 0 no findings, 1 findings, 2 invalid invocation or unreadable file.
        """;

    public static ParseResult Parse(IReadOnlyList<string> args)
    {
        string? directory = null;
        string? baseName = null;
        string? cultures = null;
        string? manifest = null;
        string? report = null;
        var format = OutputFormat.Text;
        var color = ColorMode.Auto;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg is "-h" or "--help" or "-?")
            {
                return new ParseResult.ShowHelp();
            }

            if (arg == "--version")
            {
                return new ParseResult.ShowVersion();
            }

            if (!arg.StartsWith("--", StringComparison.Ordinal) || arg == "--")
            {
                if (arg == "--")
                {
                    if (++i >= args.Count)
                    {
                        break;
                    }

                    arg = args[i];
                }

                if (directory is not null)
                {
                    return new ParseResult.Invalid($"unexpected argument: {arg} (only one directory can be checked per run)");
                }

                directory = arg;
                continue;
            }

            var name = arg;
            string? value = null;
            var equals = arg.IndexOf('=', StringComparison.Ordinal);
            if (equals > 0)
            {
                name = arg[..equals];
                value = arg[(equals + 1)..];
            }

            if (name is not ("--base" or "--cultures" or "--manifest" or "--format" or "--report" or "--color"))
            {
                return new ParseResult.Invalid($"unknown option: {name}");
            }

            if (value is null)
            {
                if (i + 1 >= args.Count || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    return new ParseResult.Invalid($"{name} needs a value");
                }

                value = args[++i];
            }

            switch (name)
            {
                case "--base":
                    baseName = value;
                    break;
                case "--cultures":
                    cultures = value;
                    break;
                case "--manifest":
                    manifest = value;
                    break;
                case "--report":
                    report = value;
                    break;
                case "--format":
                    if (!TryParseEnum(value, out format))
                    {
                        return new ParseResult.Invalid($"--format must be text or json, not {value}");
                    }

                    break;
                case "--color":
                    if (!TryParseEnum(value, out color))
                    {
                        return new ParseResult.Invalid($"--color must be auto, always or never, not {value}");
                    }

                    break;
            }
        }

        if (directory is null)
        {
            return new ParseResult.Invalid("missing <directory>");
        }

        if (baseName is null)
        {
            return new ParseResult.Invalid("--base is required, for example --base Strings.resx");
        }

        if (cultures is null)
        {
            return new ParseResult.Invalid("--cultures is required, for example --cultures ro,ru");
        }

        var list = cultures.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return new ParseResult.Run(new Options(directory, baseName, list, manifest, format, report, color));
    }

    private static bool TryParseEnum<T>(string value, out T result)
        where T : struct, Enum
    {
        result = default;
        return value.Length > 0 && value.All(char.IsAsciiLetter) && Enum.TryParse(value, ignoreCase: true, out result);
    }
}
