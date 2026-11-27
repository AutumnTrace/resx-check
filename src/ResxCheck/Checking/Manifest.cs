using System.Text.Json;

namespace ResxCheck;

/// <summary>
/// resx-check.json: lists, per neutral file, the keys whose values are composite format strings.
/// Only those keys get format and placeholder checks; every other string is plain text.
/// <code>
/// { "formatted": { "Strings.resx": ["Receipt"] } }
/// </code>
/// </summary>
internal sealed record Manifest(IReadOnlyDictionary<string, IReadOnlyList<string>> Formatted)
{
    public const string DefaultFileName = "resx-check.json";

    public IReadOnlyList<string> FormattedKeysFor(string baseFileName) =>
        Formatted.TryGetValue(baseFileName, out var keys) ? keys : [];

    /// <exception cref="InvocationException">The file is not valid JSON or does not follow the schema.</exception>
    public static Manifest Load(string path, string displayPath)
    {
        JsonDocument json;
        try
        {
            json = JsonDocument.Parse(
                File.ReadAllBytes(path),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException ex)
        {
            var where = ex.LineNumber is long line ? $":{line + 1}" : string.Empty;
            throw new InvocationException($"{displayPath}{where}: not valid JSON. {ex.Message}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new InvocationException($"{displayPath}: could not be read. {ex.Message}");
        }

        using (json)
        {
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Invalid(displayPath, "the top level must be an object");
            }

            var formatted = new SortedDictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            foreach (var property in root.EnumerateObject())
            {
                if (property.Name != "formatted")
                {
                    throw Invalid(displayPath, $"unknown property \"{property.Name}\" (the only property is \"formatted\")");
                }

                if (property.Value.ValueKind != JsonValueKind.Object)
                {
                    throw Invalid(displayPath, "\"formatted\" must map a .resx file name to an array of keys");
                }

                foreach (var file in property.Value.EnumerateObject())
                {
                    if (file.Value.ValueKind != JsonValueKind.Array)
                    {
                        throw Invalid(displayPath, $"\"formatted\".\"{file.Name}\" must be an array of keys");
                    }

                    var keys = new List<string>();
                    foreach (var key in file.Value.EnumerateArray())
                    {
                        if (key.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(key.GetString()))
                        {
                            throw Invalid(displayPath, $"\"formatted\".\"{file.Name}\" must contain only non-empty strings");
                        }

                        if (!keys.Contains(key.GetString()!, StringComparer.Ordinal))
                        {
                            keys.Add(key.GetString()!);
                        }
                    }

                    formatted[file.Name] = keys;
                }
            }

            return new Manifest(formatted);
        }
    }

    private static InvocationException Invalid(string displayPath, string reason) =>
        new($"{displayPath}: {reason}.");
}
