using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace ResxCheck.Reporting;

/// <summary>
/// Writes the versioned JSON report. The output depends only on the inputs: no timestamps,
/// no absolute paths unless they were given, a fixed property order, sorted diagnostics,
/// two-space indentation and \n line endings on every OS.
/// </summary>
internal static class JsonReport
{
    public const int SchemaVersion = 1;

    public static string Render(CheckResult result)
    {
        var buffer = new MemoryStream();
        var options = new JsonWriterOptions
        {
            Indented = true,
            IndentSize = 2,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        using (var json = new Utf8JsonWriter(buffer, options))
        {
            json.WriteStartObject();
            json.WriteNumber("schemaVersion", SchemaVersion);

            json.WriteStartObject("tool");
            json.WriteString("name", "resx-check");
            json.WriteString("version", ToolInfo.Version);
            json.WriteEndObject();

            json.WritePropertyName("neutral");
            WriteFile(json, result.Neutral, findings: null);

            if (result.Manifest is { } manifest)
            {
                json.WriteStartObject("manifest");
                json.WriteString("file", manifest.File);
                json.WriteStartArray("formattedKeys");
                foreach (var key in manifest.FormattedKeys)
                {
                    json.WriteStringValue(key);
                }

                json.WriteEndArray();
                json.WriteEndObject();
            }
            else
            {
                json.WriteNull("manifest");
            }

            json.WriteStartArray("cultures");
            foreach (var culture in result.Cultures)
            {
                WriteFile(json, culture, result.FindingsFor(culture.Culture));
            }

            json.WriteEndArray();

            json.WriteStartObject("summary");
            json.WriteNumber("findings", result.Findings);
            json.WriteNumber("inputErrors", result.InputErrors);
            json.WriteNumber("exitCode", result.ExitCode);
            json.WriteEndObject();

            json.WriteStartArray("diagnostics");
            foreach (var diagnostic in result.Diagnostics)
            {
                WriteDiagnostic(json, diagnostic);
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray()) + "\n";
    }

    private static void WriteFile(Utf8JsonWriter json, FileResult file, int? findings)
    {
        json.WriteStartObject();
        if (file.Culture is not null)
        {
            json.WriteString("culture", file.Culture);
        }

        json.WriteString("file", file.File);
        json.WriteString("status", StatusName(file.Status));
        json.WriteNumber("stringEntries", file.StringEntries);
        json.WriteNumber("skippedEntries", file.SkippedEntries);
        if (findings is int count)
        {
            json.WriteNumber("formattedKeysCompared", file.FormattedCompared);
            json.WriteNumber("findings", count);
        }

        json.WriteEndObject();
    }

    private static void WriteDiagnostic(Utf8JsonWriter json, Diagnostic diagnostic)
    {
        json.WriteStartObject();
        json.WriteString("rule", diagnostic.Rule);
        json.WriteString("kind", diagnostic.IsInputError ? "input-error" : "finding");
        WriteNullableString(json, "culture", diagnostic.Culture);
        json.WriteString("file", diagnostic.Location.File);
        WriteNullableNumber(json, "line", diagnostic.Location.Line);
        WriteNullableNumber(json, "column", diagnostic.Location.Column);
        WriteNullableString(json, "key", diagnostic.Key);
        json.WriteString("message", diagnostic.Message);

        var evidence = diagnostic.Evidence;
        json.WriteStartObject("evidence");
        if (evidence.Index is int index)
        {
            json.WriteNumber("index", index);
        }

        if (evidence.NeutralText is not null)
        {
            json.WriteString("neutralText", evidence.NeutralText);
        }

        WriteIndices(json, "neutralIndices", evidence.NeutralIndices);
        if (evidence.Text is not null)
        {
            json.WriteString("text", evidence.Text);
        }

        WriteIndices(json, "indices", evidence.Indices);
        WriteLocation(json, "neutralLocation", evidence.NeutralLocation);
        WriteLocation(json, "firstDefinition", evidence.FirstDefinition);
        if (evidence.ParserMessage is not null)
        {
            json.WriteString("parserMessage", evidence.ParserMessage);
        }

        if (evidence.Note is not null)
        {
            json.WriteString("note", evidence.Note);
        }

        json.WriteEndObject();
        json.WriteEndObject();
    }

    private static void WriteIndices(Utf8JsonWriter json, string name, IReadOnlyList<int>? indices)
    {
        if (indices is null)
        {
            return;
        }

        json.WriteStartArray(name);
        foreach (var index in indices)
        {
            json.WriteNumberValue(index);
        }

        json.WriteEndArray();
    }

    private static void WriteLocation(Utf8JsonWriter json, string name, SourceLocation? location)
    {
        if (location is null)
        {
            return;
        }

        json.WriteStartObject(name);
        json.WriteString("file", location.File);
        WriteNullableNumber(json, "line", location.Line);
        WriteNullableNumber(json, "column", location.Column);
        json.WriteEndObject();
    }

    private static void WriteNullableString(Utf8JsonWriter json, string name, string? value)
    {
        if (value is null)
        {
            json.WriteNull(name);
        }
        else
        {
            json.WriteString(name, value);
        }
    }

    private static void WriteNullableNumber(Utf8JsonWriter json, string name, int? value)
    {
        if (value is int number)
        {
            json.WriteNumber(name, number);
        }
        else
        {
            json.WriteNull(name);
        }
    }

    internal static string StatusName(FileStatus status) => status switch
    {
        FileStatus.Checked => "checked",
        FileStatus.Missing => "missing",
        FileStatus.Unreadable => "unreadable",
        FileStatus.NotCompared => "not-compared",
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };
}
