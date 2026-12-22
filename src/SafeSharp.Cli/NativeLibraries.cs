using System.Reflection;
using System.Runtime.InteropServices;

namespace SafeSharp.Cli;

/// <summary>
/// Binds the P/Invokes of this assembly to the system libraries that the process has loaded already: glibc on Linux
/// (<see cref="FileIdentity"/>) and kernel32 on Windows (<see cref="FileEntry"/>). Without this, .NET would first search
/// the folder of the assembly and every folder of native files that the host names, and a library of the same name there
/// would replace the system's functions (ADR-0015, "Implementation of step 7").
/// </summary>
internal static class NativeLibraries
{
    /// <summary>The soname of glibc. Not "libc": libc.so is a linker script on Debian and Ubuntu.</summary>
    internal const string Glibc = "libc.so.6";

    /// <summary>kernel32 of Windows, which every process has loaded from the system folder.</summary>
    internal const string Kernel32 = "kernel32.dll";

    static NativeLibraries() => NativeLibrary.SetDllImportResolver(typeof(NativeLibraries).Assembly, Resolve);

    /// <summary>Registers the resolver for this assembly, once. Call it before the first P/Invoke.</summary>
    internal static void Bind()
    {
    }

    /// <summary>
    /// <see cref="NativeLibrary.Load(string)"/> with a bare name is dlopen on Linux, which returns the glibc that is loaded
    /// already. On Windows, the full path of the system's kernel32 returns the module that is loaded already. Any other
    /// name is left to .NET.
    /// </summary>
    internal static IntPtr Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath) => name switch
    {
        Glibc => NativeLibrary.Load(Glibc),
        Kernel32 => NativeLibrary.Load(Path.Combine(Environment.SystemDirectory, Kernel32)),
        _ => IntPtr.Zero,
    };
}
