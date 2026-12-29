using System.Globalization;
using System.Text.RegularExpressions;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <param name="Code">Like E0382.</param>
internal sealed record RustError(int Line, string Code)
{
    private static readonly Dictionary<string, string[]> Equivalents = new()
    {
        ["E0382"] = ["SS200", "SS204"], // Use of a moved value.
        ["E0499"] = ["SS202", "SS208"], // Second mutable borrow; in Rust, changing what is in an Option borrows the Option.
        ["E0501"] = ["SS202", "SS208"], // Borrow of something that a closure changes.
        ["E0502"] = ["SS202", "SS208"], // Mutable and immutable borrow; in Rust, reading a length borrows the array.
        ["E0503"] = ["SS208"], // Use while mutably borrowed.
        ["E0505"] = ["SS201"], // Move while borrowed.
        ["E0506"] = ["SS208"], // Assignment while borrowed.
        ["E0507"] = ["SS210"], // Move out of something borrowed.
        ["E0508"] = ["SS210"], // Move out of an element of an array.
        ["E0515"] = ["SS203"], // Return of a reference to something that the function owns.
        ["E0594"] = ["SS209"], // Assignment through a shared reference.
        ["E0597"] = ["SS203"], // The end of something that is still borrowed.
        ["E0596"] = ["SS209"], // Mutable borrow through a shared reference.
    };

    /// <summary>Whether SafeSharp reports the same mistake with this code.</summary>
    public bool Matches(string? diagnostic) => Equivalents[Code].Contains(diagnostic);

    public static bool IsKnown(string code) => Equivalents.ContainsKey(code);
}

/// <summary>
/// rustc as an independent judge of ownership and borrowing. It only type-checks and borrow-checks; the equivalent
/// programs are never executed, because Rust is not an oracle for C# arithmetic or evaluation order.
/// </summary>
internal static partial class RustOracle
{
    public const string Version = "1.92.0";

    /// <summary>
    /// The ownership and borrowing errors that rustc finds; none if it accepts the program. Any other error means that
    /// the program is not a valid translation.
    /// </summary>
    public static RustError[] Errors(string source)
    {
        using var directory = new TempDirectory();
        var result = ProcessRunner.Run(
            "rustc",
            ["--edition", "2024", "--crate-type", "bin", "--emit=metadata", "--cap-lints", "allow", "--error-format", "short",
             "--out-dir", directory.Root, source],
            TimeSpan.FromMinutes(1));
        if (result.Succeeded)
        {
            return [];
        }

        var lines = result.StandardError.Split('\n').Where(l => l.Contains("error", StringComparison.Ordinal) && !l.Contains("aborting due to")).ToArray();
        var errors = lines.Select(l => ErrorLine().Match(l)).ToArray();
        Assert.NotEmpty(errors);
        Assert.True(errors.All(e => e.Success && RustError.IsKnown(e.Groups["code"].Value)), result.StandardError);
        return [.. errors.Select(e => new RustError(int.Parse(e.Groups["line"].Value, CultureInfo.InvariantCulture), e.Groups["code"].Value))];
    }

    [GeneratedRegex(@":(?<line>\d+):\d+: error\[(?<code>E\d+)\]: ")]
    private static partial Regex ErrorLine();
}

public class RustOracleTests
{
    private static readonly IReadOnlyDictionary<string, Fixture> Fixtures = Fixture.Load("differential")
        .Concat(Fixture.Load("negative"))
        .Where(f => f.Value.RustExpected is not null)
        .ToDictionary();

    private static readonly FixtureRun<RustError[]> Run = new(Fixtures, f => RustOracle.Errors(Path.ChangeExtension(f.SourcePath, ".rs")));

    public static TheoryData<string> Ids => [.. Fixtures.Keys.Order(StringComparer.Ordinal)];

    [Fact]
    public void The_oracle_has_the_pinned_version()
    {
        var result = ProcessRunner.Run("rustc", ["--version"], TimeSpan.FromMinutes(1));

        Assert.StartsWith($"rustc {RustOracle.Version} ", result.StandardOutput);
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Rust_equivalent_has_the_recorded_verdict(string id)
    {
        var fixture = Run.Fixture(id);

        var errors = Run.Result(id);

        if (fixture.IsPermissive)
        {
            // A receiver or target that C# loads early. SafeSharp keeps it in its place, and Rust borrows it.
            Assert.Equal(("reject", "accept"), (fixture.RustExpected, fixture.SafeSharpExpected));
            Assert.NotEmpty(errors);
            Assert.All(errors, e => Assert.Equal("E0499", e.Code));
            return;
        }

        if (fixture.RustExpected == "reject")
        {
            // One intended mistake per fixture, so one error.
            Assert.Equal("reject", fixture.SafeSharpExpected);
            Assert.True(Assert.Single(errors).Matches(fixture.Diagnostic), $"{errors[0]} does not match {fixture.Diagnostic}");
            return;
        }

        // SafeSharp may be stricter than Rust only where the specification says so.
        Assert.Empty(errors);
        Assert.Equal(fixture.SafeSharpExpected == "reject", fixture.IsConservative);
    }
}
