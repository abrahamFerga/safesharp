namespace SafeSharp;

/// <summary>What a thread of its own does, see <see cref="Threads.Start"/>.</summary>
public interface IJob
{
    void Run();
}
