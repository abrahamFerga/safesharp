using System.Globalization;
using System.Text.RegularExpressions;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// A Linux exit status keeps only the low 8 bits: -1 becomes 255 and 1235 becomes 211. No test may compare a status that
/// does not fit (ADR-0015). Programs that compute larger values write them and return a small status, so that both hosts
/// compare all 32 bits.
/// <para>
/// .NET also reports a process that a signal ended as 128 plus the signal's number, 129 to 192 on Linux: 134 for SIGABRT,
/// 139 for SIGSEGV. A program that is expected to return such a status would pass if it crashed after writing everything,
/// so these are refused as well. Native programs run through <see cref="ProgramLauncher"/> on Linux, which tells the two
/// apart, but .NET itself does not, and the fixtures compare both.
/// </para>
/// </summary>
internal static partial class ExitStatus
{
    /// <summary>The highest signal number on Linux, SIGRTMAX.</summary>
    private const int LastSignal = 64;

    public static bool IsPortable(int? status) => status is null or (>= 0 and <= 128) or (> 128 + LastSignal and <= 255);

    /// <summary>Whether a result of <see cref="DifferentialResult.Describe(int?, string)"/> has a portable status.</summary>
    public static bool IsPortable(string description) =>
        Status().Match(description) is { Success: true } match
        && int.TryParse(match.Groups["status"].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int status)
        && IsPortable(status);

    /// <summary>The ids of the fixtures that apply to Linux and expect a status that is not portable.</summary>
    public static string[] Violations(IEnumerable<Fixture> fixtures) =>
        [.. fixtures.Where(f => f.RunsOn("linux") && !IsPortable(f.ExpectedExitCode)).Select(f => f.Id).Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"^exit (?<status>-?\d+),")]
    private static partial Regex Status();
}

public class ExitStatusTests
{
    private static readonly Fixture[] Fixtures =
        [.. new[] { "differential", "failing", "negative" }.SelectMany(kind => Fixture.Load(kind).Values)];

    [Fact]
    public void Fixtures_that_apply_to_linux_expect_portable_statuses()
    {
        Assert.Empty(ExitStatus.Violations(Fixtures));
    }

    /// <summary>A fixture that skips a host must be a decision, not a way around the guard or around one host's tests.</summary>
    [Fact]
    public void Only_negative_exit_code_has_a_platform_marker()
    {
        Assert.Equal(["negative_exit_code"], Fixtures.Where(f => !f.Platforms.SequenceEqual(Fixture.AllPlatforms)).Select(f => f.Id));
        Assert.Equal(["windows"], Fixtures.Single(f => f.Id == "negative_exit_code").Platforms);
    }

    [Fact]
    public void The_guard_reports_statuses_that_linux_cannot_report_unambiguously()
    {
        var fixture = Fixtures.Single(f => f.Id == "array_borrowed_by_functions");
        var windowsOnly = Fixtures.Single(f => f.Id == "negative_exit_code");

        Assert.All([256, -1, 1235, int.MinValue, int.MaxValue, 129, 134, 139, 192], status =>
            Assert.Equal([fixture.Id], ExitStatus.Violations([fixture with { ExpectedExitCode = status }])));
        Assert.All([0, 1, 127, 128, 193, 200, 255], status => Assert.Empty(ExitStatus.Violations([fixture with { ExpectedExitCode = status }])));
        Assert.Empty(ExitStatus.Violations([fixture with { ExpectedExitCode = null }]));

        Assert.Equal(-1, windowsOnly.ExpectedExitCode);
        Assert.Empty(ExitStatus.Violations([windowsOnly]));
        Assert.Equal([windowsOnly.Id], ExitStatus.Violations([windowsOnly with { Platforms = Fixture.AllPlatforms }]));
        Assert.Equal([windowsOnly.Id], ExitStatus.Violations([windowsOnly with { Platforms = ["linux"] }]));
    }

    [Fact]
    public void The_guard_reads_the_status_of_a_described_result()
    {
        Assert.True(ExitStatus.IsPortable(DifferentialResult.Describe(255, "-1000\r\n")));
        Assert.True(ExitStatus.IsPortable(DifferentialResult.Describe(0, "")));
        Assert.False(ExitStatus.IsPortable(DifferentialResult.Describe(256, "")));
        Assert.False(ExitStatus.IsPortable(DifferentialResult.Describe(-1, "")));
        Assert.False(ExitStatus.IsPortable(DifferentialResult.Describe(139, "")));
        Assert.False(ExitStatus.IsPortable(DifferentialResult.Describe(1235, "7")));
        Assert.False(ExitStatus.IsPortable("C# compilation failed: exit 0,"));
    }

    [Fact]
    public void Examples_of_the_gates_return_portable_statuses()
    {
        Assert.All(GateTests.Examples, row => Assert.True(ExitStatus.IsPortable(row.Data.Item2), row.Data.Item1));
    }
}
