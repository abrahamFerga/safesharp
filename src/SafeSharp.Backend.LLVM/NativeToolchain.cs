using System.Collections.Immutable;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace SafeSharp.Backend.LLVM;

/// <summary>The native toolchain is missing, unsupported or failed. Never caused by an accepted source program.</summary>
public sealed class ToolchainException(string message) : Exception(message);

/// <summary>
/// External tools trusted to turn LLVM IR into an executable for the host. See docs/decisions/ADR-0002-toolchain.md and
/// docs/decisions/ADR-0015-linux-x64-target.md.
/// </summary>
/// <param name="Link">link.exe on Windows, the GCC driver on Linux.</param>
/// <param name="RuntimeLibrary">libcmt.lib on Windows. On Linux, the linker chooses glibc itself.</param>
/// <param name="LibraryDirectories">For link.exe; empty on Linux.</param>
public sealed record NativeToolchain(
    NativeTarget Target,
    string Opt,
    string Llc,
    string Link,
    string? RuntimeLibrary,
    ImmutableArray<string> LibraryDirectories)
{
    public const string RequiredLlvmVersion = "19.1.0";

    /// <summary>The version of the package with LLVM, in docs/toolchain-lock.json.</summary>
    private const string LlvmPackVersion = "10.0.12";

    /// <summary>
    /// Directory containing opt and llc (opt.exe and llc.exe on Windows). Without it, the compiler takes the folder of the
    /// bootstrap in its own repository, see <see cref="BootstrapFolder"/>.
    /// </summary>
    public const string LlvmVariable = "SAFESHARP_LLVM_BIN";

    /// <summary>On Linux, the absolute path of a GCC driver that replaces /usr/bin/gcc.</summary>
    public const string LinkerVariable = "SAFESHARP_LINKER";

    /// <summary>Checks the LLVM pack for Linux and prints the value of <see cref="LlvmVariable"/>.</summary>
    public const string LinuxBootstrap = "tools/linux/bootstrap.sh";

    /// <summary>The same for Windows. It can also install the .NET SDK.</summary>
    public const string WindowsBootstrap = "tools/windows/bootstrap.ps1";

    /// <summary>What <c>gcc -dumpmachine</c> prints on Debian and Ubuntu x64, the only Linux systems tested so far.</summary>
    public const string LinuxMachine = "x86_64-linux-gnu";

    private const string DefaultLinuxLinker = "/usr/bin/gcc";

    /// <summary>MSVC tools directory (the one containing bin and lib); overrides discovery.</summary>
    public const string MsvcVariable = "SAFESHARP_MSVC_DIR";

    /// <summary>Windows SDK library directory (the one containing ucrt and um); overrides discovery.</summary>
    public const string WindowsSdkVariable = "SAFESHARP_WINSDK_LIB";

    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(30);

    public static NativeToolchain Locate() => NativeTargets.Host switch
    {
        NativeTarget.WindowsX64 => LocateWindows(),
        NativeTarget.LinuxX64 => LocateLinux(),
        var other => throw new ToolchainException($"no toolchain for {other}"),
    };

    private static NativeToolchain LocateWindows()
    {
        string llvm = LocateLlvm();
        string msvc = LocateMsvc();
        string sdk = LocateWindowsSdk();
        return new NativeToolchain(
            NativeTarget.WindowsX64,
            Path.Combine(llvm, "opt.exe"),
            Path.Combine(llvm, "llc.exe"),
            Path.Combine(msvc, "bin", "Hostx64", "x64", "link.exe"),
            Path.Combine(msvc, "lib", "x64", "libcmt.lib"),
            [Path.Combine(msvc, "lib", "x64"), Path.Combine(sdk, "ucrt", "x64"), Path.Combine(sdk, "um", "x64")]);
    }

    /// <summary>
    /// The folder that <see cref="LlvmVariable"/> names, or that of the bootstrap. The bootstrap checks what it puts there, but
    /// discovery cannot tell a checked copy from another: it trusts the folder if its tools report the right version and target. Probes run like the tools
    /// themselves (<see cref="NativeBackend.LinuxEnvironment"/>).
    /// </summary>
    private static NativeToolchain LocateLinux()
    {
        string llvm = Environment.GetEnvironmentVariable(LlvmVariable) is { Length: > 0 } configured
            ? configured
            : BootstrapFolder(AppContext.BaseDirectory, "llvm-linux-x64") ?? throw new ToolchainException(
                $"{LlvmVariable} is not set; run {LinuxBootstrap}, which gets LLVM {RequiredLlvmVersion} for Linux x64 and checks it");
        if (!Path.IsPathFullyQualified(llvm))
        {
            throw new ToolchainException($"{LlvmVariable} must be an absolute path: '{llvm}'");
        }

        foreach (string tool in new[] { "opt", "llc" })
        {
            if (LinuxLlvmProblem(llvm, tool) is { } problem)
            {
                throw new ToolchainException($"{LlvmVariable}: {problem}");
            }
        }

        return new NativeToolchain(NativeTarget.LinuxX64, Path.Combine(llvm, "opt"), Path.Combine(llvm, "llc"), LocateLinuxLinker(), null, []);
    }

    /// <summary>Why the tool cannot be used, or null if it reports LLVM 19.1.0 and, for llc, the x86-64 target.</summary>
    private static string? LinuxLlvmProblem(string directory, string tool)
    {
        string path = Path.Combine(directory, tool);
        if (!File.Exists(path))
        {
            return $"'{directory}' has no {tool}; run {LinuxBootstrap}, which checks LLVM {RequiredLlvmVersion} for Linux x64 and prints the folder";
        }

        ProcessResult result;
        try
        {
            result = RunLinuxProbe(path, "--version");
        }
        catch (Win32Exception exception)
        {
            return $"'{path}' cannot be run: {exception.Message}";
        }

        if (!result.Succeeded)
        {
            string status = result.TimedOut ? "timed out" : $"exit status {result.ExitCode}";
            string? reason = result.StandardError.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            return $"'{path}' cannot be run ({status}){(reason is null ? "" : $": {reason}")}";
        }

        string[] lines = Lines(result);
        string expected = $"LLVM version {RequiredLlvmVersion}";
        if (!lines.Contains(expected))
        {
            string found = lines.FirstOrDefault(line => line.StartsWith("LLVM version ", StringComparison.Ordinal)) ?? "no LLVM version";
            return $"'{path}' reports '{found}', not LLVM {RequiredLlvmVersion}";
        }

        return tool == "llc" && !lines.Any(line => line.StartsWith("x86-64 ", StringComparison.Ordinal))
            ? $"'{path}' does not include the x86-64 target"
            : null;
    }

    /// <summary>The GCC driver. It finds ld itself, in its own folders and then in the PATH of the tools.</summary>
    private static string LocateLinuxLinker()
    {
        string linker = DefaultLinuxLinker;
        if (Environment.GetEnvironmentVariable(LinkerVariable) is { Length: > 0 } configured)
        {
            linker = Path.IsPathFullyQualified(configured)
                ? configured
                : throw new ToolchainException($"{LinkerVariable} must be an absolute path: '{configured}'");
        }

        string source = linker == DefaultLinuxLinker ? $"install gcc, libc6-dev and binutils, or set {LinkerVariable}" : LinkerVariable;
        if (!File.Exists(linker) || ProbeLinux(linker, "-dumpmachine") is not { Succeeded: true } result)
        {
            throw new ToolchainException($"the GCC driver '{linker}' cannot be run ({source})");
        }

        string machine = result.StandardOutput.Trim();
        return machine == LinuxMachine
            ? linker
            : throw new ToolchainException(
                $"the GCC driver '{linker}' targets '{machine}', but only {LinuxMachine} (Debian and Ubuntu) has been tested ({source})");
    }

    /// <summary>Returns null if the file is not an executable program.</summary>
    private static ProcessResult? ProbeLinux(string path, params string[] arguments)
    {
        try
        {
            return RunLinuxProbe(path, arguments);
        }
        catch (Win32Exception)
        {
            return null;
        }
    }

    /// <summary>Throws <see cref="Win32Exception"/> if the file is not an executable program.</summary>
    private static ProcessResult RunLinuxProbe(string path, params string[] arguments)
    {
        var work = Directory.CreateTempSubdirectory("safesharp-");
        try
        {
            return ProcessRunner.Run(
                path, arguments, ProbeTimeout, work.FullName, e => NativeBackend.LinuxEnvironment(e, work.FullName), Encoding.UTF8);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private static string[] Lines(ProcessResult result) =>
        result.StandardOutput.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static string LocateLlvm()
    {
        if (Override(LlvmVariable) is { } configured)
        {
            return IsRequiredLlvm(configured)
                ? configured
                : throw new ToolchainException($"{LlvmVariable} does not contain opt.exe and llc.exe {RequiredLlvmVersion}: '{configured}'");
        }

        return BootstrapFolder(AppContext.BaseDirectory, "llvm-win-x64") is { } checkedCopy && IsRequiredLlvm(checkedCopy)
            ? checkedCopy
            : throw new ToolchainException(
                $"{LlvmVariable} is not set; run {WindowsBootstrap}, which gets LLVM {RequiredLlvmVersion} for Windows x64 and checks it");
    }

    /// <summary>
    /// Where the bootstrap of this host puts the tools that it checked: in <c>artifacts</c> of the repository that contains the
    /// compiler. Null if it did not run, or if the compiler is not in a repository. No other place is searched: a pack of the .NET
    /// SDK or of the NuGet cache can have other tools with the same version (ADR-0029, 2.4).
    /// </summary>
    internal static string? BootstrapFolder(string compiler, string pack)
    {
        for (var folder = new DirectoryInfo(compiler); folder != null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "SafeSharp.slnx")))
            {
                string tools = Path.Combine(folder.FullName, "artifacts", pack, LlvmPackVersion, "bin");
                return Directory.Exists(tools) ? tools : null;
            }
        }

        return null;
    }

    private static bool IsRequiredLlvm(string directory) =>
        new[] { "opt.exe", "llc.exe" }.All(tool =>
        {
            string path = Path.Combine(directory, tool);
            return File.Exists(path)
                && Probe(path, "--version") is { Succeeded: true } result
                && result.StandardOutput.Split('\n').Any(line => line.Trim() == $"LLVM version {RequiredLlvmVersion}");
        });

    /// <summary>Returns null if the file is not an executable program.</summary>
    private static ProcessResult? Probe(string path, params string[] arguments)
    {
        try
        {
            return ProcessRunner.Run(path, arguments, ProbeTimeout, outputEncoding: Encoding.UTF8);
        }
        catch (Win32Exception)
        {
            return null;
        }
    }

    private static string LocateMsvc()
    {
        if (Override(MsvcVariable) is { } configured)
        {
            return IsMsvc(configured)
                ? configured
                : throw new ToolchainException($"{MsvcVariable} does not contain the x64 MSVC linker and libraries: '{configured}'");
        }

        string vswhere = Path.Combine(
            ProgramFiles(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer", "vswhere.exe");
        if (File.Exists(vswhere)
            && Probe(vswhere, "-products", "*", "-property", "installationPath", "-utf8") is { Succeeded: true } result)
        {
            var found = result.StandardOutput
                .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .SelectMany(installation => VersionedDirectories(Path.Combine(installation, "VC", "Tools", "MSVC")))
                .Where(IsMsvc)
                .OrderByDescending(d => Version.Parse(Path.GetFileName(d)))
                .ThenBy(d => d, StringComparer.Ordinal)
                .FirstOrDefault();
            if (found is not null)
            {
                return found;
            }
        }

        throw new ToolchainException(
            $"the MSVC x64 linker was not found; install the Visual Studio C++ build tools or set {MsvcVariable}");
    }

    private static bool IsMsvc(string directory) =>
        File.Exists(Path.Combine(directory, "bin", "Hostx64", "x64", "link.exe"))
        && File.Exists(Path.Combine(directory, "lib", "x64", "libcmt.lib"));

    private static string LocateWindowsSdk()
    {
        if (Override(WindowsSdkVariable) is { } configured)
        {
            return IsWindowsSdk(configured)
                ? configured
                : throw new ToolchainException($"{WindowsSdkVariable} does not contain the x64 ucrt and um libraries: '{configured}'");
        }

        string root = Path.Combine(ProgramFiles(Environment.SpecialFolder.ProgramFilesX86), "Windows Kits", "10", "Lib");
        return VersionedDirectories(root)
            .Where(IsWindowsSdk)
            .MaxBy(d => Version.Parse(Path.GetFileName(d)))
            ?? throw new ToolchainException($"no Windows 10/11 SDK libraries were found; install the SDK or set {WindowsSdkVariable}");
    }

    private static bool IsWindowsSdk(string directory) =>
        File.Exists(Path.Combine(directory, "ucrt", "x64", "libucrt.lib"))
        && File.Exists(Path.Combine(directory, "um", "x64", "kernel32.lib"));

    private static IEnumerable<string> VersionedDirectories(string root) =>
        Directory.Exists(root)
            ? Directory.GetDirectories(root).Where(d => Version.TryParse(Path.GetFileName(d), out _))
            : [];

    private static string? Override(string variable) =>
        Environment.GetEnvironmentVariable(variable) is { Length: > 0 } value ? Path.GetFullPath(value) : null;

    private static string ProgramFiles(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
}
