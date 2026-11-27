namespace ResxCheck.Tests.Support;

/// <summary>
/// Expected outputs kept in tests/ResxCheck.Tests/Golden. The packaged-tool smoke test compares
/// against the same files. Set RESX_CHECK_UPDATE_GOLDEN=1 to rewrite them after an intended change.
/// </summary>
internal static class Golden
{
    private static string Directory => Path.Combine(Repo.Root, "tests", "ResxCheck.Tests", "Golden");

    public static string Read(string name) => File.ReadAllText(Path.Combine(Directory, name)).ReplaceLineEndings("\n");

    public static void AssertMatches(string name, string actual)
    {
        if (Environment.GetEnvironmentVariable("RESX_CHECK_UPDATE_GOLDEN") == "1")
        {
            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllText(Path.Combine(Directory, name), actual);
            return;
        }

        Assert.Equal(Read(name), actual);
    }
}
