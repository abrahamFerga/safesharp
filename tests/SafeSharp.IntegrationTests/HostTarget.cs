using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>What differs between the hosts on which the tests run, see ADR-0015. Each host builds for itself.</summary>
internal static class HostTarget
{
    public static NativeTarget Target { get; } = NativeTargets.Host;

    public static bool IsWindows => Target == NativeTarget.WindowsX64;

    /// <summary>What .NET writes at the end of a line on this host.</summary>
    public static string LineEnd => IsWindows ? "\r\n" : "\n";

    /// <summary>
    /// The exit status of a program that accessed memory that it may not access: STATUS_ACCESS_VIOLATION on Windows, SIGSEGV
    /// (128 + 11) on Linux. On Linux it also means a full stack (ADR-0015).
    /// </summary>
    public static int InvalidAccess => IsWindows ? unchecked((int)0xC0000005) : 139;

    /// <summary>
    /// How a program ends that runs out of stack: STATUS_STACK_OVERFLOW on Windows, and SIGSEGV on Linux, which .NET
    /// reports as 128 + 11. SIGSEGV is weaker evidence: it does not tell a full stack from other invalid accesses (ADR-0015).
    /// </summary>
    public static int StackExhaustion => IsWindows ? unchecked((int)0xC00000FD) : 139;

    /// <summary>The file name of a program on this host.</summary>
    public static string Executable(string name) => IsWindows ? $"{name}.exe" : name;

    /// <summary>The program and arguments that run <paramref name="command"/> in the host's shell.</summary>
    public static (string Program, string[] Arguments) Shell(string command) => IsWindows
        ? (Environment.GetEnvironmentVariable("ComSpec")!, ["/d", "/c", command])
        : ("/bin/sh", ["-c", command]);

    /// <summary>On the other host, the test is reported as skipped with the reason. It never counts as passed there.</summary>
    public static void RequireWindows(string reason) => Assert.SkipUnless(IsWindows, $"Windows only: {reason}");

    public static void RequireLinux(string reason) => Assert.SkipWhen(IsWindows, $"Linux only: {reason}");
}
