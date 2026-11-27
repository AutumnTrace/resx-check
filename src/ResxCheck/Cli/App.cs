using System.Text;
using ResxCheck.Reporting;

namespace ResxCheck.Cli;

/// <summary>The whole command: parse, check, print, exit code. Console-free so tests can call it.</summary>
internal static class App
{
    public static int Run(IReadOnlyList<string> args, TextWriter stdout, TextWriter stderr, string workingDirectory, Func<bool> colorByDefault)
    {
        switch (CommandLine.Parse(args))
        {
            case ParseResult.ShowHelp:
                stdout.Write(CommandLine.Usage.ReplaceLineEndings("\n") + "\n");
                return 0;
            case ParseResult.ShowVersion:
                stdout.Write($"resx-check {ToolInfo.Version}\n");
                return 0;
            case ParseResult.Invalid invalid:
                return Fail(stderr, invalid.Message);
            case ParseResult.Run run:
                return Check(run.Options, stdout, stderr, workingDirectory, colorByDefault);
            default:
                throw new InvalidOperationException();
        }
    }

    private static int Check(Options options, TextWriter stdout, TextWriter stderr, string workingDirectory, Func<bool> colorByDefault)
    {
        CheckResult result;
        try
        {
            result = Checker.Run(new CheckRequest(
                options.Directory, options.BaseFileName, options.Cultures, options.ManifestPath, workingDirectory));
        }
        catch (InvocationException ex)
        {
            return Fail(stderr, ex.Message);
        }

        var json = JsonReport.Render(result);
        if (options.ReportPath is not null)
        {
            var reportPath = Path.GetFullPath(options.ReportPath, workingDirectory);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
                File.WriteAllText(reportPath, json, new UTF8Encoding(false));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                stderr.Write($"resx-check: could not write the report to {options.ReportPath}: {ex.Message}\n");
                return 2;
            }
        }

        if (options.Format == OutputFormat.Json)
        {
            stdout.Write(json);
        }
        else
        {
            var color = options.Color switch
            {
                ColorMode.Always => true,
                ColorMode.Never => false,
                _ => colorByDefault(),
            };
            if (options.Color == ColorMode.Always)
            {
                Terminal.EnableWindowsColor(); // best effort; the escape codes are written either way
            }
            stdout.Write(TextReport.Render(result, color));
        }

        return result.ExitCode;
    }

    private static int Fail(TextWriter stderr, string message)
    {
        stderr.Write($"resx-check: {message}\nRun 'resx-check --help' for usage.\n");
        return 2;
    }
}
