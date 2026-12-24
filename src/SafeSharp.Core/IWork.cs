using System.Diagnostics.Contracts;

namespace SafeSharp;

/// <summary>What several threads do at the same time, see <see cref="Threads"/>.</summary>
public interface IWork<TShared>
{
    /// <param name="thread">The number of the thread, from 0.</param>
    /// <param name="shared">What all threads can use. None of them can change it, except through types such as <see cref="Locked{T}"/>.</param>
    [Pure]
    void Run(int thread, in TShared shared);
}
