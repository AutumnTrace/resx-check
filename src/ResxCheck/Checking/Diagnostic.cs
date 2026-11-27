namespace ResxCheck;

internal static class Rules
{
    // Findings: the resource files disagree with the neutral contract. Exit code 1.
    public const string MissingLocaleFile = "missing-locale-file";
    public const string MissingKey = "missing-key";
    public const string ExtraKey = "extra-key";
    public const string DuplicateKey = "duplicate-key";
    public const string MalformedFormat = "malformed-format";
    public const string MissingIndex = "missing-index";
    public const string ExtraIndex = "extra-index";
    public const string ManifestUnknownKey = "manifest-unknown-key";

    // Input errors: a file could not be read, so the check is incomplete. Exit code 2.
    public const string MalformedXml = "malformed-xml";
    public const string NotResx = "not-resx";
    public const string UnreadableFile = "unreadable-file";

    public static bool IsInputError(string rule) => rule is MalformedXml or NotResx or UnreadableFile;
}

internal sealed record SourceLocation(string File, int? Line = null, int? Column = null)
{
    public override string ToString() => (Line, Column) switch
    {
        (null, _) => File,
        (int line, null) => $"{File}:{line}",
        (int line, int column) => $"{File}:{line}:{column}",
    };
}

/// <summary>The facts behind a diagnostic. Only the members that apply to its rule are set.</summary>
internal sealed record Evidence
{
    public int? Index { get; init; }
    public string? NeutralText { get; init; }
    public IReadOnlyList<int>? NeutralIndices { get; init; }
    public string? Text { get; init; }
    public IReadOnlyList<int>? Indices { get; init; }
    public SourceLocation? NeutralLocation { get; init; }
    public SourceLocation? FirstDefinition { get; init; }
    public string? ParserMessage { get; init; }
    public string? Note { get; init; }

    public static Evidence None { get; } = new();
}

/// <param name="Culture">The culture the diagnostic belongs to, or null for the neutral file and the manifest.</param>
internal sealed record Diagnostic(
    string Rule,
    string? Culture,
    SourceLocation Location,
    string? Key,
    string Message,
    Evidence Evidence)
{
    public bool IsInputError => Rules.IsInputError(Rule);
}
