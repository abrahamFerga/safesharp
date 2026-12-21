using System.Runtime.InteropServices;

namespace SafeSharp.Backend.LLVM;

/// <summary>
/// The systems for which the compiler writes native executables: always the host's own. See
/// docs/decisions/ADR-0002-toolchain.md and docs/decisions/ADR-0015-linux-x64-target.md.
/// </summary>
public enum NativeTarget
{
    /// <summary><c>x86_64-pc-windows-msvc</c>, linked with the static C runtime of MSVC.</summary>
    WindowsX64,

    /// <summary><c>x86_64-unknown-linux-gnu</c>, linked dynamically with glibc.</summary>
    LinuxX64,
}

public static class NativeTargets
{
    /// <summary>The target of this host. Every other host is a toolchain error.</summary>
    public static NativeTarget Host
    {
        get
        {
            if (RuntimeInformation.ProcessArchitecture == Architecture.X64)
            {
                if (OperatingSystem.IsWindows())
                {
                    return NativeTarget.WindowsX64;
                }

                if (OperatingSystem.IsLinux())
                {
                    return NativeTarget.LinuxX64;
                }
            }

            throw new ToolchainException("only Windows x64 and Linux x64 hosts are supported by this version");
        }
    }

    extension(NativeTarget target)
    {
        /// <summary>The LLVM target triple, for baseline x86-64 without features of the host's processor.</summary>
        public string Triple => target switch
        {
            NativeTarget.WindowsX64 => "x86_64-pc-windows-msvc",
            NativeTarget.LinuxX64 => "x86_64-unknown-linux-gnu",
            _ => throw new ArgumentOutOfRangeException(nameof(target)),
        };

        /// <summary>The layout of <see cref="Triple"/> in LLVM 19.1; a test compares it with the installed tools.</summary>
        public string DataLayout => target switch
        {
            NativeTarget.WindowsX64 => "e-m:w-p270:32:32-p271:32:32-p272:64:64-i64:64-i128:128-f80:128-n8:16:32:64-S128",
            NativeTarget.LinuxX64 => "e-m:e-p270:32:32-p271:32:32-p272:64:64-i64:64-i128:128-f80:128-n8:16:32:64-S128",
            _ => throw new ArgumentOutOfRangeException(nameof(target)),
        };

        /// <summary>What Console.WriteLine of .NET writes at the end of a line on the target: Environment.NewLine.</summary>
        public string LineEnd => target switch
        {
            NativeTarget.WindowsX64 => "\r\n",
            NativeTarget.LinuxX64 => "\n",
            _ => throw new ArgumentOutOfRangeException(nameof(target)),
        };
    }
}
