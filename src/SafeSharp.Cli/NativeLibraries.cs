using System.Reflection;
using System.Runtime.InteropServices;

namespace SafeSharp.Cli;

/// <summary>
/// Binds the P/Invokes of this assembly to the system libraries that the process has loaded already: glibc on Linux
/// (<see cref="FileIdentity"/>) and kernel32 on Windows (<see cref="FileEntry"/>). On Linux, .NET would otherwise first
/// search the folder of the assembly and every folder of native files that the host names, and a <c>libc.so.6</c> there
/// would replace the system's functions (ADR-0015, "Implementation of step 7"). On Windows, the review of 2026-12-21 saw
/// no such effect for kernel32: a <c>kernel32.dll</c> next to the compiler was not used without the binding either, and
/// where the host names the compiler's folder for native files, the runtime itself loaded such a file before the
/// compiler ran. So the binding there only keeps the choice of kernel32 independent of how .NET searches; the folders of
/// the compiler must be trusted either way (ADR-0015, "Hardening after the merge of steps 4, 7 and 8").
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
