using System;
using SafeSharp.Library;

namespace SafeSharp
{
    /// <summary>ADR-0056. The handle is a thread, so closing it waits for the thread. For the first field, see <see cref="FileReader"/>.</summary>
    public sealed class Worker : IDisposable
    {
        private readonly long _handle;

        /// <summary>Only for C#: the object of a program comes from the runtime, see <see cref="SafeSharp.Library.StartedJobs"/>.</summary>
        internal Worker(long handle)
        {
            _handle = handle;
        }

        public void Dispose() { }
    }
}

namespace SafeSharp.Library
{
    /// <summary>Makes an object of every job, so that the runtime only passes an address on.</summary>
    internal sealed class StartedJob<TJob>
        where TJob : IJob
    {
        private TJob _job;

        public StartedJob(TJob job)
        {
            _job = job;
        }

        public void Run()
        {
            _job.Run();
        }
    }

    internal static class StartedJobs
    {
        /// <summary>The compiler only reads which method the code calls. The runtime calls it on a new thread, and creates the worker.</summary>
        public static Worker Begin<TJob>(StartedJob<TJob> job)
            where TJob : IJob
        {
            Execute(job);
            return new Worker(0);
        }

        /// <summary>The thread is the owner of the job, so it frees it.</summary>
        private static void Execute<TJob>(StartedJob<TJob> job)
            where TJob : IJob
        {
            job.Run();
        }
    }
}
