using System.Security;
using System.Text;

namespace ResxCheck.Tests.Support;

/// <summary>A temporary folder of .resx files for one test.</summary>
internal sealed class Workspace : IDisposable
{
    public Workspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "resx-check-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(Root, "Resources"));
    }

    public string Root { get; }

    public string Resources => Path.Combine(Root, "Resources");

    /// <summary>Writes Resources/<paramref name="fileName"/> with one string entry per pair.</summary>
    public Workspace Resx(string fileName, params (string Name, string Value)[] entries) =>
        Raw(fileName, Document(entries.Select(e => Data(e.Name, e.Value))));

    public Workspace Raw(string fileName, string content)
    {
        File.WriteAllText(Path.Combine(Resources, fileName), content, new UTF8Encoding(false));
        return this;
    }

    public Workspace Manifest(params string[] formattedKeys) =>
        Raw("resx-check.json", $$"""{ "formatted": { "Strings.resx": [{{string.Join(", ", formattedKeys.Select(k => $"\"{k}\""))}}] } }""");

    public CheckResult Check(params string[] cultures) =>
        Checker.Run(new CheckRequest("Resources", "Strings.resx", cultures, null, Root));

    public static string Data(string name, string value) =>
        $"""
          <data name="{SecurityElement.Escape(name)}" xml:space="preserve">
            <value>{SecurityElement.Escape(value)}</value>
          </data>
        """;

    public static string Document(IEnumerable<string> dataElements) =>
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<root>\n" + string.Join("\n", dataElements) + "\n</root>\n";

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
