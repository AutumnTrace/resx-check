using System.Xml;
using System.Xml.Linq;

namespace ResxCheck.Resx;

internal enum EntryKind
{
    String,
    Typed,
    FileReference,
}

/// <summary>
/// One <c>&lt;data&gt;</c> element. <see cref="Line"/> and <see cref="Column"/> point at its opening <c>&lt;</c>;
/// <see cref="ValueLine"/> and <see cref="ValueColumn"/> at the <c>&lt;value&gt;</c> child, or at the element itself when it has none.
/// </summary>
internal sealed record ResxEntry(
    string Name,
    string Value,
    int Line,
    int Column,
    int ValueLine,
    int ValueColumn,
    EntryKind Kind,
    string? TypeName);

internal sealed record ResxDocument(IReadOnlyList<ResxEntry> Entries);

/// <summary>Why a file could not be read. <see cref="Rule"/> is one of the input-error rules.</summary>
internal sealed record ResxReadError(string Rule, int? Line, int? Column, string Detail);

internal sealed record ResxReadResult(ResxDocument? Document, ResxReadError? Error);

/// <summary>
/// Reads the raw contents of one .resx file with line information. Nothing is resolved:
/// no ResourceManager, no culture fallback, no type loading.
/// </summary>
internal static class ResxReader
{
    public static ResxReadResult Read(string path)
    {
        XDocument xml;
        try
        {
            using var stream = File.OpenRead(path);
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(stream, settings);
            xml = XDocument.Load(reader, LoadOptions.SetLineInfo);
        }
        catch (XmlException ex)
        {
            return new(null, new ResxReadError(
                Rules.MalformedXml,
                ex.LineNumber > 0 ? ex.LineNumber : null,
                ex.LinePosition > 0 ? ex.LinePosition : null,
                ex.Message));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(null, new ResxReadError(Rules.UnreadableFile, null, null, ex.Message));
        }

        var root = xml.Root!;
        if (root.Name != "root")
        {
            var (line, column) = Position(root);
            return new(null, new ResxReadError(
                Rules.NotResx, line, column, $"The root element is <{root.Name.LocalName}>; a .resx file has <root>."));
        }

        var entries = new List<ResxEntry>();
        foreach (var data in root.Elements("data"))
        {
            var name = (string?)data.Attribute("name");
            if (name is null)
            {
                continue;
            }

            var type = (string?)data.Attribute("type");
            var kind = Classify(type, (string?)data.Attribute("mimetype"));
            var valueElement = data.Element("value");
            var (line, column) = Position(data);
            var (valueLine, valueColumn) = valueElement is null ? (line, column) : Position(valueElement);
            entries.Add(new ResxEntry(name, valueElement?.Value ?? string.Empty, line, column, valueLine, valueColumn, kind, type));
        }

        return new(new ResxDocument(entries), null);
    }

    internal static EntryKind Classify(string? type, string? mimeType)
    {
        if (type is not null && type.StartsWith("System.Resources.ResXFileRef", StringComparison.Ordinal))
        {
            return EntryKind.FileReference;
        }

        if (mimeType is not null)
        {
            return EntryKind.Typed;
        }

        if (type is null)
        {
            return EntryKind.String;
        }

        var typeName = type.Split(',')[0].Trim();
        return typeName == "System.String" ? EntryKind.String : EntryKind.Typed;
    }

    // IXmlLineInfo reports the position of the element name, one character after '<'.
    private static (int Line, int Column) Position(XElement element)
    {
        var info = (IXmlLineInfo)element;
        return (info.LineNumber, Math.Max(1, info.LinePosition - 1));
    }
}
