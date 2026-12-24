using System.Diagnostics.Contracts;

namespace SafeSharp;

/// <summary>What a thread does with the content of a <see cref="Locked{T}"/> as soon as that is possible.</summary>
public interface IAttempt<T>
{
    /// <summary>Whether it is possible now. Asked again after each change by another thread.</summary>
    [Pure]
    bool CanChange(in T value);

    void Change(ref T value);
}
