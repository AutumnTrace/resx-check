namespace ResxCheck.Tests.Support;

internal static class Repo
{
    /// <summary>The checkout root: the nearest folder above the test binaries that holds resx-check.slnx.</summary>
    public static string Root { get; } = FindRoot();

    /// <summary>The example app; its Resources folder is the receipt fixture from the README.</summary>
    public static string ReceiptApp => Path.Combine(Root, "examples", "ReceiptApp");

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "resx-check.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("resx-check.slnx not found above " + AppContext.BaseDirectory);
    }
}
