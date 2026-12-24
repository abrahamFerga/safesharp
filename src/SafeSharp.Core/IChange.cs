namespace SafeSharp;

/// <summary>What one thread does with the content of a <see cref="Locked{T}"/>, while no other can.</summary>
public interface IChange<T>
{
    void Change(ref T value);
}
