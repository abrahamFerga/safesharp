using System.Text;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>Files, as specified in ADR-0036: the same program does the same with the same folder on .NET and natively.</summary>
public class FileTests
{
    /// <summary>Every line of the input is a command and a path.</summary>
    private const string Tool = """
        using System;
        using SafeSharp;

        static class Program
        {
            static bool Save(string path, int size)
            {
                using var file = FileWriter.Create(path, out var error);
                if (file == null)
                {
                    Console.WriteLine($"  not created: {(int)error}");
                    return false;
                }

                var bytes = new byte[size + 2];
                for (int i = 0; i < bytes.Length; i++)
                {
                    bytes[i] = (byte)(i * 7);
                }

                return file.Write(in bytes, 1, size / 2, out error) && file.Write(in bytes, 1 + size / 2, size - size / 2, out error)
                    && file.Write(in bytes, size, 0, out error);
            }

            static void Show(string path)
            {
                using (var file = FileReader.Open(path, out var error))
                {
                    if (file == null)
                    {
                        Console.WriteLine($"  not opened: {(int)error}");
                        return;
                    }

                    var buffer = new byte[1000];
                    ulong sum = 0;
                    int total = 0;
                    int received = file.Read(ref buffer, 3, 997, out error);
                    while (received > 0 && total < 100000)
                    {
                        total += received;
                        for (int i = 3; i < 3 + received; i++)
                        {
                            sum = sum * 31 + buffer[i];
                        }

                        received = file.Read(ref buffer, 3, 997, out error);
                    }

                    Console.WriteLine($"  {total} {sum} {file.Read(ref buffer, 1000, 0, out _)} {(int)error}");
                }
            }

            static FileReader? Pass(string path, bool give)
            {
                if (give)
                {
                    return FileReader.Open(path, out _);
                }

                var file = FileReader.Open(path, out _);
                return file;
            }

            static int First(in FileReader file)
            {
                var one = new byte[1];
                return file.Read(ref one, 0, 1, out _) == 1 ? one[0] : -1;
            }

            // Every way out of a block. If one of them left a file open, the system would soon refuse to open more.
            static int Leave(string path, int way)
            {
                for (int i = 0; ; i++)
                {
                    using var outer = Pass(path, way % 2 == 0);
                    if (outer == null)
                    {
                        return -1;
                    }

                    if (i == 1)
                    {
                        break;
                    }

                    using (var inner = FileReader.Open(path, out _))
                    using (var last = FileReader.Open("missing", out _))
                    {
                        switch (way)
                        {
                            case 0:
                                return inner == null ? -2 : First(in inner);
                            case 1:
                                continue;
                            case 2:
                                break;
                            default:
                                if (last == null)
                                {
                                    return First(in outer);
                                }

                                break;
                        }
                    }

                    if (way == 2)
                    {
                        return 1000;
                    }
                }

                return 2000;
            }

            static int Main()
            {
                for (string? line = Console.ReadLine(); line != null; line = Console.ReadLine())
                {
                    Console.WriteLine(line);
                    string path = line.Substring(1);
                    switch (line[0])
                    {
                        case 'w':
                            Console.WriteLine($"  {Save(path, path.Length)}");
                            break;
                        case 'W':
                            Console.WriteLine($"  {Save(path, 300000)}");
                            break;
                        case 'r':
                            Show(path);
                            break;
                        case '0':
                            Console.WriteLine($"  {Save("a" + new string('\0', 1) + path, 1)}");
                            break;
                        default:
                            int sum = 0;
                            for (int i = 0; i < 6000; i++)
                            {
                                sum += Leave(path, i % 4);
                            }

                            Console.WriteLine($"  {sum}");
                            break;
                    }
                }

                return 0;
            }
        }
        """;

    private static readonly string[] Commands =
    [
        "rfile", "rmissing", "rfolder", "rfolder/", "rfile/", "rfile/x", "rnofolder/file", "rfolder/inside", "r./file", "r.//folder/./inside",
        "rfolder/../file", "rfolder/../folder/inside", "r", "r.", "r..", "r./", "ré🙂", "r'a b'", "0x",
        "wnew", "rnew", "wfile", "rfile", "Wlarge", "rlarge", "wlarge", "rlarge", "wfolder", "wnofolder/file", "wfolder/new", "rfolder/new",
        "wfolder/../up", "rup", "w", "w.", "wé🙂", "ré🙂", "w.hidden", "w...a", "wfolder/a..b", "rfolder/a..b", "xfile",
    ];

    [Fact]
    public void Files_behave_as_on_dotnet()
    {
        string linux = "rlink/../file\nrnofolder/../file\nrlink/inside\nwlink/new\nrdangling\nwdangling/x\nrloop\nwloop\nrdangling/../folder/inside\n"
            + "w../../../../../../../../../../../../../../../../../../../../dev/null\nr/../dev/null\nw/dev/full\nr/dev/full\nw/dev/null\nwa\\b\nra\\b\n"
            + $"w{new string('x', 255)}\nr{new string('x', 255)}\nw{new string('x', 256)}\nr{new string('é', 128)}\nwfolder/x/../y/.\nwnewfolder/\n";
        string windows = "rfolder\\inside\nwfolder\\new\nrFILE\nwfile \nrfile.\nrfolder\\..\\file\nrfile::$DATA\nra|b\nwa?b\nr/\nr\\\nw\\\nrC:\\\nrC:/missing\nr../../../../../../../../../../../..\nrNUL\nwNUL\n"
            + "rfolder/../folder/\nr../\nwfolder/\nwfolder\\\nw../\nwmissing/\nrmissing/\nrC:\nr//?/C:/Windows/./win.ini\n"
            + "r\\\\?\\C:\\Windows\\win.ini\nr\\\\?\\C:\\Windows\\.\\win.ini\nr\\??\\C:\\Windows\\win.ini\nr\\\\?\\C:\\Windows\\\n"
            + "rc:/\nr//?/C:/\nr//./c:/\nr\\\\?\\C:\\\nr\\\\.\\C:\\\nr\\??\\C:\\\nr1:\\\nré:/\nr1:\\aX:\\\nr\\\\?\\a\\b\n";
        Compare(Tool, string.Join('\n', Commands) + "\n" + (OperatingSystem.IsWindows() ? windows : linux), folder =>
        {
            File.WriteAllText(Path.Combine(folder, "file"), "some text\n");
            Directory.CreateDirectory(Path.Combine(folder, "folder"));
            File.WriteAllText(Path.Combine(folder, "folder", "inside"), "more");
            if (OperatingSystem.IsLinux())
            {
                Directory.CreateDirectory(Path.Combine(folder, "folder", "deep"));
                File.CreateSymbolicLink(Path.Combine(folder, "link"), "folder/deep");
                File.CreateSymbolicLink(Path.Combine(folder, "dangling"), "nowhere");
                File.CreateSymbolicLink(Path.Combine(folder, "loop"), "loop");
            }
        });
    }

    /// <summary>Another program has the file for itself alone. Creating it must not empty it.</summary>
    [Fact]
    public void A_locked_file_is_in_use()
    {
        var locks = new List<FileStream>();
        string output = Compare(
            Tool,
            "rfile\nwfile\n",
            folder =>
            {
                string path = Path.Combine(folder, "file");
                File.WriteAllText(path, "some text\n");
                locks.Add(new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None));
            },
            compareFolders: false,
            finish: () =>
            {
                Assert.All(locks, l => Assert.Equal(10, l.Length));
                locks.ForEach(l => l.Dispose()); // Windows deletes no folder with an open file.
            });
        Assert.Equal("rfile\n  not opened: 3\nwfile\n  not created: 3\n  False\n", output.ReplaceLineEndings("\n"));
    }

    [Theory]
    [InlineData("reader.Read(ref buffer, 0, 5, out _)")]
    [InlineData("reader.Read(ref buffer, -1, 1, out _)")]
    [InlineData("reader.Read(ref buffer, 0, -1, out _)")]
    [InlineData("reader.Read(ref buffer, 5, 0, out _)")]
    [InlineData("reader.Read(ref buffer, 2147483647, 2147483647, out _)")]
    [InlineData("writer.Write(in buffer, 0, 5, out _) ? 1 : 0")]
    [InlineData("writer.Write(in buffer, 4, 1, out _) ? 1 : 0")]
    [InlineData("writer.Write(in buffer, -2147483648, 1, out _) ? 1 : 0")]
    public void A_part_outside_of_the_array_ends_the_program(string access)
    {
        string source = $$"""
            using System;
            using SafeSharp;

            static class Program
            {
                static int Main()
                {
                    using var writer = FileWriter.Create("new", out _);
                    using var reader = FileReader.Open("new", out _);
                    if (writer == null || reader == null)
                    {
                        return 1;
                    }

                    var buffer = new byte[4];
                    Console.WriteLine("before");
                    return {{access}};
                }
            }
            """;
        using var directory = new TempDirectory();
        string file = directory.Write("Program.cs", source);
        string assembly = directory.PathOf("program.dll");
        Assert.Equal("", ManagedOracle.Compile(file, assembly).AllOutput);
        string[] host = ManagedOracle.CommandInHost(assembly);
        var expected = Run(host[0], host[1..], directory.Root, "");
        Assert.Equal(("before", "System.ArgumentOutOfRangeException"), (expected.StandardOutput.Trim(), expected.StandardError));
        foreach (int level in new[] { 0, 3 })
        {
            var actual = Run(SafeSharpCli.Build(file, directory.PathOf(HostTarget.Executable($"program{level}")), level), [], directory.Root, "");
            Assert.Equal((134, "before", "argument out of range"), (actual.ExitCode, actual.StandardOutput.Trim(), actual.StandardError.Trim().Split(": ")[^1]));
        }
    }

    /// <summary>Runs the program in a folder of its own on .NET and at each level of optimization, and compares the output and the files.</summary>
    private static string Compare(string source, string input, Action<string> prepare, bool compareFolders = true, Action? finish = null)
    {
        using var directory = new TempDirectory();
        string file = directory.Write("Program.cs", source);
        string assembly = directory.PathOf("program.dll");
        Assert.Equal("", ManagedOracle.Compile(file, assembly).AllOutput);
        string[] host = ManagedOracle.CommandInHost(assembly);
        var expected = RunIn("dotnet", host[0], host[1..]);
        foreach (int level in new[] { 0, 3 })
        {
            var actual = RunIn($"native{level}", SafeSharpCli.Build(file, directory.PathOf(HostTarget.Executable($"program{level}")), level), []);

            // Line by line, so that a failure shows the line.
            Assert.Equal(expected.Output.Split('\n'), actual.Output.Split('\n'));
            Assert.Equal(expected.Files.Split('\n'), actual.Files.Split('\n'));
        }

        finish?.Invoke();

        return expected.Output;

        (string Output, string Files) RunIn(string name, string program, string[] arguments)
        {
            // Two folders deep, so that ".." does not reach what the runs share.
            string folder = Directory.CreateDirectory(Path.Combine(directory.Root, name, "work")).FullName;
            prepare(folder);
            var result = Run(program, arguments, folder, input);
            Assert.Equal((0, ""), (result.ExitCode, result.StandardError));
            return (result.StandardOutput.ReplaceLineEndings("\n"), compareFolders ? Describe(Path.GetDirectoryName(folder)!) : "");
        }
    }

    private static ProcessResult Run(string program, string[] arguments, string folder, string input) => NativeProgram.RequireFinished(
        program, ProcessRunner.Run(program, arguments, NativeProgram.TimeLimit, folder, outputEncoding: NativeProgram.Text, input: NativeProgram.ToBytes(input)));

    private static string Describe(string folder)
    {
        var text = new StringBuilder();
        foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", SearchOption.AllDirectories).OrderBy(e => e.FullName, StringComparer.Ordinal))
        {
            string content = entry is FileInfo { LinkTarget: null } ? Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(entry.FullName))) : entry.Attributes.ToString();
            string mode = OperatingSystem.IsLinux() && entry.LinkTarget is null ? entry.UnixFileMode.ToString() : "";
            text.Append($"{Path.GetRelativePath(folder, entry.FullName)} {content} {mode}\n");
        }

        return text.ToString();
    }
}
