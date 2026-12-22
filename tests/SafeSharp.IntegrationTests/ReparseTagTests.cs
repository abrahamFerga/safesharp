using SafeSharp.Cli;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The P/Invoke of <c>FindFirstFileExW</c> through which the output check of Windows reads reparse tags (ADR-0015,
/// "Hardening after the merge of steps 4, 7 and 8"), against files whose tags are known.
/// </summary>
public class ReparseTagTests
{
    /// <summary>kernel32 writes a whole <c>WIN32_FIND_DATAW</c>; the managed and the marshalled buffer must hold it.</summary>
    [Fact]
    public void Buffer_has_the_size_of_WIN32_FIND_DATAW() =>
        Assert.Equal((ReparseTag.FindDataSize, ReparseTag.FindDataSize), ReparseTag.BufferSizes);

    /// <summary>
    /// A file and a folder are no reparse points, a junction has <c>IO_REPARSE_TAG_MOUNT_POINT</c> and the file of a Unix
    /// domain socket <c>IO_REPARSE_TAG_AF_UNIX</c>; a tag read from another offset would not give both. There is no file
    /// for a missing name, a missing folder, or a wildcard, although <c>p*</c> would match <c>p.cs</c>.
    /// </summary>
    [Fact]
    public void Tags_are_those_of_the_files()
    {
        HostTarget.RequireWindows("FindFirstFileExW of kernel32");
        using var directory = new TempDirectory();
        string folder = Directory.CreateDirectory(directory.PathOf("folder")).FullName;
        ReviewRegressionTests.MakeJunction(directory.PathOf("junction"), folder);
        using var socket = ReviewRegressionTests.ListeningSocket(directory.PathOf("socket"));
        (string Path, uint? Tag)[] files =
        [
            (directory.Write("p.cs", "a"), 0),
            (folder, 0),
            (directory.PathOf("junction"), ReparseTag.MountPoint),
            (directory.PathOf("socket"), ReparseTag.UnixSocket),
            (directory.PathOf("missing"), null),
            (directory.PathOf(@"missing\p.cs"), null),
            (directory.PathOf("p*"), null),
            (directory.PathOf("p.c?"), null),
        ];

        foreach (var (path, tag) in files)
        {
            Assert.Equal((path, tag), (path, ReparseTag.Of(path)));
        }
    }

    /// <summary>A path longer than 260 characters is read like any other, as .NET's own file APIs read it.</summary>
    [Fact]
    public void Long_paths_are_read()
    {
        HostTarget.RequireWindows("FindFirstFileExW of kernel32");
        using var directory = new TempDirectory();
        string folder = directory.Root;
        while (folder.Length <= 300)
        {
            folder = Path.Combine(folder, new string('d', 40));
        }

        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, "p.cs");
        File.WriteAllText(file, "a");

        Assert.Equal(0u, ReparseTag.Of(file));
        Assert.Null(ReparseTag.Of(Path.Combine(folder, "missing")));
    }

    /// <summary>
    /// Errors other than a missing file or folder are failures, not "no file". A name with a colon, the syntax of an
    /// alternate data stream, is such an error: <c>ERROR_INVALID_NAME</c>.
    /// </summary>
    [Fact]
    public void Errors_other_than_a_missing_file_are_failures()
    {
        HostTarget.RequireWindows("FindFirstFileExW of kernel32");
        using var directory = new TempDirectory();
        string path = directory.PathOf("out:stream");

        var exception = Assert.Throws<IOException>(() => ReparseTag.Of(path));

        Assert.StartsWith($"cannot check '{path}': ", exception.Message);
    }
}
