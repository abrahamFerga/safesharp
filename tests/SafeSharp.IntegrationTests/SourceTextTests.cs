using System.Text;
using static SafeSharp.IntegrationTests.ReviewAssert;

namespace SafeSharp.IntegrationTests;

/// <summary>How source bytes are decoded and reported, compared with the official compiler. From the independent M1 review.</summary>
public class SourceTextTests
{
    private const string Valid = ReviewAssert.Valid;

    public static TheoryData<string> AcceptedEncodings => ["utf-8", "utf-8-bom", "utf-16-le-bom", "utf-16-be-bom"];

    [Theory]
    [MemberData(nameof(AcceptedEncodings))]
    public void Unicode_encodings_agree_with_the_official_compiler(string encoding)
    {
        using var directory = new TempDirectory();
        string source = directory.PathOf("p.cs");
        Encoding writer = encoding switch
        {
            "utf-8" => new UTF8Encoding(false),
            "utf-8-bom" => new UTF8Encoding(true),
            "utf-16-le-bom" => new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
            _ => new UnicodeEncoding(bigEndian: true, byteOrderMark: true),
        };
        File.WriteAllText(source, "static class Program { static int Main() { int Δé = 42; return Δé; } }", writer);

        const string Expected = "exit 42, output ''";
        Assert.Equal(new DifferentialResult(Expected, Expected, Expected), DifferentialResult.Run(source));
    }

    /// <summary>
    /// csc decodes this file with the machine's ANSI code page, where the bytes of U+2028 are not a line terminator, so
    /// "x = 2" stays inside the comment. Decoding it as UTF-8 with replacement characters would execute it.
    /// </summary>
    [Fact]
    public void Text_that_is_not_valid_unicode_is_rejected()
    {
        using var directory = new TempDirectory();
        string source = directory.PathOf("p.cs");
        File.WriteAllBytes(
            source,
            [
                .. "static class Program { static int Main() { // "u8, 0xE9, .. "\nint x = 1;\n// note "u8, 0xE2, 0x80, 0xA8,
                .. " x = 2;\nreturn x; } }"u8,
            ]);
        Assert.True(ManagedOracle.Compile(source, directory.PathOf("managed.dll")).Succeeded);

        AssertRejected("SS002", source, directory);
    }

    [Fact]
    public void Utf32_is_rejected_like_the_official_compiler_does()
    {
        using var directory = new TempDirectory();
        string source = directory.PathOf("p.cs");
        File.WriteAllText(source, Valid, new UTF32Encoding(bigEndian: false, byteOrderMark: true));
        Assert.False(ManagedOracle.Compile(source, directory.PathOf("managed.dll")).Succeeded);

        AssertRejected("CS1056", source, directory);
    }

    /// <summary>The C# compiler reports these only while emitting, after analysis succeeded.</summary>
    [Fact]
    public void Errors_found_while_emitting_are_reported()
    {
        using var directory = new TempDirectory();
        string name = new('a', 1024);
        string source = directory.Write("p.cs", $"static class Program {{ static int {name}() {{ return 3; }} static int Main() {{ return {name}(); }} }}");
        Assert.False(ManagedOracle.Compile(source, directory.PathOf("managed.dll")).Succeeded);

        AssertRejected("CS7013", source, directory);
    }

    [Fact]
    public void Json_diagnostics_are_utf8()
    {
        using var directory = new TempDirectory();
        string source = directory.Write("é.cs", "static class Program { static int Main() { return Δx; } }");

        var diagnostic = Assert.Single(JsonReport.Parse(
            SafeSharpCli.Run("check", source, "--diagnostics-format", "json").StandardOutput).Diagnostics);

        Assert.Equal(source, diagnostic.File);
        Assert.Contains("Δx", diagnostic.Message);
    }
}
