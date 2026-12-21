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

    /// <summary>
    /// Directory containing opt and llc (opt.exe and llc.exe on Windows). Overrides discovery on Windows; on Linux, it is
    /// the only way to find them.
    /// </summary>
    public const string LlvmVariable = "SAFESHARP_LLVM_BIN";

    /// <summary>On Linux, the absolute path of a GCC driver that replaces /usr/bin/gcc.</summary>
    public const string LinkerVariable = "SAFESHARP_LINKER";

    /// <summary>Checks the LLVM pack for Linux and prints the value of <see cref="LlvmVariable"/>.</summary>
    public const string LinuxBootstrap = "tools/linux/bootstrap.sh";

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
    /// Never searches the NuGet cache, whose copy of the pack is not checked: only the folder that the bootstrap checked
    /// and printed. Probes run like the tools themselves (<see cref="NativeBackend.LinuxEnvironment"/>).
    /// </summary>
    private static NativeToolchain LocateLinux()
    {
        string llvm = Override(LlvmVariable)
            ?? throw new ToolchainException(
                $"{LlvmVariable} is not set; run {LinuxBootstrap}, which checks LLVM {RequiredLlvmVersion} for Linux x64 and prints the value");
        if (!IsLinuxLlvm(llvm))
        {
            throw new ToolchainException($"{LlvmVariable} does not contain opt and llc {RequiredLlvmVersion} with the x86-64 target: '{llvm}'");
        }

        return new NativeToolchain(NativeTarget.LinuxX64, Path.Combine(llvm, "opt"), Path.Combine(llvm, "llc"), LocateLinuxLinker(), null, []);
    }

    private static bool IsLinuxLlvm(string directory) =>
        new[] { "opt", "llc" }.All(tool =>
        {
            string path = Path.Combine(directory, tool);
            return File.Exists(path)
                && ProbeLinux(path, "--version") is { Succeeded: true } result
                && Lines(result).Contains($"LLVM version {RequiredLlvmVersion}")
                && (tool != "llc" || Lines(result).Any(line => line.StartsWith("x86-64 ", StringComparison.Ordinal)));
        });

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
        var work = Directory.CreateTempSubdirectory("safesharp-");
        try
        {
            return ProcessRunner.Run(
                path, arguments, ProbeTimeout, work.FullName, e => NativeBackend.LinuxEnvironment(e, work.FullName), Encoding.UTF8);
        }
        catch (Win32Exception)
        {
            return null;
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

        // The .NET SDK ships complete opt/llc builds, including the X86 target, in its Mono AOT cross-compiler packs.
        string packs = Path.Combine(ProgramFiles(Environment.SpecialFolder.ProgramFiles), "dotnet", "packs");
        if (Directory.Exists(packs))
        {
            var candidates = Directory.GetDirectories(packs, "Microsoft.NETCore.App.Runtime.AOT.win-x64.Cross.*")
                .SelectMany(Directory.GetDirectories)
                .Where(d => Version.TryParse(Path.GetFileName(d), out _))
                .OrderByDescending(d => Version.Parse(Path.GetFileName(d)))
                .ThenBy(d => d, StringComparer.Ordinal)
                .Select(d => Path.Combine(d, "tools"));
            if (candidates.FirstOrDefault(IsRequiredLlvm) is { } found)
            {
                return found;
            }
        }

        throw new ToolchainException(
            $"LLVM {RequiredLlvmVersion} (opt.exe and llc.exe) was not found; set {LlvmVariable} to its bin directory");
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
