using System.Globalization;
using System.Net.Sockets;
using System.Runtime.Versioning;
using SafeSharp.Backend.LLVM;
using SafeSharp.Cli;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The identity check of the output path on Linux (ADR-0015, "Invariants"): a P/Invoke of glibc's stat and fstat, which is
/// trusted code in the compiler. The layout of struct stat is checked against the headers of this host, and every
/// identity against coreutils' stat, which reads the same fields independently.
/// </summary>
public class FileIdentityTests
{
    [Fact]
    public void Layout_of_struct_stat_is_that_of_the_glibc_headers()
    {
        HostTarget.RequireLinux("struct stat of glibc on x86-64");
        using var directory = new TempDirectory();
        string program = directory.Write("layout.c", """
            #include <stddef.h>
            #include <stdio.h>
            #include <sys/stat.h>

            int main(void)
            {
                struct stat s;
                printf("%zu %zu %zu %zu %zu %zu %zu\n", sizeof s, offsetof(struct stat, st_dev), sizeof s.st_dev,
                       offsetof(struct stat, st_ino), sizeof s.st_ino, offsetof(struct stat, st_mode), sizeof s.st_mode);
                printf("%#x %#x %#x %#x %#x %#x %#x %#x\n", (unsigned)S_IFMT, (unsigned)S_IFIFO, (unsigned)S_IFCHR,
                       (unsigned)S_IFDIR, (unsigned)S_IFBLK, (unsigned)S_IFREG, (unsigned)S_IFLNK, (unsigned)S_IFSOCK);
                return 0;
            }

            """);
        var compiled = ProcessRunner.Run(
            "/usr/bin/gcc",
            ["-o", directory.PathOf("layout"), program],
            TimeSpan.FromMinutes(1),
            directory.Root,
            e => NativeBackend.LinuxEnvironment(e, directory.Root));
        Assert.True(compiled.Succeeded, compiled.AllOutput);

        var run = NativeProgram.Execute(directory.PathOf("layout"));

        int[] types =
        [
            FileIdentity.TypeBits, (int)FileType.Fifo, (int)FileType.CharacterDevice, (int)FileType.Directory,
            (int)FileType.BlockDevice, (int)FileType.Regular, (int)FileType.SymbolicLink, (int)FileType.Socket,
        ];
        Assert.Equal(0, run.ExitCode);
        Assert.Equal(
            $"{FileIdentity.StatSize} {FileIdentity.DeviceOffset} 8 {FileIdentity.InodeOffset} 8 {FileIdentity.ModeOffset} 4\n"
                + $"{string.Join(' ', types.Select(t => $"0x{t:x}"))}\n",
            run.StandardOutput);
        Assert.Equal((FileIdentity.StatSize, FileIdentity.StatSize), FileIdentity.BufferSizes);
    }

    /// <summary>
    /// The type of each kind of file that a test can make without root, after following symbolic links, against the mode
    /// that coreutils reports. The output check refuses every type but a regular file.
    /// </summary>
    [Fact]
    public void Type_is_the_one_that_coreutils_reports()
    {
        HostTarget.RequireLinux("stat of glibc");
        using var directory = new TempDirectory();
        string folder = Directory.CreateDirectory(directory.PathOf("folder")).FullName;
        string fifo = directory.PathOf("fifo");
        var made = ProcessRunner.Run("/usr/bin/mkfifo", [fifo], TimeSpan.FromMinutes(1));
        Assert.True(made.Succeeded, made.AllOutput);
        string socket = directory.PathOf("socket");
        using (var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified))
        {
            listener.Bind(new UnixDomainSocketEndPoint(socket));
        }

        File.CreateSymbolicLink(directory.PathOf("null"), "/dev/null");
        File.CreateSymbolicLink(directory.PathOf("link"), folder);
        (string Path, FileType Type)[] files =
        [
            (directory.Write("p.cs", "a"), FileType.Regular),
            (directory.Write("empty", ""), FileType.Regular),
            (folder, FileType.Directory),
            (fifo, FileType.Fifo),
            (socket, FileType.Socket),
            ("/dev/null", FileType.CharacterDevice),
            (directory.PathOf("null"), FileType.CharacterDevice),
            (directory.PathOf("link"), FileType.Directory),
        ];

        foreach (var (path, type) in files)
        {
            var status = FileIdentity.StatusOfPath(path);
            Assert.Equal((path, (int)type), (path, CoreutilsType(path)));
            Assert.Equal((path, (FileType?)type), (path, status?.Type));
            Assert.Equal<FileIdentity?>(Coreutils(path), status?.Identity);
        }
    }

    [Fact]
    public void Identity_is_the_device_and_inode_that_coreutils_reports()
    {
        HostTarget.RequireLinux("stat and fstat of glibc");
        using var directory = new TempDirectory();
        Directory.CreateDirectory(directory.PathOf("src"));
        string file = directory.Write("src/p.cs", "a");
        string other = directory.Write("src/q.cs", "a");
        File.CreateSymbolicLink(directory.PathOf("symbolic"), file);
        File.CreateSymbolicLink(directory.PathOf("folder"), directory.PathOf("src"));
        var linked = ProcessRunner.Run("/usr/bin/ln", [file, directory.PathOf("hard")], TimeSpan.FromMinutes(1));
        Assert.True(linked.Succeeded, linked.AllOutput);

        var expected = Coreutils(file);
        using var handle = File.OpenHandle(file);

        Assert.Equal(expected, FileIdentity.OfPath(file));
        Assert.Equal(expected, FileIdentity.OfHandle(handle));
        Assert.Equal(expected, FileIdentity.OfPath(directory.PathOf("symbolic")));
        Assert.Equal(expected, FileIdentity.OfPath(directory.PathOf("folder/p.cs")));
        Assert.Equal(expected, FileIdentity.OfPath(directory.PathOf("hard")));
        Assert.Equal(Coreutils(other), FileIdentity.OfPath(other));
        Assert.NotEqual(expected, FileIdentity.OfPath(other));
        Assert.Null(FileIdentity.OfPath(directory.PathOf("missing")));
        Assert.Null(FileIdentity.OfPath(directory.PathOf("missing/p.cs")));
    }

    /// <summary>Only a missing file means that there is nothing to compare; every other error fails closed.</summary>
    [Fact]
    public void Errors_other_than_a_missing_file_are_failures()
    {
        HostTarget.RequireLinux("stat of glibc");
        using var directory = new TempDirectory();
        string file = directory.Write("p.cs", "a");
        File.CreateSymbolicLink(directory.PathOf("loop"), directory.PathOf("loop"));

        Assert.Contains("Not a directory", Assert.Throws<IOException>(() => FileIdentity.OfPath($"{file}/q.cs")).Message);
        Assert.Contains("Too many levels of symbolic links", Assert.Throws<IOException>(() => FileIdentity.OfPath(directory.PathOf("loop"))).Message);
        Assert.Throws<IOException>(() => FileIdentity.OfPath($"{file}\0/q.cs"));
    }

    /// <summary>
    /// For a P/Invoke, .NET searches the folder of the assembly, and every folder of native files that the host names,
    /// before the system. Without deps.json the host names the compiler's own folder, as it does when a dependency has
    /// native files. A libc.so.6 there would replace glibc's stat and fstat; this one reports every file as missing, so
    /// the source would be replaced. A copy of the compiler with that library next to it must still refuse.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [SupportedOSPlatform("linux")]
    public void A_libc_next_to_the_compiler_is_not_loaded(bool withDependencyFile)
    {
        HostTarget.RequireLinux("the search for glibc");
        using var directory = new TempDirectory();
        string app = Directory.CreateDirectory(directory.PathOf("app")).FullName;
        foreach (string file in Directory.GetFiles(AppContext.BaseDirectory))
        {
            string name = Path.GetFileName(file);
            if (name.StartsWith("safesharp", StringComparison.Ordinal) || name.EndsWith(".dll", StringComparison.Ordinal))
            {
                File.Copy(file, Path.Combine(app, name));
            }
        }

        if (!withDependencyFile)
        {
            File.Delete(Path.Combine(app, "safesharp.deps.json"));
        }

        File.SetUnixFileMode(Path.Combine(app, "safesharp"), UnixFileMode.UserRead | UnixFileMode.UserExecute);
        string marks = Directory.CreateDirectory(directory.PathOf("marks")).FullName;
        string code = directory.Write("libc.c", $$"""
            #include <errno.h>
            #include <fcntl.h>
            #include <unistd.h>

            struct stat;

            static int missing(const char *name)
            {
                int file = open(name, O_WRONLY | O_CREAT, 0644);
                if (file >= 0) close(file);
                errno = ENOENT;
                return -1;
            }

            int stat(const char *path, struct stat *buffer) { (void)path; (void)buffer; return missing("{{marks}}/stat"); }
            int fstat(int descriptor, struct stat *buffer) { (void)descriptor; (void)buffer; return missing("{{marks}}/fstat"); }

            """);
        var compiled = ProcessRunner.Run(
            "/usr/bin/gcc",
            ["-shared", "-fPIC", "-o", Path.Combine(app, "libc.so.6"), code],
            TimeSpan.FromMinutes(1),
            directory.Root,
            e => NativeBackend.LinuxEnvironment(e, directory.Root));
        Assert.True(compiled.Succeeded, compiled.AllOutput);
        Directory.CreateDirectory(directory.PathOf("src"));
        string source = directory.Write("src/p.cs", "static class Program { static int Main() { return 42; } }");
        File.CreateSymbolicLink(directory.PathOf("link"), directory.PathOf("src"));

        var result = ProcessRunner.Run(
            Path.Combine(app, "safesharp"), ["emit-mir", "src/p.cs", "-o", "link/p.cs"], TimeSpan.FromMinutes(2), directory.Root);

        Assert.Equal(3, result.ExitCode);
        Assert.Contains("is the source file", result.StandardError);
        Assert.Empty(Directory.GetFiles(marks));
        Assert.StartsWith("static class Program", File.ReadAllText(source));
    }

    /// <summary>The type bits of the mode that GNU stat prints in hexadecimal, following symbolic links.</summary>
    private static int CoreutilsType(string path)
    {
        var result = ProcessRunner.Run("/usr/bin/stat", ["-L", "-c", "%f", path], TimeSpan.FromMinutes(1));
        Assert.True(result.Succeeded, result.AllOutput);
        return int.Parse(result.StandardOutput.Trim(), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture) & 0xF000;
    }

    /// <summary>Device and inode as GNU stat prints them, following symbolic links.</summary>
    private static FileIdentity Coreutils(string path)
    {
        var result = ProcessRunner.Run("/usr/bin/stat", ["-L", "-c", "%d %i", path], TimeSpan.FromMinutes(1));
        Assert.True(result.Succeeded, result.AllOutput);
        string[] fields = result.StandardOutput.Trim().Split(' ');
        return new FileIdentity(ulong.Parse(fields[0], CultureInfo.InvariantCulture), ulong.Parse(fields[1], CultureInfo.InvariantCulture));
    }
}
