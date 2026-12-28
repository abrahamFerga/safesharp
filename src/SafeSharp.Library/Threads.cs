using SafeSharp.Library;

namespace SafeSharp;

/// <summary>ADR-0038. The compiler only reads which method the code calls. The runtime calls it on each thread.</summary>
public static class Threads
{
    public static void Run<TWork, TShared>(int count, in TWork work, in TShared shared)
        where TWork : IWork<TShared>
    {
        work.Run(count, in shared);
    }

    public static Worker Start<TJob>(TJob job)
        where TJob : IJob
    {
        return new Worker(StartedJobs.Begin(new StartedJob<TJob>(job)));
    }
}
