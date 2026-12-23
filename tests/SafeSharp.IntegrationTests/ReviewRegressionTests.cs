using System.IO.Pipes;
using System.Net.Sockets;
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
    /// The rename replaces a FIFO, a socket, a device or a link that the output path names, and fails on a folder
    /// (EISDIR). Run as root, a character device, a FIFO and /dev/null each became a regular file that held the output,
    /// and the command exited with 0 (found by the review of the merge of steps 4, 7 and 8 of ADR-0015). Every command
    /// that takes -o refuses a path whose existing file is not a regular file, after following symbolic links, before
    /// anything is written; the special file and the folder stay as they were.
    /// </summary>
    [Theory]
    [InlineData("emit-mir", "character device")]
    [InlineData("emit-llvm", "character device")]
    [InlineData("build", "character device")]
    [InlineData("emit-mir", "block device")]
    [InlineData("emit-llvm", "block device")]
    [InlineData("build", "block device")]
    [InlineData("emit-mir", "FIFO")]
    [InlineData("emit-llvm", "FIFO")]
    [InlineData("build", "FIFO")]
    [InlineData("emit-mir", "socket")]
    [InlineData("emit-llvm", "socket")]
    [InlineData("build", "socket")]
    [InlineData("emit-mir", "directory")]
    [InlineData("emit-llvm", "directory")]
    [InlineData("build", "directory")]
    [InlineData("emit-mir", "link to /dev/null")]
    [InlineData("emit-llvm", "link to /dev/null")]
    [InlineData("build", "link to /dev/null")]
    public void Linux_special_files_are_not_replaced(string command, string special)
    {
        HostTarget.RequireLinux("special files of Linux; Windows has Windows_devices_pipes_and_directories_are_not_outputs");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string output = directory.PathOf("out");
        string kind = MakeLinuxSpecialFile(special, output);
        string before = LinuxFileStatus(output);
        string[] entries = Entries(directory);

        var result = SafeSharpCli.Run(command, source, "-o", output);

        Assert.Equal(3, result.ExitCode);
        Assert.Equal($"error SS300: {NotRegularFile(output, kind)}", result.StandardError.Trim());
        Assert.Equal(before, LinuxFileStatus(output));
        Assert.Equal(entries, Entries(directory));
        Assert.Equal(Valid, File.ReadAllText(source));
    }

    /// <summary>A special file at the output path is refused before the output is produced, so nothing is written.</summary>
    [Fact]
    public void Linux_special_output_is_refused_before_it_is_produced()
    {
        HostTarget.RequireLinux("FIFOs on Linux");
        using var directory = new TempDirectory();
        using var source = File.OpenRead(directory.Write("p.cs", Valid));
        string output = directory.PathOf("out");
        MakeLinuxSpecialFile("FIFO", output);
        bool produced = false;

        var exception = Assert.Throws<IOException>(() => CliApplication.Publish(output, source, _ => produced = true));

        Assert.Equal(NotRegularFile(output, "a FIFO"), exception.Message);
        Assert.False(produced);
    }

    /// <summary>
    /// The type is checked again just before the rename, like the identity: here the FIFO appears while the output is
    /// produced. The temporary file is removed, and the FIFO stays.
    /// </summary>
    [Fact]
    public void Linux_output_type_is_checked_again_before_the_rename()
    {
        HostTarget.RequireLinux("FIFOs on Linux");
        using var directory = new TempDirectory();
        using var source = File.OpenRead(directory.Write("p.cs", Valid));
        string output = directory.PathOf("out");

        var exception = Assert.Throws<IOException>(() => CliApplication.Publish(output, source, path =>
        {
            File.WriteAllText(path, "output");
            MakeLinuxSpecialFile("FIFO", output);
        }));

        Assert.Equal(NotRegularFile(output, "a FIFO"), exception.Message);
        Assert.StartsWith("fifo ", LinuxFileStatus(output));
        Assert.Equal(["out", "p.cs"], Directory.GetFileSystemEntries(directory.Root).Select(Path.GetFileName).Order());
    }

    /// <summary>
    /// Windows never replaced these: next to a device or a pipe the temporary file cannot be created, and a file cannot
    /// be renamed over a folder. But the command failed with "Could not find file '\\.\NUL.&lt;guid&gt;.tmp'", with
    /// link.exe's LNK1104 for the same file, or with "Access to the path is denied." after the temporary file was written
    /// next to the folder. The rule of Linux now refuses them first, with a message about the path that was given.
    /// Devices and pipes are judged from the path alone: on Windows even reading the attributes of a named pipe connects
    /// to it, and this test's pipe must see no client. IPC$ is the share of a server's named pipes: the review of
    /// 2026-12-21 found that <c>\\localhost\IPC$\name</c> was not known from its spelling, and that the check for a folder
    /// connected to the pipe through the loopback of SMB.
    /// </summary>
    [Theory]
    [InlineData("emit-mir", "NUL")]
    [InlineData("emit-llvm", "NUL")]
    [InlineData("build", "NUL")]
    [InlineData("emit-mir", @"\\.\NUL")]
    [InlineData("emit-llvm", @"\\.\NUL")]
    [InlineData("build", @"\\.\NUL")]
    [InlineData("emit-mir", @"d\NUL")]
    [InlineData("emit-llvm", @"d\NUL")]
    [InlineData("build", @"d\NUL")]
    [InlineData("emit-mir", "pipe")]
    [InlineData("emit-llvm", "pipe")]
    [InlineData("build", "pipe")]
    [InlineData("emit-mir", "pipe over IPC$")]
    [InlineData("emit-llvm", "pipe over IPC$")]
    [InlineData("build", "pipe over IPC$")]
    [InlineData("emit-mir", "directory")]
    [InlineData("emit-llvm", "directory")]
    [InlineData("build", "directory")]
    [InlineData("emit-mir", @"out\")]
    public void Windows_devices_pipes_and_directories_are_not_outputs(string command, string special)
    {
        HostTarget.RequireWindows("devices and pipes of Windows; Linux has Linux_special_files_are_not_replaced");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        Directory.CreateDirectory(directory.PathOf("d"));
        Directory.CreateDirectory(directory.PathOf("out"));
        string pipeName = $"safesharp-test-{Guid.NewGuid():N}";
        using var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var (output, fullPath, kind) = special switch
        {
            "pipe" => ($@"\\.\pipe\{pipeName}", $@"\\.\pipe\{pipeName}", "a named pipe"),
            "pipe over IPC$" => ($@"\\localhost\IPC$\{pipeName}", $@"\\localhost\IPC$\{pipeName}", "a named pipe"),
            "directory" => (directory.PathOf("out"), directory.PathOf("out"), "a directory"),
            @"out\" => (special, directory.PathOf(special), "a directory"), // A folder that ends with a separator.
            _ => (special, @"\\.\NUL", "a device"), // Path.GetFullPath turns NUL, also in a folder, into \\.\NUL.
        };
        string[] entries = Entries(directory);

        var result = SafeSharpCli.RunIn(directory.Root, command, "p.cs", "-o", output);

        Assert.Equal(3, result.ExitCode);
        Assert.Equal($"error SS300: {NotRegularFile(fullPath, kind)}", result.StandardError.Trim());
        Assert.Equal(entries, Entries(directory));
        Assert.Equal(Valid, File.ReadAllText(source));
        WindowsFileSystem.AssertNoClientConnected(pipeName);
    }

    /// <summary>
    /// The file of a Unix domain socket on Windows is a reparse point with the tag IO_REPARSE_TAG_AF_UNIX. Tried on
    /// 2026-12-21: `emit-mir -o` replaced it with a regular file and exited with 0, and no client could connect afterwards.
    /// It is refused now, and the socket still accepts a client. The review of that day found the same for the reparse
    /// points that WSL makes for a FIFO, a character device and a block device on a Windows folder, which a container's
    /// bind mount also makes. A junction was refused before, because a file cannot be renamed over a folder, and it is
    /// refused now as the folder that its attributes say it is.
    /// </summary>
    [Theory]
    [InlineData("emit-mir", "socket")]
    [InlineData("emit-llvm", "socket")]
    [InlineData("build", "socket")]
    [InlineData("emit-mir", "WSL FIFO")]
    [InlineData("emit-llvm", "WSL FIFO")]
    [InlineData("build", "WSL FIFO")]
    [InlineData("emit-mir", "WSL character device")]
    [InlineData("emit-llvm", "WSL character device")]
    [InlineData("build", "WSL character device")]
    [InlineData("emit-mir", "WSL block device")]
    [InlineData("emit-llvm", "WSL block device")]
    [InlineData("build", "WSL block device")]
    [InlineData("emit-mir", "junction")]
    [InlineData("emit-llvm", "junction")]
    [InlineData("build", "junction")]
    public void Windows_special_reparse_points_are_not_outputs(string command, string special)
    {
        HostTarget.RequireWindows("reparse points of Windows; Linux has Linux_special_files_are_not_replaced");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string output = directory.PathOf("out");
        using var socket = special == "socket" ? ListeningSocket(output) : null;
        string kind = special switch
        {
            "socket" => "a socket",
            "WSL FIFO" => MakeTagged(WindowsFileSystem.LinuxFifo, "a FIFO"),
            "WSL character device" => MakeTagged(WindowsFileSystem.LinuxCharacterDevice, "a character device"),
            "WSL block device" => MakeTagged(WindowsFileSystem.LinuxBlockDevice, "a block device"),
            _ => MakeFolderJunction(),
        };
        var attributes = File.GetAttributes(output);
        string[] entries = Entries(directory);

        var result = SafeSharpCli.Run(command, source, "-o", output);

        Assert.Equal(3, result.ExitCode);
        Assert.Equal($"error SS300: {NotRegularFile(output, kind)}", result.StandardError.Trim());
        Assert.Equal(attributes, File.GetAttributes(output));
        Assert.Equal(entries, Entries(directory));
        Assert.Equal(Valid, File.ReadAllText(source));
        if (socket is not null)
        {
            using var client = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            client.Connect(new UnixDomainSocketEndPoint(output));
        }

        string MakeTagged(uint tag, string refusal)
        {
            WindowsFileSystem.MakeTaggedFile(output, tag);
            return refusal;
        }

        string MakeFolderJunction()
        {
            MakeJunction(output, Directory.CreateDirectory(directory.PathOf("folder")).FullName);
            return "a directory";
        }
    }

    /// <summary>
    /// A folder link can lead into the namespace of named pipes: a junction to <c>\??\pipe\</c>, which mklink refuses
    /// but FSCTL_SET_REPARSE_POINT makes without an administrator. The review of 2026-12-21 found that the check for a
    /// folder, <see cref="Directory.Exists(string?)"/>, connected to the pipe behind it, which the command before the
    /// check never did. The path is not known as a pipe, so the command still fails when it creates the temporary file,
    /// with the message of before, but nothing connects to the pipe.
    /// </summary>
    [Theory]
    [InlineData("emit-mir")]
    [InlineData("emit-llvm")]
    [InlineData("build")]
    public void Windows_output_through_a_junction_into_the_pipe_namespace_connects_to_nothing(string command)
    {
        HostTarget.RequireWindows("named pipes of Windows");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        WindowsFileSystem.MakeJunctionTo(directory.PathOf("pipes"), @"\??\pipe\");
        string pipeName = $"safesharp-test-{Guid.NewGuid():N}";
        using var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        string[] entries = TopEntries(); // Entries would list the pipes of the whole machine through the junction.

        var result = SafeSharpCli.RunIn(directory.Root, command, "p.cs", "-o", $@"pipes\{pipeName}");

        Assert.Equal(3, result.ExitCode);
        Assert.StartsWith("error SS300: ", result.StandardError, StringComparison.Ordinal);
        Assert.Equal(entries, TopEntries());
        Assert.Equal(Valid, File.ReadAllText(source));
        WindowsFileSystem.AssertNoClientConnected(pipeName);

        string[] TopEntries() =>
            [.. new DirectoryInfo(directory.Root).EnumerateFileSystemInfos().Select(e => $"{e.Name} -> {e.LinkTarget}").Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// A path below a volume that is named by its NT device, <c>\\?\GLOBALROOT\Device\HarddiskVolume3\...</c>, or by
    /// the DOS device of the same name, <c>\\.\HarddiskVolume3\...</c>, is a path on a file system like <c>C:\...</c>. The
    /// review of 2026-12-21 found both refused as "a device", although the rename works with them.
    /// </summary>
    [Theory]
    [InlineData("GLOBALROOT")]
    [InlineData("DOS device")]
    public void Windows_paths_below_a_volume_device_are_outputs(string spelling)
    {
        HostTarget.RequireWindows("volumes of Windows");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string drive = Path.GetPathRoot(directory.Root)![..2];
        string device = WindowsFileSystem.DeviceOf(drive);
        Assert.SkipUnless(
            device.StartsWith(@"\Device\HarddiskVolume", StringComparison.Ordinal),
            $"the temporary folder is on {device}, not on a volume of a disk");
        string below = directory.PathOf("out.mir")[2..];
        string dosDevice = device[@"\Device\".Length..];
        string output = spelling == "GLOBALROOT" ? $@"\\?\GLOBALROOT{device}{below}" : $@"\\.\{dosDevice}{below}";

        var result = SafeSharpCli.Run("emit-mir", source, "-o", output);

        Assert.True(result.ExitCode == 0, result.AllOutput);
        Assert.Contains("fn Program.Main", File.ReadAllText(directory.PathOf("out.mir")), StringComparison.Ordinal);
        Assert.Equal(["out.mir", "p.cs"], Directory.GetFileSystemEntries(directory.Root).Select(Path.GetFileName).Order());
    }

    /// <summary>
    /// An error of FindFirstFileExW other than a missing file fails closed, also on the command line. A colon in the
    /// name, the syntax of an alternate data stream, gives ERROR_INVALID_NAME (123). Before the check, the command
    /// failed with "The parameter is incorrect." and left an empty file behind, the file of the temporary stream: here
    /// <c>out</c>, or a file named <c>NUL</c>, which the review of 2026-12-21 found, or a stream of the source.
    /// </summary>
    [Theory]
    [InlineData("out:stream")]
    [InlineData("NUL:stream")]
    [InlineData("p.cs:stream")]
    public void Windows_output_path_that_cannot_be_checked_is_refused(string output)
    {
        HostTarget.RequireWindows("errors of FindFirstFileExW; Linux has Linux_output_path_that_cannot_be_checked_is_refused");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        string[] entries = Entries(directory);

        var result = SafeSharpCli.RunIn(directory.Root, "emit-mir", "p.cs", "-o", output);

        Assert.Equal(3, result.ExitCode);
        Assert.Equal(
            $"error SS300: cannot check '{directory.PathOf(output)}': {System.Runtime.InteropServices.Marshal.GetPInvokeErrorMessage(123)}",
            result.StandardError.Trim());
        Assert.Equal(entries, Entries(directory));
        Assert.Equal(Valid, File.ReadAllText(source));
    }

    /// <summary>
    /// The folder entry can only be read from a folder that the user may list. In a folder where the user may add files
    /// but not list them, the command wrote the output before the check read folder entries (7f97032); without the entry
    /// it cannot tell a regular file from the file of a socket, so it fails closed and names the right it needs. Found by
    /// the second review of 2026-12-21. On Linux, <c>stat</c> needs only the right to search the folder.
    /// </summary>
    [Fact]
    [SupportedOSPlatform("windows")]
    public void Windows_output_in_a_folder_that_cannot_be_listed_is_refused()
    {
        HostTarget.RequireWindows("access rights of Windows");
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Valid);
        var box = Directory.CreateDirectory(directory.PathOf("box"));
        var security = box.GetAccessControl();
        var denyListing = new System.Security.AccessControl.FileSystemAccessRule(
            System.Security.Principal.WindowsIdentity.GetCurrent().User!,
            System.Security.AccessControl.FileSystemRights.ListDirectory,
            System.Security.AccessControl.AccessControlType.Deny);
        security.AddAccessRule(denyListing);
        box.SetAccessControl(security);
        ProcessResult result;
        try
        {
            Assert.Throws<UnauthorizedAccessException>(() => box.GetFileSystemInfos());

            result = SafeSharpCli.RunIn(directory.Root, "emit-mir", "p.cs", "-o", @"box\out.mir");
        }
        finally
        {
            security.RemoveAccessRule(denyListing);
            box.SetAccessControl(security);
        }

        Assert.Equal(3, result.ExitCode);
        Assert.Equal(
            $"error SS300: cannot check '{Path.Combine(box.FullName, "out.mir")}': "
            + $"{System.Runtime.InteropServices.Marshal.GetPInvokeErrorMessage(5)} "
            + $"The check needs the right to list the folder '{box.FullName}'.",
            result.StandardError.Trim());
        Assert.Empty(box.GetFileSystemInfos());
        Assert.Equal(Valid, File.ReadAllText(source));
    }

    /// <summary>A device at the output path is refused before the output is produced, so nothing is written.</summary>
    [Fact]
    public void Windows_device_output_is_refused_before_it_is_produced()
    {
        HostTarget.RequireWindows("devices of Windows");
        using var directory = new TempDirectory();
        using var source = File.OpenRead(directory.Write("p.cs", Valid));
        bool produced = false;

        var exception = Assert.Throws<IOException>(() => CliApplication.Publish("NUL", source, _ => produced = true));

        Assert.Equal(NotRegularFile(@"\\.\NUL", "a device"), exception.Message);
        Assert.False(produced);
    }

    /// <summary>
    /// The path is checked again just before the rename on Windows too: here a folder appears while the output is
    /// produced. Without the second check, the rename failed with "Access to the path is denied.".
    /// </summary>
    [Fact]
    public void Windows_output_type_is_checked_again_before_the_rename()
    {
        HostTarget.RequireWindows("folders of Windows; Linux has Linux_output_type_is_checked_again_before_the_rename");
        using var directory = new TempDirectory();
        using var source = File.OpenRead(directory.Write("p.cs", Valid));
        string output = directory.PathOf("out");

        var exception = Assert.Throws<IOException>(() => CliApplication.Publish(output, source, path =>
        {
            File.WriteAllText(path, "output");
            Directory.CreateDirectory(output);
        }));

        Assert.Equal(NotRegularFile(output, "a directory"), exception.Message);
        Assert.Empty(Directory.GetFileSystemEntries(output));
        Assert.Equal(["out", "p.cs"], Directory.GetFileSystemEntries(directory.Root).Select(Path.GetFileName).Order());
    }

    /// <summary>
    /// Devices, named pipes and mailslots of Windows are known from the spelling of the full path alone, so that none is
    /// opened. Paths below a drive, a volume or a network share are left to the check of the folder entry. A volume may be
    /// named by its NT device below GLOBALROOT, or by the DOS device of the same name; any other path below GLOBALROOT is
    /// a device, also <c>Mup</c>, which reaches network shares and with them IPC$. Only text, so it runs on both hosts.
    /// </summary>
    [Theory]
    [InlineData(@"C:\x\p.exe", null)]
    [InlineData(@"\\?\C:\x\p.exe", null)]
    [InlineData(@"\\.\C:\x\p.exe", null)]
    [InlineData(@"//?/C:/x/p.exe", null)]
    [InlineData(@"\??\C:\x\p.exe", null)]
    [InlineData(@"\\?\C:\", null)]
    [InlineData(@"\\server\share\p.exe", null)]
    [InlineData(@"\\?\UNC\server\share\p.exe", null)]
    [InlineData(@"\\?\Volume{01234567-89ab-cdef-0123-456789abcdef}\p.exe", null)]
    [InlineData(@"\\server\pipes\p.exe", null)]
    [InlineData(@"\\server\C$\p.exe", null)]
    [InlineData(@"\\?\GLOBALROOT\Device\HarddiskVolume3\x\p.exe", null)]
    [InlineData(@"\\?\globalroot\device\harddiskvolume3\p.exe", null)]
    [InlineData(@"\??\GLOBALROOT\Device\HarddiskVolume3\p.exe", null)]
    [InlineData(@"\\?\GLOBALROOT\Device\HarddiskVolume3\", null)]
    [InlineData(@"\\?\HarddiskVolume3\x\p.exe", null)]
    [InlineData(@"\\.\HarddiskVolume12\p.exe", null)]
    [InlineData(@"\\.\NUL", "a device")]
    [InlineData(@"\\.\nul", "a device")]
    [InlineData(@"\\.\CON", "a device")]
    [InlineData(@"\\.\COM1", "a device")]
    [InlineData(@"\\?\C:", "a device")]
    [InlineData(@"\\.\PhysicalDrive0", "a device")]
    [InlineData(@"\\?\Volume{01234567-89ab-cdef-0123-456789abcdef}", "a device")]
    [InlineData(@"\\?\GLOBALROOT\Device\Null", "a device")]
    [InlineData(@"\\?\GLOBALROOT\Device\NamedPipe\p", "a device")]
    [InlineData(@"\\?\GLOBALROOT\Device\Mup\localhost\IPC$\p", "a device")]
    [InlineData(@"\\?\GLOBALROOT\Device\HarddiskVolume3", "a device")]
    [InlineData(@"\\?\GLOBALROOT\Device\HarddiskVolumeShadowCopy1\p.exe", "a device")]
    [InlineData(@"\\?\GLOBALROOT\HarddiskVolume3\p.exe", "a device")]
    [InlineData(@"\\?\HarddiskVolume3", "a device")]
    [InlineData(@"\\?\HarddiskVolume\p.exe", "a device")]
    [InlineData(@"\\?\HarddiskVolume3x\p.exe", "a device")]
    [InlineData(@"\??\NUL", "a device")]
    [InlineData(@"\\.\", "a device")]
    [InlineData(@"\\.\pipe\p", "a named pipe")]
    [InlineData(@"\\?\PIPE\p", "a named pipe")]
    [InlineData(@"//./pipe/p", "a named pipe")]
    [InlineData(@"\\server\pipe\p", "a named pipe")]
    [InlineData(@"\\.\UNC\server\Pipe\p", "a named pipe")]
    [InlineData(@"\\localhost\IPC$\p", "a named pipe")]
    [InlineData(@"\\server\ipc$\p", "a named pipe")]
    [InlineData(@"\\127.0.0.1\IPC$", "a named pipe")]
    [InlineData(@"\\?\UNC\localhost\IPC$\p", "a named pipe")]
    [InlineData(@"\\.\UNC\localhost\ipc$\p", "a named pipe")]
    [InlineData(@"\\.\mailslot\m", "a mailslot")]
    [InlineData(@"\\server\MAILSLOT\m", "a mailslot")]
    public void Windows_devices_and_pipes_are_known_from_the_path(string fullPath, string? kind) =>
        Assert.Equal(kind, OutputPath.WindowsDevice(fullPath));

    /// <summary>
    /// Which folder entries a rename must not replace. A folder, also a folder link or a junction; the file of a Unix
    /// socket; the files that WSL makes for a FIFO and for devices. Not a file link, nor the link of WSL
    /// (IO_REPARSE_TAG_LX_SYMLINK, 0xA000001D, which WSL gave a link on 2026-12-21), nor the reparse points that mark
    /// regular files, such as IO_REPARSE_TAG_CLOUD_6 of OneDrive and IO_REPARSE_TAG_WOF of compressed files. Only data,
    /// so it runs on both hosts.
    /// </summary>
    [Theory]
    [InlineData(FileAttributes.Archive, 0u, null)]
    [InlineData(FileAttributes.Normal, 0u, null)]
    [InlineData(FileAttributes.Directory, 0u, "a directory")]
    [InlineData(FileAttributes.Directory | FileAttributes.ReparsePoint, FileEntry.MountPoint, "a directory")]
    [InlineData(FileAttributes.Directory | FileAttributes.ReparsePoint, FileEntry.SymbolicLink, "a directory")]
    [InlineData(FileAttributes.Archive | FileAttributes.ReparsePoint, FileEntry.SymbolicLink, null)]
    [InlineData(FileAttributes.Archive | FileAttributes.ReparsePoint, FileEntry.UnixSocket, "a socket")]
    [InlineData(FileAttributes.Archive | FileAttributes.ReparsePoint, FileEntry.LinuxFifo, "a FIFO")]
    [InlineData(FileAttributes.Archive | FileAttributes.ReparsePoint, FileEntry.LinuxCharacterDevice, "a character device")]
    [InlineData(FileAttributes.Archive | FileAttributes.ReparsePoint, FileEntry.LinuxBlockDevice, "a block device")]
    [InlineData(FileAttributes.Archive | FileAttributes.ReparsePoint, 0xA000001Du, null)]
    [InlineData(FileAttributes.Archive | FileAttributes.ReparsePoint, 0x9000601Au, null)]
    [InlineData(FileAttributes.Archive | FileAttributes.ReparsePoint, 0x80000017u, null)]
    public void Windows_folder_entries_that_are_not_files_are_known(FileAttributes attributes, uint tag, string? kind) =>
        Assert.Equal(kind, OutputPath.WindowsKind(new FileEntry(attributes, tag)));

    [Fact]
    public void Windows_no_folder_entry_is_no_file() => Assert.Null(OutputPath.WindowsKind(null));

    /// <summary>
    /// A root has no entry in a folder, so it is judged as a folder that exists, and a separator at the end of a path is
    /// left out before its entry is read.
    /// </summary>
    [Fact]
    public void Windows_roots_and_paths_with_a_separator_at_the_end_are_judged()
    {
        HostTarget.RequireWindows("folders of Windows");
        using var directory = new TempDirectory();
        Directory.CreateDirectory(directory.PathOf("folder"));
        string file = directory.Write("p.cs", Valid);

        Assert.Equal("a directory", OutputPath.WindowsEntry(Path.GetPathRoot(directory.Root)!));
        Assert.Equal("a directory", OutputPath.WindowsEntry(directory.PathOf("folder") + @"\"));
        Assert.Null(OutputPath.WindowsEntry(file + @"\"));
        Assert.Null(OutputPath.WindowsEntry(directory.PathOf("missing") + @"\"));
    }

    /// <summary>The message for a device or a FIFO names '-o -', because /dev/stdout is one of them (ADR-0029, 2.9).</summary>
    private static string NotRegularFile(string fullPath, string kind) =>
        $"the output file '{fullPath}' is {kind}, not a regular file; -o must name a regular file or a path that does not exist"
        + (kind is "a directory" or "a socket" ? "" : "; emit-mir and emit-llvm write to standard output with '-o -'");

    /// <summary>
    /// A Unix domain socket that listens at <paramref name="path"/>. Its file exists while the socket is open; .NET
    /// deletes it when the socket is disposed.
    /// </summary>
    internal static Socket ListeningSocket(string path)
    {
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        socket.Bind(new UnixDomainSocketEndPoint(path));
        socket.Listen(1);
        return socket;
    }

    /// <summary>A junction at <paramref name="link"/> to the folder <paramref name="target"/>, which needs no administrator.</summary>
    internal static void MakeJunction(string link, string target)
    {
        var made = ProcessRunner.Run(
            Path.Combine(Environment.SystemDirectory, "cmd.exe"), ["/d", "/c", "mklink", "/J", link, target], TimeSpan.FromMinutes(1));
        Assert.True(made.Succeeded, made.AllOutput);
        Assert.True(File.GetAttributes(link).HasFlag(FileAttributes.ReparsePoint), $"{link} is no junction");
    }

    /// <summary>
    /// Makes a special file and returns what the refusal calls it. The character device has the numbers of /dev/null; the
    /// block device has 0:0, which no driver serves, so that a compiler that writes through the path as root does not
    /// write to a disk. mknod needs root (CAP_MKNOD), which the cloud VM and the local image have; elsewhere these cases are
    /// skipped. The symbolic link leads to the real /dev/null: a compiler without the check replaces only the link.
    /// </summary>
    internal static string MakeLinuxSpecialFile(string special, string path)
    {
        switch (special)
        {
            case "character device":
                Make("/usr/bin/mknod", path, "c", "1", "3");
                return "a character device";
            case "block device":
                Make("/usr/bin/mknod", path, "b", "0", "0");
                return "a block device";
            case "FIFO":
                Make("/usr/bin/mkfifo", path);
                return "a FIFO";
            case "socket":
                // .NET deletes the file of a Unix socket when the socket that bound it is disposed. So the file is bound
                // under another name and renamed; the deletion then finds nothing, and the file stays.
                using (var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified))
                {
                    socket.Bind(new UnixDomainSocketEndPoint($"{path}.bound"));
                    File.Move($"{path}.bound", path);
                }

                return "a socket";
            case "directory":
                Directory.CreateDirectory(path);
                return "a directory";
            case "link to /dev/null":
                File.CreateSymbolicLink(path, "/dev/null");
                return "a character device";
            default:
                throw new ArgumentOutOfRangeException(nameof(special), special, null);
        }

        static void Make(string program, string path, params string[] arguments)
        {
            var made = ProcessRunner.Run(program, [path, .. arguments], TimeSpan.FromMinutes(1));
            Assert.SkipWhen(
                !made.Succeeded && made.StandardError.Contains("Operation not permitted", StringComparison.Ordinal),
                "Linux as root only: mknod needs CAP_MKNOD");
            Assert.True(made.Succeeded, made.AllOutput);
        }
    }

    /// <summary>What GNU stat reports about the file itself and, after following symbolic links, about what it names.</summary>
    private static string LinuxFileStatus(string path)
    {
        const string format = "%F %d %i %t:%T %s";
        var own = ProcessRunner.Run("/usr/bin/stat", ["-c", format, path], TimeSpan.FromMinutes(1));
        var followed = ProcessRunner.Run("/usr/bin/stat", ["-L", "-c", format, path], TimeSpan.FromMinutes(1));
        Assert.True(own.Succeeded, own.AllOutput);
        Assert.True(followed.Succeeded, followed.AllOutput);
        return $"{own.StandardOutput.Trim()} -> {followed.StandardOutput.Trim()}";
    }

    /// <summary>
    /// From the review of step 9 of ADR-0015 (1dcca0c), kept when the hardening of the output path was merged, with its
    /// messages: rename(2) replaces a FIFO, a socket, a device or a link that the path names, and fails on a folder
    /// (EISDIR). As root, -o /dev/null would replace the device with a regular file. Only a regular file or nothing may be
    /// replaced. Unlike <see cref="Linux_special_files_are_not_replaced"/>, the output is a path relative to the working
    /// folder, and the socket is still bound: a FIFO, a socket, a folder, and a link to /dev/null, which stat follows to
    /// the character device. stat follows links, so a link to a regular file is still replaced as a link: also
    /// /dev/stdout, if the standard output is a regular file, see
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
        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        switch (kind)
        {
            case "fifo":
                var made = ProcessRunner.Run("/usr/bin/mkfifo", [output], TimeSpan.FromMinutes(1));
                Assert.True(made.Succeeded, made.AllOutput);
                break;
            case "socket":
                socket.Bind(new UnixDomainSocketEndPoint(output));
                break;
            case "folder":
                Directory.CreateDirectory(output);
                break;
            default:
                File.CreateSymbolicLink(output, "/dev/null");
                break;
        }

        string[] before = Entries(directory);
        string type = StatFileType(output);
        string refused = kind switch
        {
            "fifo" => "a FIFO",
            "socket" => "a socket",
            "folder" => "a directory",
            _ => "a character device",
        };

        var result = SafeSharpCli.RunIn(directory.Root, command, "p.cs", "-o", kind);

        Assert.Equal(3, result.ExitCode);
        Assert.Equal($"error SS300: {NotRegularFile(output, refused)}", result.StandardError.Trim());
        Assert.Equal(Valid, File.ReadAllText(source));
        Assert.Equal(before, Entries(directory));
        Assert.Equal(type, StatFileType(output));
    }

    /// <summary>
    /// The path is checked again just before the rename: here it becomes a FIFO or a folder while the output is produced
    /// (from the review of step 9; <see cref="Linux_output_type_is_checked_again_before_the_rename"/> has the FIFO alone).
    /// </summary>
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

        Assert.Equal(NotRegularFile(output, kind == "fifo" ? "a FIFO" : "a directory"), exception.Message);
        Assert.Equal(kind == "fifo" ? "fifo" : "directory", StatFileType(output));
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
    private static string StatFileType(string path)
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
