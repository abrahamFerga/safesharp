using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>Runs alone, because it deliberately exhausts the thread pool that other tests share.</summary>
[CollectionDefinition(nameof(ProcessRunnerTests), DisableParallelization = true)]
[Collection(nameof(ProcessRunnerTests))]
public class ProcessRunnerTests
{
    /// <summary>
    /// The differential tests treat a timeout as observable behavior, so a busy machine must not turn a finished process
    /// into one that timed out.
    /// </summary>
    [Fact]
    public async Task Finished_processes_are_not_reported_as_timed_out_when_the_thread_pool_is_busy()
    {
        (string shell, string[] command) = HostTarget.IsWindows
            ? (Environment.GetEnvironmentVariable("ComSpec")!, new[] { "/d", "/c", "echo done" })
            : ("/bin/sh", new[] { "-c", "echo done" });
        using var release = new ManualResetEvent(false);
        var blockers = Enumerable.Range(0, Environment.ProcessorCount * 16)
            .Select(_ => Task.Factory.StartNew(
                release.WaitOne,
                CancellationToken.None,
                TaskCreationOptions.PreferFairness, // The global queue; later work could overtake a thread's local queue.
                TaskScheduler.Default))
            .ToArray();
        ProcessResult? result = null;
        try
        {
            var thread = new Thread(() => result = ProcessRunner.Run(shell, command, TimeSpan.FromSeconds(5)));
            thread.Start();
            thread.Join();
        }
        finally
        {
            release.Set();
            await Task.WhenAll(blockers);
        }

        Assert.Equal((false, 0, "done"), (result!.TimedOut, result.ExitCode, result.AllOutput));
    }
}
