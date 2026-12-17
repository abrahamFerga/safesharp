namespace SafeSharp.IntegrationTests;

internal static class ReviewAssert
{
    public const string Valid = "static class Program { static int Main() { return 42; } }";

    public static void AssertRejected(string code, string source, TempDirectory directory)
    {
        var result = SafeSharpCli.Run("build", source, "-o", directory.PathOf("p.exe"), "--diagnostics-format", "json");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(JsonReport.Parse(result.StandardOutput).Diagnostics, d => d.Code == code);
        Assert.False(File.Exists(directory.PathOf("p.exe")));
    }
}
