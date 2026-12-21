using System.Globalization;
using System.Text.RegularExpressions;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// A Linux exit status keeps only the low 8 bits: -1 becomes 255 and 1235 becomes 211. No test may compare a status that
/// does not fit (ADR-0015). Programs that compute larger values write them and return a small status, so that both hosts
/// compare all 32 bits.
/// </summary>
internal static partial class ExitStatus
{
    public static bool FitsInEightBits(int? status) => status is null or (>= 0 and <= 255);

    /// <summary>Whether a result of <see cref="DifferentialResult.Describe(int?, string)"/> has a status that fits.</summary>
    public static bool FitsInEightBits(string description) =>
        Status().Match(description) is { Success: true } match
        && int.TryParse(match.Groups["status"].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int status)
        && FitsInEightBits(status);

    /// <summary>The ids of the fixtures that apply to Linux and expect a status that does not fit.</summary>
    public static string[] Violations(IEnumerable<Fixture> fixtures) =>
        [.. fixtures.Where(f => f.RunsOn("linux") && !FitsInEightBits(f.ExpectedExitCode)).Select(f => f.Id).Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"^exit (?<status>-?\d+),")]
    private static partial Regex Status();
}

public class ExitStatusTests
{
    private static readonly Fixture[] Fixtures =
        [.. new[] { "differential", "failing", "negative" }.SelectMany(kind => Fixture.Load(kind).Values)];

    [Fact]
    public void Fixtures_that_apply_to_linux_expect_statuses_that_fit_in_8_bits()
    {
        Assert.Empty(ExitStatus.Violations(Fixtures));
    }

    /// <summary>A new Windows-only fixture must be a decision, not a way around the guard.</summary>
    [Fact]
    public void Only_negative_exit_code_is_windows_only()
    {
        Assert.Equal(["negative_exit_code"], Fixtures.Where(f => !f.RunsOn("linux")).Select(f => f.Id));
        Assert.All(Fixtures, f => Assert.Subset(Fixture.AllPlatforms.ToHashSet(), f.Platforms.ToHashSet()));
    }

    [Fact]
    public void The_guard_reports_statuses_that_linux_cannot_report()
    {
        var fixture = Fixtures.Single(f => f.Id == "array_borrowed_by_functions");
        var windowsOnly = Fixtures.Single(f => f.Id == "negative_exit_code");

        Assert.All([256, -1, 1235, int.MinValue, int.MaxValue], status =>
            Assert.Equal([fixture.Id], ExitStatus.Violations([fixture with { ExpectedExitCode = status }])));
        Assert.All([0, 1, 134, 255], status => Assert.Empty(ExitStatus.Violations([fixture with { ExpectedExitCode = status }])));
        Assert.Empty(ExitStatus.Violations([fixture with { ExpectedExitCode = null }]));

        Assert.Equal(-1, windowsOnly.ExpectedExitCode);
        Assert.Empty(ExitStatus.Violations([windowsOnly]));
        Assert.Equal([windowsOnly.Id], ExitStatus.Violations([windowsOnly with { Platforms = Fixture.AllPlatforms }]));
        Assert.Equal([windowsOnly.Id], ExitStatus.Violations([windowsOnly with { Platforms = ["linux"] }]));
    }

    [Fact]
    public void The_guard_reads_the_status_of_a_described_result()
    {
        Assert.True(ExitStatus.FitsInEightBits(DifferentialResult.Describe(255, "-1000\r\n")));
        Assert.True(ExitStatus.FitsInEightBits(DifferentialResult.Describe(0, "")));
        Assert.False(ExitStatus.FitsInEightBits(DifferentialResult.Describe(256, "")));
        Assert.False(ExitStatus.FitsInEightBits(DifferentialResult.Describe(-1, "")));
        Assert.False(ExitStatus.FitsInEightBits(DifferentialResult.Describe(1235, "7")));
        Assert.False(ExitStatus.FitsInEightBits("C# compilation failed: exit 0,"));
    }

    [Fact]
    public void Examples_of_the_gates_return_statuses_that_fit_in_8_bits()
    {
        Assert.All(GateTests.Examples, row => Assert.True(ExitStatus.FitsInEightBits(row.Data.Item2), row.Data.Item1));
    }
}
