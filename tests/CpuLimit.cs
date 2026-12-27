using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace SafeSharp.Tests;

/// <summary>
/// Leaves half of the processors to everything else on the machine. Processes that the tests start inherit the limit, for
/// example LLVM, rustc and the compiled programs. A computer that does nothing else, such as a runner of GitHub, sets
/// <c>SAFESHARP_TEST_PROCESSORS=all</c> (ADR-0022).
/// </summary>
internal static class CpuLimit
{
    /// <summary>Whether the tests may use every processor, also for <c>Load</c> of the integration tests, which limits itself on every system.</summary>
    public static bool UsesAll => Environment.GetEnvironmentVariable("SAFESHARP_TEST_PROCESSORS") == "all";

    [ModuleInitializer]
    internal static void Apply()
    {
        string? setting = Environment.GetEnvironmentVariable("SAFESHARP_TEST_PROCESSORS");
        if (setting is not (null or "" or "all"))
        {
            throw new InvalidOperationException($"SAFESHARP_TEST_PROCESSORS is '{setting}', not 'all'.");
        }

        if (!OperatingSystem.IsWindows() || UsesAll)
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
