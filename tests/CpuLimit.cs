using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace SafeSharp.Tests;

/// <summary>
/// Leaves half of the processors to everything else on the machine. Processes that the tests start inherit the limit, for
/// example LLVM, rustc and the compiled programs.
/// </summary>
internal static class CpuLimit
{
    [ModuleInitializer]
    internal static void Apply()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var process = Process.GetCurrentProcess();
        ulong processors = (ulong)process.ProcessorAffinity;
        for (int remove = BitOperations.PopCount(processors) / 2; remove > 0; remove--)
        {
            processors &= ~(1UL << BitOperations.Log2(processors)); // Keeps the first half, so that two runs share it.
        }

        process.ProcessorAffinity = (nint)processors;
    }
}
