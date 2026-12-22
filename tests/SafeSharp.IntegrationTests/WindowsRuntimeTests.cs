using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// ADR-0019 on Windows, against .NET on the same host. <c>CreateProcessW</c> gives each program exactly the standard
/// handles of a case, also none or an invalid one, which <see cref="Process"/> cannot. The tests run alone, because a
/// child that inherits handles would also inherit those that other tests create at the same time; it still inherits the
/// inheritable handles of the test process, which it does not use. .NET runs in the host of <see cref="ManagedOracle"/>,
/// which writes the type of an exception to the standard error and ends with -1, because Windows records unhandled
/// exceptions in its event log.
/// </summary>
[CollectionDefinition(nameof(WindowsRuntimeTests), DisableParallelization = true)]
[Collection(nameof(WindowsRuntimeTests))]
public sealed class WindowsRuntimeTests
{
    private const string Writer = """static class Program { static int Main() { System.Console.Write("abcdefghij"); return 7; } }""";

    private const string WriteThenRead = """
        static class Program
        {
            static int Main()
            {
                System.Console.Write("start ");
                int a = System.Console.Read();
                System.Console.Write(a);
                return 5;
            }
        }
        """;

    private const string ManyLines = """
        static class Program
        {
            static int Main()
            {
                for (int i = 0; i < 100000; i++)
                {
                    System.Console.WriteLine("0123456789");
                }

                return 3;
            }
        }
        """;

    /// <summary>The status of the host of <see cref="ManagedOracle"/> after an exception.</summary>
    private const int HostException = -1;

    public enum Device
    {
        /// <summary>A file opened for writing, or <c>NUL</c> opened for reading.</summary>
        Usable,

        /// <summary>A file opened in the wrong direction: only for reading as output, only for writing as input.</summary>
        WrongDirection,

        /// <summary>A handle of 0, as a process started without that handle has.</summary>
        Missing,

        /// <summary><c>INVALID_HANDLE_VALUE</c>.</summary>
        Invalid,
    }

    public static TheoryData<Device, Device, string, string, int, int, string?, string> Cases => new()
    {
        // Output, input, program, standard output, status of .NET and of the native program, the exception of .NET (none if
        // it has none), and the standard error of the native program, whose C runtime writes "\r\n" for "\n" there.
        // .NET drops all output when the handle is missing or refuses a write of zero bytes (ConsoleHandleIsWritable), and
        // reads the end of the input when the handle is missing (GetStandardFile); so does the native program.
        { Device.Usable, Device.Usable, WriteThenRead, "start -1", 5, 5, null, "" },
        { Device.WrongDirection, Device.Usable, Writer, "", 7, 7, null, "" },
        { Device.Missing, Device.Usable, Writer, "", 7, 7, null, "" },
        { Device.Invalid, Device.Usable, Writer, "", 7, 7, null, "" },
        { Device.Usable, Device.Missing, WriteThenRead, "start -1", 5, 5, null, "" },
        { Device.Usable, Device.Invalid, WriteThenRead, "start -1", 5, 5, null, "" },
        { Device.Usable, Device.WrongDirection, WriteThenRead, "start ", HostException, 134, "System.UnauthorizedAccessException", $"safesharp: cannot read the input{HostTarget.LineEnd}" },
    };

    /// <summary>
    /// The standard output and input of each case, against .NET: the native program at O0 and O3 writes the same bytes and
    /// ends with the same status, or, where .NET throws, writes its message and ends with 134 (ADR-0019, ADR-0007).
    /// </summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public void Standard_handles_are_used_as_on_dotnet(
        Device output, Device input, string source, string expectedOutput, int managedStatus, int nativeStatus, string? exception, string message)
    {
        HostTarget.RequireWindows("standard handles of Windows and .NET's checks of them");
        using var directory = new TempDirectory();

        bool managed = true;
        foreach (string[] program in Programs(directory, source))
        {
            var (status, standardOutput, error) = Launch(directory, program, output, input);

            Assert.Equal(expectedOutput, standardOutput);
            if (managed)
            {
                Assert.Equal((managedStatus, exception ?? ""), (status, error));
            }
            else
            {
                Assert.Equal((nativeStatus, message), (status, error));
            }

            managed = false;
        }
    }

    /// <summary>
    /// A pipe whose reader is gone: <c>_write</c> fails with <c>ERROR_NO_DATA</c>, which .NET ignores, so the program writes
    /// the rest into nothing and ends with its own status, without a message.
    /// </summary>
    [Fact]
    public async Task Writing_to_a_closed_pipe_is_ignored_as_on_dotnet()
    {
        HostTarget.RequireWindows("ERROR_NO_DATA of a pipe without a reader");
        using var directory = new TempDirectory();

        foreach (string[] program in Programs(directory, ManyLines))
        {
            var start = new ProcessStartInfo(program[0])
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (string argument in program.Skip(1))
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start)!;
            var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            process.StandardInput.Close();
            Assert.Equal("0123456789", process.StandardOutput.ReadLine());
            process.StandardOutput.Close();
            if (!process.WaitForExit(NativeProgram.TimeLimit))
            {
                process.Kill(entireProcessTree: true);
                Assert.Fail($"{program[0]} did not finish within {NativeProgram.TimeLimit.TotalSeconds:0} seconds");
            }

            Assert.Equal((3, ""), (process.ExitCode, await error));
        }
    }

    private static IEnumerable<string[]> Programs(TempDirectory directory, string source)
    {
        string assembly = directory.PathOf("managed.dll");
        var compiled = ManagedOracle.Compile(directory.Write("managed.cs", source), assembly);
        Assert.True(compiled.Succeeded, compiled.AllOutput);
        yield return ManagedOracle.CommandInHost(assembly);

        foreach (int level in new[] { 0, 3 })
        {
            yield return [SafeSharpCli.Build(directory.Write($"native{level}.cs", source), directory.PathOf($"native{level}.exe"), level)];
        }
    }

    /// <summary>Starts a program with the given standard output and input, and its standard error in a file.</summary>
    private static (int Status, string Output, string Error) Launch(TempDirectory directory, string[] program, Device output, Device input)
    {
        string outputFile = directory.PathOf("output.txt");
        string inputFile = directory.PathOf("input.txt");
        string errorFile = directory.PathOf("error.txt");
        File.WriteAllText(outputFile, "");
        File.WriteAllText(inputFile, "");

        using var outputHandle = output switch
        {
            Device.Usable => Open(outputFile, GenericWrite, CreateAlways),
            Device.WrongDirection => Open(outputFile, GenericRead, OpenExisting),
            _ => null,
        };
        using var inputHandle = input switch
        {
            Device.Usable => Open("NUL", GenericRead, OpenExisting),
            Device.WrongDirection => Open(inputFile, GenericWrite, OpenExisting),
            _ => null,
        };
        using var errorHandle = Open(errorFile, GenericWrite, CreateAlways);

        var startup = new StartupInfo
        {
            Size = Marshal.SizeOf<StartupInfo>(),
            Flags = UseStandardHandles,
            StandardInput = HandleOf(inputHandle, input),
            StandardOutput = HandleOf(outputHandle, output),
            StandardError = errorHandle.DangerousGetHandle(),
        };
        var commandLine = new System.Text.StringBuilder(string.Join(' ', program.Select(a => $"\"{a}\"")));
        if (!CreateProcessW(null, commandLine, IntPtr.Zero, IntPtr.Zero, true, DetachedProcess, IntPtr.Zero, null, ref startup, out var started))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), $"CreateProcessW {program[0]}");
        }

        try
        {
            if (WaitForSingleObject(started.Process, (uint)NativeProgram.TimeLimit.TotalMilliseconds) != 0)
            {
                TerminateProcess(started.Process, 1);
                Assert.Fail($"{program[0]} did not finish within {NativeProgram.TimeLimit.TotalSeconds:0} seconds");
            }

            Assert.True(GetExitCodeProcess(started.Process, out uint status), "GetExitCodeProcess");
            outputHandle?.Dispose();
            errorHandle.Dispose();
            return (unchecked((int)status), File.ReadAllText(outputFile), File.ReadAllText(errorFile));
        }
        finally
        {
            CloseHandle(started.Thread);
            CloseHandle(started.Process);
        }
    }

    private static IntPtr HandleOf(SafeFileHandle? handle, Device device) => device switch
    {
        Device.Missing => IntPtr.Zero,
        Device.Invalid => new IntPtr(-1),
        _ => handle!.DangerousGetHandle(),
    };

    private static SafeFileHandle Open(string path, uint access, uint disposition)
    {
        var inheritable = new SecurityAttributes { Size = Marshal.SizeOf<SecurityAttributes>(), InheritHandle = 1 };
        var handle = CreateFileW(path, access, ShareRead | ShareWrite, ref inheritable, disposition, NormalFile, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), $"CreateFileW {path}");
        }

        return handle;
    }

    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint ShareRead = 1;
    private const uint ShareWrite = 2;
    private const uint CreateAlways = 2;
    private const uint OpenExisting = 3;
    private const uint NormalFile = 0x80;
    private const int UseStandardHandles = 0x100;
    private const uint DetachedProcess = 0x8;

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        public int Size;
        public IntPtr SecurityDescriptor;
        public int InheritHandle;
    }

    /// <summary>STARTUPINFOW.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int Size;
        public IntPtr Reserved;
        public IntPtr Desktop;
        public IntPtr Title;
        public int X;
        public int Y;
        public int XSize;
        public int YSize;
        public int XCountChars;
        public int YCountChars;
        public int FillAttribute;
        public int Flags;
        public short ShowWindow;
        public short Reserved2Size;
        public IntPtr Reserved2;
        public IntPtr StandardInput;
        public IntPtr StandardOutput;
        public IntPtr StandardError;
    }

    /// <summary>PROCESS_INFORMATION.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr Process;
        public IntPtr Thread;
        public int ProcessId;
        public int ThreadId;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(
        string name, uint access, uint share, ref SecurityAttributes security, uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateProcessW(
        string? application, System.Text.StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandles, uint flags, IntPtr environment, string? directory,
        ref StartupInfo startup, out ProcessInformation information);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetExitCodeProcess(IntPtr process, out uint status);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TerminateProcess(IntPtr process, uint status);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}
