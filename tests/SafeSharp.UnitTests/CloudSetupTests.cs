using System.Text.RegularExpressions;

namespace SafeSharp.UnitTests;

public class CloudSetupTests
{
    /// <summary>
    /// As root, tar gives the files the owner that the archive names, a user who may be anybody on this system, and the
    /// SDK goes into /opt (ADR-0029, 2.19). Only the text of tools/cloud/setup.sh is checked: the script downloads and
    /// installs.
    /// </summary>
    [Fact]
    public void The_sdk_is_unpacked_without_the_owner_that_the_archive_names()
    {
        string[] unpacking =
        [
            .. File.ReadLines(Path.Combine(AppContext.BaseDirectory, "setup.sh"))
                .Where(line => !line.TrimStart().StartsWith('#') && Regex.IsMatch(line, @"\btar\s")),
        ];

        Assert.Contains(" --no-same-owner ", Assert.Single(unpacking));
    }
}
