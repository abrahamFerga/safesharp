using System.IO.Pipes;
using SafeSharp.Cli;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The P/Invoke of <c>FindFirstFileExW</c> through which the output check of Windows reads folder entries (ADR-0015,
/// "Hardening after the merge of steps 4, 7 and 8"), against files whose attributes and tags are known.
/// </summary>
public class FileEntryTests
{
    /// <summary>kernel32 writes a whole <c>WIN32_FIND_DATAW</c>; the managed and the marshalled buffer must hold it.</summary>
    [Fact]
    public void Buffer_has_the_size_of_WIN32_FIND_DATAW() =>
        Assert.Equal((FileEntry.FindDataSize, FileEntry.FindDataSize), FileEntry.BufferSizes);

    /// <summary>
    /// A file and a folder are no reparse points; a junction is a folder with <c>IO_REPARSE_TAG_MOUNT_POINT</c>; the file
    /// of a Unix domain socket has <c>IO_REPARSE_TAG_AF_UNIX</c>, and the files that WSL makes have the tags of WSL.
    /// Attributes or tags read from another offset would not give all of these. There is no file for a missing name, a
    /// missing folder, or a wildcard, although <c>p*</c> would match <c>p.cs</c>.
    /// </summary>
    [Fact]
    public void Entries_are_those_of_the_files()
    {
        HostTarget.RequireWindows("FindFirstFileExW of kernel32");
        using var directory = new TempDirectory();
        string folder = Directory.CreateDirectory(directory.PathOf("folder")).FullName;
        ReviewRegressionTests.MakeJunction(directory.PathOf("junction"), folder);
        using var socket = ReviewRegressionTests.ListeningSocket(directory.PathOf("socket"));
        WindowsFileSystem.MakeTaggedFile(directory.PathOf("fifo"), WindowsFileSystem.LinuxFifo);
        WindowsFileSystem.MakeTaggedFile(directory.PathOf("chr"), WindowsFileSystem.LinuxCharacterDevice);
        WindowsFileSystem.MakeTaggedFile(directory.PathOf("blk"), WindowsFileSystem.LinuxBlockDevice);
        (string Path, string? Entry)[] files =
        [
            (directory.Write("p.cs", "a"), "file, tag 0x00000000"),
            (folder, "folder, tag 0x00000000"),
            (directory.PathOf("junction"), $"folder, tag 0x{FileEntry.MountPoint:x8}"),
            (directory.PathOf("socket"), $"file, tag 0x{FileEntry.UnixSocket:x8}"),
            (directory.PathOf("fifo"), $"file, tag 0x{FileEntry.LinuxFifo:x8}"),
            (directory.PathOf("chr"), $"file, tag 0x{FileEntry.LinuxCharacterDevice:x8}"),
            (directory.PathOf("blk"), $"file, tag 0x{FileEntry.LinuxBlockDevice:x8}"),
            (directory.PathOf("missing"), null),
            (directory.PathOf(@"missing\p.cs"), null),
            (directory.PathOf("p*"), null),
            (directory.PathOf("p.c?"), null),
        ];

        foreach (var (path, entry) in files)
        {
            Assert.Equal((path, entry), (path, Describe(FileEntry.Of(path))));
        }
    }

    /// <summary>
    /// The entry is read from the folder: through a junction into the namespace of named pipes, the entry of a pipe is
    /// found, and the pipe sees no client. <see cref="Directory.Exists(string?)"/> connects to it.
    /// </summary>
    [Fact]
    public void Entries_are_read_without_opening_the_file()
    {
        HostTarget.RequireWindows("named pipes of Windows");
        using var directory = new TempDirectory();
        WindowsFileSystem.MakeJunctionTo(directory.PathOf("pipes"), @"\??\pipe\");
        string pipeName = $"safesharp-test-{Guid.NewGuid():N}";
        using var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

        var entry = FileEntry.Of(directory.PathOf($@"pipes\{pipeName}"));

        Assert.Equal("file, tag 0x00000000", Describe(entry));
        WindowsFileSystem.AssertNoClientConnected(pipeName);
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

        Assert.Equal("file, tag 0x00000000", Describe(FileEntry.Of(file)));
        Assert.Null(FileEntry.Of(Path.Combine(folder, "missing")));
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

        var exception = Assert.Throws<IOException>(() => FileEntry.Of(path));

        Assert.StartsWith($"cannot check '{path}': ", exception.Message);
    }

    /// <summary>
    /// The resolver binds the P/Invokes of <see cref="FileEntry"/> to the kernel32 of the system folder, whatever .NET's
    /// search would find. Without it, nothing observable changed in the review of 2026-12-21: a <c>kernel32.dll</c> next
    /// to the compiler was not used, or the runtime loaded it before the compiler ran. So this test checks the binding
    /// itself; any other name is left to .NET.
    /// </summary>
    [Fact]
    public void Kernel32_is_the_module_of_the_system_folder()
    {
        HostTarget.RequireWindows("kernel32");
        var assembly = typeof(FileEntry).Assembly;

        IntPtr bound = NativeLibraries.Resolve(NativeLibraries.Kernel32, assembly, null);

        var module = System.Diagnostics.Process.GetCurrentProcess().Modules
            .Cast<System.Diagnostics.ProcessModule>()
            .Single(m => m.BaseAddress == bound);
        Assert.Equal(Path.Combine(Environment.SystemDirectory, "kernel32.dll"), module.FileName, ignoreCase: true);
        Assert.Equal(IntPtr.Zero, NativeLibraries.Resolve("user32.dll", assembly, null));
    }

    /// <summary>A file or a folder, and its tag; a file that is a reparse point must have the attribute too.</summary>
    private static string? Describe(FileEntry? entry)
    {
        if (entry is not { } found)
        {
            return null;
        }

        Assert.Equal(found.ReparseTag != 0, found.Attributes.HasFlag(FileAttributes.ReparsePoint));
        return $"{(found.IsDirectory ? "folder" : "file")}, tag 0x{found.ReparseTag:x8}";
    }
}
