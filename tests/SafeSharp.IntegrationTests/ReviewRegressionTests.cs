using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using SafeSharp.Backend.LLVM;
using SafeSharp.Cli;

namespace SafeSharp.IntegrationTests;

/// <summary>Counterexamples and test gaps found by the independent M1 review.</summary>
public class ReviewRegressionTests
{
    private const string Valid = ReviewAssert.Valid;

    [Theory]
    [InlineData("libcmt.lib")]
    [InlineData("libucrt.lib")]
    [InlineData("libvcruntime.lib")]
    [InlineData("kernel32.lib")]
    public void Libraries_in_the_current_directory_are_not_linked(string library)
    {
        HostTarget.RequireWindows("libraries of link.exe; Linux_files_in_the_current_directory_are_not_linked plants those of gcc");
        using var directory = new TempDirectory();
        directory.Write("p.cs", Valid);
        directory.Write(library, "not a library");

        var result = SafeSharpCli.RunIn(directory.Root, "build", "p.cs", "-o", "p.exe");

        Assert.True(result.Succeeded, result.AllOutput);
        Assert.Equal(42, NativeProgram.Execute(directory.PathOf("p.exe")).ExitCode);
    }

    /// <summary>
    /// The names that -lc, -lm and a PIE look for. Unlike link.exe, gcc and ld never search the current directory by
    /// themselves; only an option or a variable leads them there. GCC_EXEC_PREFIX=./ makes gcc take the start files and
    /// both libraries from it (gcc -print-file-name, ADR-0015), so the variables name the current directory too. A tool
    /// that inherited them would fail or link the planted file; CliTests checks the same variables with absolute folders.
    /// </summary>
    [Theory]
    [InlineData("libc.so")]
    [InlineData("libc.a")]
    [InlineData("libm.so")]
    [InlineData("Scrt1.o")]
    [InlineData("crti.o")]
    [InlineData("crtn.o")]
    [InlineData("crtbeginS.o")]
    public void Linux_files_in_the_current_directory_are_not_linked(string file)
    {
        HostTarget.RequireLinux("libraries and start files of gcc; Windows has Libraries_in_the_current_directory_are_not_linked");
        using var directory = new TempDirectory();
        directory.Write("p.cs", Valid);
        directory.Write(file, "not a library");

        var result = SafeSharpCli.RunIn(
            directory.Root,
            e =>
            {
                e["LIBRARY_PATH"] = e["COMPILER_PATH"] = ".";
                e["GCC_EXEC_PREFIX"] = "./";
            },
            "build", "p.cs", "-o", "p");

        Assert.True(result.Succeeded, result.AllOutput);
        Assert.Equal(42, NativeProgram.Execute(directory.PathOf("p")).ExitCode);
        GateTests.AssertLinuxExecutable(directory.PathOf("p"));
    }

    [Theory]
    [InlineData("build", "p.cs", "-o", "")]
    [InlineData("build", "", "-o", "p.exe")]
    [InlineData("check", "")]
    public void Empty_paths_are_invalid_usage(params string[] arguments)
    {
        var result = SafeSharpCli.Run(arguments);

        Assert.Equal(2, result.ExitCode);
        Assert.StartsWith("safesharp: ", result.StandardError);
    }

    [Fact]
    public void Source_cannot_be_overwritten_through_an_equivalent_path()
    {
        HostTarget.RequireWindows(@"the \\?\ spelling of a path; Linux has Linux_source_cannot_be_overwritten_through_a_link");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);

        var result = SafeSharpCli.Run("emit-mir", source, "-o", $@"\\?\{source}");

        Assert.Equal(3, result.ExitCode);
        Assert.Equal(Valid, File.ReadAllText(source));
        Assert.Single(Directory.GetFileSystemEntries(directory.Root));
    }

    /// <summary>
    /// Path.GetFullPath removes "." and ".." from a path without asking the file system, and the rename uses the result.
    /// These spellings are therefore refused by the command line before the source is opened, with the status of invalid
    /// usage, on both hosts. ADR-0015 expected 3; see its section on step 7.
    /// </summary>
    [Theory]
    [InlineData("emit-mir", "./p.cs")]
    [InlineData("emit-mir", "d/../p.cs")]
    [InlineData("emit-llvm", "./p.cs")]
    [InlineData("build", "d/../p.cs")]
    public void Source_spellings_with_dots_are_refused_by_the_command_line(string command, string output)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        Directory.CreateDirectory(directory.PathOf("d"));

        var result = SafeSharpCli.RunIn(directory.Root, command, "p.cs", "-o", output);

        Assert.Equal(2, result.ExitCode);
        Assert.StartsWith("safesharp: the output file would overwrite the source file", result.StandardError);
        Assert.Equal(Valid, File.ReadAllText(source));
        Assert.Equal(2, Directory.GetFileSystemEntries(directory.Root).Length);
    }

    /// <summary>
    /// rename(2) replaces whatever the path names, also an open file. A symbolic link to the source's folder reaches the
    /// source itself; a symbolic link to the source and a hard link are only replaced as links, but ADR-0015 refuses them
    /// as well. Only the identity check sees them: the command line compares paths, and these paths differ.
    /// </summary>
    [Theory]
    [InlineData("emit-mir", "folder")]
    [InlineData("emit-llvm", "folder")]
    [InlineData("build", "folder")]
    [InlineData("emit-mir", "symbolic")]
    [InlineData("emit-llvm", "symbolic")]
    [InlineData("build", "symbolic")]
    [InlineData("emit-mir", "hard")]
    [InlineData("emit-llvm", "hard")]
    [InlineData("build", "hard")]
    public void Linux_source_cannot_be_overwritten_through_a_link(string command, string link)
    {
        HostTarget.RequireLinux(@"links on Linux; Windows has Source_cannot_be_overwritten_through_an_equivalent_path");
        using var directory = new TempDirectory();
        Directory.CreateDirectory(directory.PathOf("src"));
        string source = directory.Write("src/p.cs", Valid);
        string output = link switch
        {
            "folder" => "link/p.cs",
            "symbolic" => "src/s.cs",
            _ => "src/h.cs",
        };
        switch (link)
        {
            case "folder":
                File.CreateSymbolicLink(directory.PathOf("link"), directory.PathOf("src"));
                break;
            case "symbolic":
                File.CreateSymbolicLink(directory.PathOf("src/s.cs"), "p.cs");
                break;
            default:
                var linked = ProcessRunner.Run("/usr/bin/ln", [source, directory.PathOf("src/h.cs")], TimeSpan.FromMinutes(1));
                Assert.True(linked.Succeeded, linked.AllOutput);
                break;
        }

        string[] before = Entries(directory);

        var result = SafeSharpCli.RunIn(directory.Root, command, "src/p.cs", "-o", output);

        Assert.Equal(3, result.ExitCode);
        Assert.Matches($"^error SS300: the output file '/[^']*/{Regex.Escape(output)}' is the source file$", result.StandardError.Trim());
        Assert.Equal(Valid, File.ReadAllText(source));
        Assert.Equal(Valid, File.ReadAllText(directory.PathOf(output)));
        Assert.Equal(before, Entries(directory));
        Assert.Equal(link == "symbolic", new FileInfo(directory.PathOf(output)).LinkTarget is not null);
    }

    /// <summary>
    /// The path is checked again just before the rename: here it names nothing at first, and the link to the source's
    /// folder appears while the output is produced. A change after the second check is not detected.
    /// </summary>
    [Fact]
    public void Linux_output_path_is_checked_again_before_the_rename()
    {
        HostTarget.RequireLinux("links on Linux");
        using var directory = new TempDirectory();
        Directory.CreateDirectory(directory.PathOf("src"));
        string sourcePath = directory.Write("src/p.cs", Valid);
        using var source = File.OpenRead(sourcePath);

        var exception = Assert.Throws<IOException>(() => CliApplication.Publish(directory.PathOf("link/p.cs"), source, path =>
        {
            File.CreateSymbolicLink(directory.PathOf("link"), directory.PathOf("src"));
            File.WriteAllText(path, "output");
        }));

        Assert.Equal($"the output file '{directory.PathOf("link/p.cs")}' is the source file", exception.Message);
        Assert.Equal(Valid, File.ReadAllText(sourcePath));
        Assert.Equal(["p.cs"], Directory.GetFileSystemEntries(directory.PathOf("src")).Select(Path.GetFileName));
    }

    /// <summary>
    /// An editor that saves by rename puts a new file at the source's path while the compiler runs. The open source is
    /// then another file, but the path through the link names the new one, which the rename would destroy.
    /// </summary>
    [Fact]
    public void Linux_output_is_not_the_file_that_the_source_path_names_now()
    {
        HostTarget.RequireLinux("links on Linux");
        using var directory = new TempDirectory();
        Directory.CreateDirectory(directory.PathOf("src"));
        string sourcePath = directory.Write("src/p.cs", Valid);
        File.CreateSymbolicLink(directory.PathOf("link"), directory.PathOf("src"));
        using var source = File.OpenRead(sourcePath);
        File.Move(directory.Write("src/saved.cs", "saved"), sourcePath, overwrite: true);

        var exception = Assert.Throws<IOException>(() => CliApplication.Publish(directory.PathOf("link/p.cs"), source, path => File.WriteAllText(path, "output")));

        Assert.Equal($"the output file '{directory.PathOf("link/p.cs")}' is the source file", exception.Message);
        Assert.Equal("saved", File.ReadAllText(sourcePath));
    }

    /// <summary>The source was moved away after it was opened: its path names another file, but the open file is still the source.</summary>
    [Fact]
    public void Linux_output_is_not_the_open_source_after_it_moved()
    {
        HostTarget.RequireLinux("links on Linux");
        using var directory = new TempDirectory();
        Directory.CreateDirectory(directory.PathOf("src"));
        string sourcePath = directory.Write("src/p.cs", Valid);
        File.CreateSymbolicLink(directory.PathOf("link"), directory.PathOf("src"));
        using var source = File.OpenRead(sourcePath);
        File.Move(sourcePath, directory.PathOf("src/q.cs"));
        directory.Write("src/p.cs", "another file");

        var exception = Assert.Throws<IOException>(() => CliApplication.Publish(directory.PathOf("link/q.cs"), source, path => File.WriteAllText(path, "output")));

        Assert.Equal($"the output file '{directory.PathOf("link/q.cs")}' is the source file", exception.Message);
        Assert.Equal(Valid, File.ReadAllText(directory.PathOf("src/q.cs")));
    }

    /// <summary>A path that already names the source is refused before the output is produced, so no work is done.</summary>
    [Fact]
    public void Linux_output_that_is_the_source_is_refused_before_it_is_produced()
    {
        HostTarget.RequireLinux("links on Linux");
        using var directory = new TempDirectory();
        Directory.CreateDirectory(directory.PathOf("src"));
        string sourcePath = directory.Write("src/p.cs", Valid);
        File.CreateSymbolicLink(directory.PathOf("link"), directory.PathOf("src"));
        using var source = File.OpenRead(sourcePath);
        bool produced = false;

        Assert.Throws<IOException>(() => CliApplication.Publish(directory.PathOf("link/p.cs"), source, path => produced = true));

        Assert.False(produced);
    }

    /// <summary>
    /// Every error of stat other than a missing file fails closed, also on the command line. A symbolic link to itself
    /// gives ELOOP (40); the rename would only have replaced the link, but the check cannot tell.
    /// </summary>
    [Fact]
    public void Linux_output_path_that_cannot_be_checked_is_refused()
    {
        HostTarget.RequireLinux("errors of stat");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        File.CreateSymbolicLink(directory.PathOf("loop"), "loop");

        var result = SafeSharpCli.RunIn(directory.Root, "emit-mir", "p.cs", "-o", "loop");

        Assert.Equal(3, result.ExitCode);
        Assert.Equal(
            $"error SS300: cannot check '{directory.PathOf("loop")}': {System.Runtime.InteropServices.Marshal.GetPInvokeErrorMessage(40)}",
            result.StandardError.Trim());
        Assert.Equal(Valid, File.ReadAllText(source));
        Assert.Equal("loop", new FileInfo(directory.PathOf("loop")).LinkTarget);
    }

    /// <summary>The identity check refuses only the source: another file in the linked folder is written as usual.</summary>
    [Fact]
    public void Linux_output_through_a_link_to_the_source_folder_is_written()
    {
        HostTarget.RequireLinux("links on Linux");
        using var directory = new TempDirectory();
        Directory.CreateDirectory(directory.PathOf("src"));
        string source = directory.Write("src/p.cs", Valid);
        File.CreateSymbolicLink(directory.PathOf("link"), directory.PathOf("src"));

        var result = SafeSharpCli.RunIn(directory.Root, "emit-mir", "src/p.cs", "-o", "link/p.mir");

        Assert.True(result.Succeeded, result.AllOutput);
        Assert.Equal(Valid, File.ReadAllText(source));
        Assert.StartsWith("fn ", File.ReadAllText(directory.PathOf("src/p.mir")));
        Assert.Equal(["p.cs", "p.mir"], Directory.GetFileSystemEntries(directory.PathOf("src")).Select(Path.GetFileName).Order());
    }

    /// <summary>
    /// rename(2) replaces a FIFO, a socket, a device or a link that the path names, and fails on a folder. As root,
    /// -o /dev/null would replace the device with a regular file. Only a regular file or nothing may be replaced. Here a
    /// FIFO, a socket, a folder (refused with the same message before anything is produced), and a link to /dev/null,
    /// which the rename would replace as a link, without harm to /dev/null. stat follows links, so a link to a regular
    /// file is still
    /// replaced as a link: also /dev/stdout, if the standard output is a regular file, see
    /// <see cref="Linux_output_that_is_a_link_to_a_regular_file_is_replaced_as_a_link"/>.
    /// </summary>
    [Theory]
    [InlineData("emit-mir", "fifo")]
    [InlineData("emit-llvm", "fifo")]
    [InlineData("build", "fifo")]
    [InlineData("emit-mir", "socket")]
    [InlineData("build", "socket")]
    [InlineData("emit-mir", "folder")]
    [InlineData("emit-llvm", "device")]
    [InlineData("build", "device")]
    public void Linux_output_that_is_not_a_regular_file_is_refused(string command, string kind)
    {
        HostTarget.RequireLinux("FIFOs, sockets and devices on Linux");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string output = directory.PathOf(kind);
        using var socket = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.Unix, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Unspecified);
        switch (kind)
        {
            case "fifo":
                var made = ProcessRunner.Run("/usr/bin/mkfifo", [output], TimeSpan.FromMinutes(1));
                Assert.True(made.Succeeded, made.AllOutput);
                break;
            case "socket":
                socket.Bind(new System.Net.Sockets.UnixDomainSocketEndPoint(output));
                break;
            case "folder":
                Directory.CreateDirectory(output);
                break;
            default:
                File.CreateSymbolicLink(output, "/dev/null");
                break;
        }

        string[] before = Entries(directory);
        string type = FileType(output);

        var result = SafeSharpCli.RunIn(directory.Root, command, "p.cs", "-o", kind);

        Assert.Equal(3, result.ExitCode);
        Assert.Equal($"error SS300: the output file '{output}' exists and is not a regular file", result.StandardError.Trim());
        Assert.Equal(Valid, File.ReadAllText(source));
        Assert.Equal(before, Entries(directory));
        Assert.Equal(type, FileType(output));
    }

    /// <summary>The path is checked again just before the rename: here it becomes a FIFO or a folder while the output is produced.</summary>
    [Theory]
    [InlineData("fifo")]
    [InlineData("folder")]
    public void Linux_output_path_that_becomes_a_special_file_is_refused_before_the_rename(string kind)
    {
        HostTarget.RequireLinux("FIFOs on Linux");
        using var directory = new TempDirectory();
        string sourcePath = directory.Write("p.cs", Valid);
        string output = directory.PathOf("out");
        using var source = File.OpenRead(sourcePath);

        var exception = Assert.Throws<IOException>(() => CliApplication.Publish(output, source, path =>
        {
            File.WriteAllText(path, "output");
            if (kind == "fifo")
            {
                var made = ProcessRunner.Run("/usr/bin/mkfifo", [output], TimeSpan.FromMinutes(1));
                Assert.True(made.Succeeded, made.AllOutput);
            }
            else
            {
                Directory.CreateDirectory(output);
            }
        }));

        Assert.Equal($"the output file '{output}' exists and is not a regular file", exception.Message);
        Assert.Equal(kind == "fifo" ? "fifo" : "directory", FileType(output));
        Assert.Equal(["out", "p.cs"], Directory.GetFileSystemEntries(directory.Root).Select(Path.GetFileName).Order());
    }

    /// <summary>
    /// A link to a regular file that is not the source is written as before: the rename replaces the link, and its target
    /// stays as it was. The type of the output is that of the file the link names.
    /// </summary>
    [Fact]
    public void Linux_output_that_is_a_link_to_a_regular_file_is_replaced_as_a_link()
    {
        HostTarget.RequireLinux("links on Linux");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string target = directory.Write("target.mir", "target");
        File.CreateSymbolicLink(directory.PathOf("link.mir"), target);

        var result = SafeSharpCli.RunIn(directory.Root, "emit-mir", "p.cs", "-o", "link.mir");

        Assert.True(result.Succeeded, result.AllOutput);
        Assert.Equal(("target", Valid), (File.ReadAllText(target), File.ReadAllText(source)));
        Assert.Null(new FileInfo(directory.PathOf("link.mir")).LinkTarget);
        Assert.StartsWith("fn ", File.ReadAllText(directory.PathOf("link.mir")));
    }

    /// <summary>The type of a file as stat(1) names it, without following a link.</summary>
    private static string FileType(string path)
    {
        var stat = ProcessRunner.Run("/usr/bin/stat", ["-c", "%F", path], TimeSpan.FromMinutes(1));
        Assert.True(stat.Succeeded, stat.AllOutput);
        return stat.StandardOutput.Trim();
    }

    /// <summary>Every file and folder below the directory, without following links, with the target of each link.</summary>
    private static string[] Entries(TempDirectory directory) =>
        [.. new DirectoryInfo(directory.Root)
            .EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 })
            .Select(e => $"{Path.GetRelativePath(directory.Root, e.FullName)} -> {e.LinkTarget}")
            .Order(StringComparer.Ordinal)];

    [Fact]
    public void Unusable_tools_are_toolchain_errors()
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        directory.Write(HostTarget.Executable("opt"), "not a program");
        directory.Write(HostTarget.Executable("llc"), "not a program");

        var result = SafeSharpCli.Run(e => e[NativeToolchain.LlvmVariable] = directory.Root, "build", source, "-o", directory.PathOf("p.exe"));

        Assert.Equal(3, result.ExitCode);
        Assert.Contains("error SS300:", result.StandardError);
    }

    /// <summary>
    /// The test above writes files without the executable bit on Linux, and checks only the code. Here the reason must be
    /// that the tool cannot run, also for a text file that may be executed: it has no #! line, so execve refuses it.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [SupportedOSPlatform("linux")]
    public void Linux_tools_that_are_text_files_are_toolchain_errors(bool executable)
    {
        HostTarget.RequireLinux("the executable bit; Unusable_tools_are_toolchain_errors runs on both hosts");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string llvm = Directory.CreateDirectory(directory.PathOf("llvm")).FullName;
        foreach (string tool in new[] { "opt", "llc" })
        {
            directory.Write($"llvm/{tool}", "not a program");
            File.SetUnixFileMode(
                directory.PathOf($"llvm/{tool}"),
                UnixFileMode.UserRead | UnixFileMode.UserWrite | (executable ? UnixFileMode.UserExecute : UnixFileMode.None));
        }

        var result = SafeSharpCli.Run(e => e[NativeToolchain.LlvmVariable] = llvm, "build", source, "-o", directory.PathOf("p"));

        // execve fails with ENOEXEC (8) for a file that may be executed but is not a program, and with EACCES (13) else.
        string reason = System.Runtime.InteropServices.Marshal.GetPInvokeErrorMessage(executable ? 8 : 13);
        Assert.Equal(3, result.ExitCode);
        Assert.Contains($"error SS300: {NativeToolchain.LlvmVariable}: '{llvm}/opt' cannot be run: ", result.StandardError);
        Assert.EndsWith(reason, result.StandardError.Trim());
        Assert.False(File.Exists(directory.PathOf("p")));
    }

    /// <summary>The shell ends at once, and a child in the background keeps its output open.</summary>
    [Fact]
    public void Processes_that_leave_their_output_open_are_bounded_by_the_timeout()
    {
        var (shell, arguments) = HostTarget.Shell(HostTarget.IsWindows ? "start /b ping -n 90 127.0.0.1" : "sleep 90 &");
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var result = ProcessRunner.Run(shell, arguments, TimeSpan.FromSeconds(2));

        Assert.True(result.TimedOut);
        Assert.InRange(clock.Elapsed, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
    }

    /// <summary>
    /// 2^31 * 1000 iterations finish only if the optimizer replaces the loops with their result. The program writes the
    /// result, -1000, because a Linux exit status has only 8 bits (ADR-0015).
    /// </summary>
    [Fact]
    public void Optimization_level_3_runs_the_optimizer()
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", """
            using System;
            static class Program
            {
                static int Main()
                {
                    int total = 0;
                    int outer = 0;
                    while (outer < 1000)
                    {
                        int inner = 0;
                        while (inner < 2147483647) { inner = inner + 1; total = total + 1; }
                        outer = outer + 1;
                    }
                    Console.WriteLine(total);
                    return 0;
                }
            }
            """);

        var run = NativeProgram.Execute(SafeSharpCli.Build(source, directory.PathOf("p.exe"), 3));

        Assert.Equal((0, $"{unchecked(int.MaxValue * 1000)}{HostTarget.LineEnd}", ""), (run.ExitCode, run.StandardOutput, run.StandardError));
    }

    [Fact]
    public void Builds_leave_no_temporary_files()
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string temporary = Directory.CreateDirectory(directory.PathOf("temp")).FullName;

        // .NET on Linux and gcc only read TMPDIR.
        var result = HostTarget.IsWindows
            ? SafeSharpCli.Run(e => e["TMP"] = e["TEMP"] = temporary, "build", source, "-o", directory.PathOf("p.exe"), "--opt", "3")
            : SafeSharpCli.Run(e => e["TMPDIR"] = temporary, "build", source, "-o", directory.PathOf("p"), "--opt", "3");

        Assert.True(result.Succeeded, result.AllOutput);
        Assert.Empty(Directory.GetFileSystemEntries(temporary));
    }

    [Fact]
    public void A_failure_after_partial_output_publishes_nothing()
    {
        using var directory = new TempDirectory();
        using var source = File.OpenRead(directory.Write("p.cs", Valid));
        string output = directory.Write("p.exe", "previous");

        Assert.Throws<ToolchainException>(() => CliApplication.Publish(output, source, path =>
        {
            File.WriteAllText(path, "partial");
            throw new ToolchainException("failed");
        }));

        Assert.Equal("previous", File.ReadAllText(output));
        Assert.Equal(2, Directory.GetFileSystemEntries(directory.Root).Length);
    }
}
