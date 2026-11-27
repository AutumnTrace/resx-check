using System.Text.RegularExpressions;
using ResxCheck.Formats;
using ResxCheck.Resx;

namespace ResxCheck;

/// <param name="Directory">Folder that holds the neutral file and its culture files.</param>
/// <param name="BaseFileName">File name of the neutral .resx inside <paramref name="Directory"/>.</param>
/// <param name="ManifestPath">Explicit manifest; when null, resx-check.json in <paramref name="Directory"/> is used if present.</param>
/// <param name="WorkingDirectory">Relative paths are resolved, and displayed, against this folder.</param>
internal sealed record CheckRequest(
    string Directory,
    string BaseFileName,
    IReadOnlyList<string> Cultures,
    string? ManifestPath,
    string WorkingDirectory);

internal enum FileStatus
{
    /// <summary>Read and compared with the neutral file.</summary>
    Checked,

    /// <summary>The culture file does not exist.</summary>
    Missing,

    /// <summary>The file exists but could not be read as .resx.</summary>
    Unreadable,

    /// <summary>Read, but the neutral file was unreadable, so only duplicate keys were checked.</summary>
    NotCompared,
}

/// <param name="FormattedCompared">Formatted keys whose placeholders were compared with the neutral text.</param>
internal sealed record FileResult(string? Culture, string File, FileStatus Status, int StringEntries, int SkippedEntries, int FormattedCompared = 0);

internal sealed record ManifestResult(string File, IReadOnlyList<string> FormattedKeys);

internal sealed record CheckResult(
    FileResult Neutral,
    IReadOnlyList<FileResult> Cultures,
    ManifestResult? Manifest,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public int Findings => Diagnostics.Count(d => !d.IsInputError);

    public int InputErrors => Diagnostics.Count(d => d.IsInputError);

    /// <summary>0: no findings. 1: findings. 2: a file could not be read (takes precedence).</summary>
    public int ExitCode => InputErrors > 0 ? 2 : Findings > 0 ? 1 : 0;

    public int FindingsFor(string? culture) =>
        Diagnostics.Count(d => d.Culture == culture && !d.IsInputError);
}

internal static partial class Checker
{
    [GeneratedRegex("^[A-Za-z]{2,8}(-[A-Za-z0-9]{1,8})*$")]
    private static partial Regex CultureName();

    /// <exception cref="InvocationException">The request cannot be checked at all.</exception>
    public static CheckResult Run(CheckRequest request)
    {
        var directory = Path.GetFullPath(request.Directory, request.WorkingDirectory);
        if (!System.IO.Directory.Exists(directory))
        {
            throw new InvocationException($"directory not found: {request.Directory}");
        }

        var baseName = request.BaseFileName;
        if (baseName.Length == 0 || baseName.IndexOfAny(['/', '\\']) >= 0)
        {
            throw new InvocationException($"--base takes a file name inside {request.Directory}, not a path: {baseName}");
        }

        if (!baseName.EndsWith(".resx", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvocationException($"--base must name a .resx file: {baseName}");
        }

        var basePath = Path.Combine(directory, baseName);
        if (!File.Exists(basePath))
        {
            throw new InvocationException($"neutral file not found: {Display(basePath, request.WorkingDirectory)}");
        }

        var cultures = ValidateCultures(request.Cultures);
        var manifest = LoadManifest(request, directory);

        var context = new Context(request.WorkingDirectory, basePath, baseName);
        return context.Run(cultures, manifest);
    }

    internal static string Display(string fullPath, string workingDirectory) =>
        Path.GetRelativePath(workingDirectory, fullPath).Replace('\\', '/');

    private static List<string> ValidateCultures(IReadOnlyList<string> cultures)
    {
        if (cultures.Count == 0)
        {
            throw new InvocationException("--cultures needs at least one culture, for example --cultures ro,ru");
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var culture in cultures)
        {
            if (!CultureName().IsMatch(culture))
            {
                throw new InvocationException($"not a culture name: \"{culture}\" (expected something like ro or pt-BR)");
            }

            if (!seen.Add(culture))
            {
                throw new InvocationException($"culture listed twice: {culture}");
            }
        }

        return [.. cultures.Order(StringComparer.Ordinal)];
    }

    private static (Manifest Manifest, string Display)? LoadManifest(CheckRequest request, string directory)
    {
        string path;
        if (request.ManifestPath is not null)
        {
            path = Path.GetFullPath(request.ManifestPath, request.WorkingDirectory);
            if (!File.Exists(path))
            {
                throw new InvocationException($"manifest not found: {request.ManifestPath}");
            }
        }
        else
        {
            path = Path.Combine(directory, Manifest.DefaultFileName);
            if (!File.Exists(path))
            {
                return null;
            }
        }

        var display = Display(path, request.WorkingDirectory);
        return (Manifest.Load(path, display), display);
    }

    private sealed class Context(string workingDirectory, string basePath, string baseName)
    {
        private readonly List<Diagnostic> diagnostics = [];
        private readonly string baseDisplay = Display(basePath, workingDirectory);

        public CheckResult Run(IReadOnlyList<string> cultures, (Manifest Manifest, string Display)? manifest)
        {
            var neutralRead = ResxReader.Read(basePath);
            FileResult neutral;
            Contract? contract = null;
            ManifestResult? manifestResult = null;
            var declared = manifest?.Manifest.FormattedKeysFor(baseName) ?? [];

            if (neutralRead.Document is { } neutralDocument)
            {
                ReportDuplicates(neutralDocument, culture: null, baseDisplay);
                contract = BuildContract(neutralDocument, declared, manifest?.Display);
                neutral = new FileResult(null, baseDisplay, FileStatus.Checked, contract.Strings.Count, Skipped(neutralDocument));
            }
            else
            {
                ReportReadError(neutralRead.Error!, culture: null, baseDisplay);
                neutral = new FileResult(null, baseDisplay, FileStatus.Unreadable, 0, 0);
            }

            if (manifest is { } m)
            {
                manifestResult = new ManifestResult(m.Display, [.. declared.Order(StringComparer.Ordinal)]);
            }

            var results = new List<FileResult>();
            foreach (var culture in cultures)
            {
                results.Add(CheckCulture(culture, contract));
            }

            var ordered = diagnostics
                .OrderBy(d => d.Culture is null ? 0 : 1)
                .ThenBy(d => d.Culture, StringComparer.Ordinal)
                .ThenBy(d => d.Location.File, StringComparer.Ordinal)
                .ThenBy(d => d.Location.Line ?? 0)
                .ThenBy(d => d.Location.Column ?? 0)
                .ThenBy(d => d.Key, StringComparer.Ordinal)
                .ThenBy(d => d.Rule, StringComparer.Ordinal)
                .ThenBy(d => d.Evidence.Index ?? -1)
                .ToList();

            return new CheckResult(neutral, results, manifestResult, ordered);
        }

        private FileResult CheckCulture(string culture, Contract? contract)
        {
            var stem = Path.GetFileNameWithoutExtension(baseName);
            var path = Path.Combine(Path.GetDirectoryName(basePath)!, $"{stem}.{culture}.resx");
            var display = Display(path, workingDirectory);
            var fileName = Path.GetFileName(path);

            if (!File.Exists(path))
            {
                Add(Rules.MissingLocaleFile, culture, new SourceLocation(display), key: null,
                    $"{fileName} does not exist, so every {culture} lookup falls back to the neutral text. Add the file or drop {culture} from --cultures.",
                    Evidence.None);
                return new FileResult(culture, display, FileStatus.Missing, 0, 0);
            }

            var read = ResxReader.Read(path);
            if (read.Document is not { } document)
            {
                ReportReadError(read.Error!, culture, display);
                return new FileResult(culture, display, FileStatus.Unreadable, 0, 0);
            }

            ReportDuplicates(document, culture, display);
            var strings = FirstStrings(document);

            if (contract is null)
            {
                return new FileResult(culture, display, FileStatus.NotCompared, strings.Count, Skipped(document));
            }

            foreach (var (key, neutralEntry) in contract.Strings)
            {
                if (strings.ContainsKey(key))
                {
                    continue;
                }

                var nonString = document.Entries.FirstOrDefault(e => e.Name == key && e.Kind != EntryKind.String);
                Add(Rules.MissingKey, culture, new SourceLocation(display), key,
                    $"'{key}' is in {baseName} but not in {fileName}, so the {culture} UI shows the neutral text for it. Add a translated entry.",
                    new Evidence
                    {
                        NeutralText = neutralEntry.Value,
                        NeutralLocation = new SourceLocation(baseDisplay, neutralEntry.Line, neutralEntry.Column),
                        Note = nonString is null ? null : $"{fileName} has '{key}' only as a non-string entry (type {nonString.TypeName ?? "unknown"}).",
                    });
            }

            foreach (var (key, entry) in strings)
            {
                if (contract.Strings.ContainsKey(key))
                {
                    continue;
                }

                var caseTwin = contract.Strings.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
                Add(Rules.ExtraKey, culture, new SourceLocation(display, entry.Line, entry.Column), key,
                    $"'{key}' is in {fileName} but not in {baseName}, so nothing reads it. Remove it or add it to {baseName}.",
                    new Evidence
                    {
                        Text = entry.Value,
                        Note = caseTwin is null ? null : $"{baseName} has '{caseTwin}'. Resource keys are case-sensitive.",
                    });
            }

            var compared = 0;
            foreach (var (key, neutralFormat) in contract.Formatted)
            {
                if (neutralFormat is null || !strings.TryGetValue(key, out var entry))
                {
                    continue;
                }

                CompareFormat(culture, display, key, contract.Strings[key], neutralFormat, entry);
                compared++;
            }

            return new FileResult(culture, display, FileStatus.Checked, strings.Count, Skipped(document), compared);
        }

        private void CompareFormat(string culture, string display, string key, ResxEntry neutralEntry, FormatInspection neutral, ResxEntry entry)
        {
            var location = new SourceLocation(display, entry.ValueLine, entry.ValueColumn);
            var neutralLocation = new SourceLocation(baseDisplay, neutralEntry.ValueLine, neutralEntry.ValueColumn);
            var translated = FormatInspector.Inspect(entry.Value);
            if (!translated.IsValid)
            {
                Add(Rules.MalformedFormat, culture, location, key,
                    $"The {culture} text of '{key}' is not a valid composite format string, so string.Format throws FormatException for it.",
                    new Evidence
                    {
                        NeutralText = neutralEntry.Value,
                        Text = entry.Value,
                        NeutralLocation = neutralLocation,
                        ParserMessage = translated.ParserMessage,
                    });
                return;
            }

            Evidence Facts(int index) => new()
            {
                Index = index,
                NeutralText = neutralEntry.Value,
                NeutralIndices = neutral.Indices,
                Text = entry.Value,
                Indices = translated.Indices,
                NeutralLocation = neutralLocation,
            };

            foreach (var index in neutral.Indices.Except(translated.Indices))
            {
                Add(Rules.MissingIndex, culture, location, key,
                    $"The neutral text of '{key}' uses {{{index}}} but the {culture} text does not, so argument {index} is never shown. Put {{{index}}} back into the translation.",
                    Facts(index));
            }

            var argumentCount = neutral.Indices.Count == 0 ? 0 : neutral.Indices[^1] + 1;
            foreach (var index in translated.Indices.Except(neutral.Indices))
            {
                var consequence = index >= argumentCount
                    ? $"callers that pass the {argumentCount} argument(s) the neutral text needs get a FormatException"
                    : $"it shows argument {index}, which the neutral text leaves out";
                Add(Rules.ExtraIndex, culture, location, key,
                    $"The {culture} text of '{key}' uses {{{index}}}, which the neutral text does not, so {consequence}.",
                    Facts(index));
            }
        }

        private Contract BuildContract(ResxDocument document, IReadOnlyList<string> declared, string? manifestDisplay)
        {
            var strings = FirstStrings(document);
            var formatted = new Dictionary<string, FormatInspection?>(StringComparer.Ordinal);
            foreach (var key in declared)
            {
                if (!strings.TryGetValue(key, out var entry))
                {
                    var manifestName = Path.GetFileName(manifestDisplay!);
                    var present = document.Entries.Any(e => e.Name == key);
                    Add(Rules.ManifestUnknownKey, culture: null, new SourceLocation(manifestDisplay!), key,
                        present
                            ? $"{manifestName} declares '{key}' as formatted, but '{key}' in {baseName} is not a string entry."
                            : $"{manifestName} declares '{key}' as formatted, but {baseName} has no string entry named '{key}'.",
                        Evidence.None);
                    continue;
                }

                var inspection = FormatInspector.Inspect(entry.Value);
                if (!inspection.IsValid)
                {
                    Add(Rules.MalformedFormat, culture: null, new SourceLocation(baseDisplay, entry.ValueLine, entry.ValueColumn), key,
                        $"The neutral text of '{key}' is not a valid composite format string, so its translations were not compared.",
                        new Evidence { NeutralText = entry.Value, ParserMessage = inspection.ParserMessage });
                    formatted[key] = null;
                    continue;
                }

                formatted[key] = inspection;
            }

            return new Contract(strings, formatted);
        }

        private void ReportDuplicates(ResxDocument document, string? culture, string display)
        {
            var fileName = Path.GetFileName(display);
            var first = new Dictionary<string, ResxEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in document.Entries)
            {
                if (!first.TryGetValue(entry.Name, out var original))
                {
                    first[entry.Name] = entry;
                    continue;
                }

                Add(Rules.DuplicateKey, culture, new SourceLocation(display, entry.Line, entry.Column), entry.Name,
                    $"'{entry.Name}' is defined more than once in {fileName}. The build keeps the definition on line {original.Line} and ignores this one with warning MSB3568. Remove one of them.",
                    new Evidence
                    {
                        Text = entry.Value,
                        FirstDefinition = new SourceLocation(display, original.Line, original.Column),
                        Note = original.Name == entry.Name
                            ? null
                            : $"Differs only by case from '{original.Name}'; the build compares resource names case-insensitively.",
                    });
            }
        }

        private void ReportReadError(ResxReadError error, string? culture, string display)
        {
            var fileName = Path.GetFileName(display);
            var message = error.Rule switch
            {
                Rules.MalformedXml => $"{fileName} is not well-formed XML, so it was not checked.",
                Rules.NotResx => $"{fileName} is XML but not a .resx file, so it was not checked.",
                _ => $"{fileName} could not be read, so it was not checked.",
            };
            Add(error.Rule, culture, new SourceLocation(display, error.Line, error.Column), key: null, message,
                new Evidence { ParserMessage = error.Detail });
        }

        private void Add(string rule, string? culture, SourceLocation location, string? key, string message, Evidence evidence) =>
            diagnostics.Add(new Diagnostic(rule, culture, location, key, message, evidence));

        // The build keeps the first of several same-named entries, so the first one is the one compared.
        private static Dictionary<string, ResxEntry> FirstStrings(ResxDocument document)
        {
            var strings = new Dictionary<string, ResxEntry>(StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in document.Entries)
            {
                if (seen.Add(entry.Name) && entry.Kind == EntryKind.String)
                {
                    strings[entry.Name] = entry;
                }
            }

            return strings;
        }

        private static int Skipped(ResxDocument document) => document.Entries.Count(e => e.Kind != EntryKind.String);
    }

    /// <param name="Formatted">Declared keys present in the neutral file; null when the neutral text itself is malformed.</param>
    private sealed record Contract(Dictionary<string, ResxEntry> Strings, Dictionary<string, FormatInspection?> Formatted);
}
