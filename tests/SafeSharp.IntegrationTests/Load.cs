using SafeSharp.Tests;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// Runs work that starts processes in parallel, with one limit for all test classes together. Windows refuses to start
/// processes when there are too many, which would look like a failure of the compiler or of a program. The limit is half of the
/// processors, or all of them with <c>SAFESHARP_TEST_PROCESSORS=all</c>, see <see cref="CpuLimit"/>.
/// </summary>
internal static class Load
{
    private static readonly int Limit = CpuLimit.UsesAll ? Environment.ProcessorCount : Math.Max(1, Environment.ProcessorCount / 2);
    private static readonly SemaphoreSlim Slots = new(Limit);

    public static void ForEach<T>(IEnumerable<T> items, Action<T> run) => Parallel.ForEach(
        items,
        new ParallelOptions { MaxDegreeOfParallelism = Limit },
        item =>
        {
            Slots.Wait();
            try
            {
                run(item);
            }
            finally
            {
                Slots.Release();
            }
        });
}
