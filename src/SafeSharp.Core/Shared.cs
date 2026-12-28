namespace SafeSharp;

/// <summary>
/// An object with any number of owners. Assigning it, passing it on and storing it does not move it: afterwards both places have the same
/// object. A native program frees it with the last of them. What it contains can only be read. To change it, share a
/// <see cref="Locked{T}"/>.
/// <para>
/// If a chain of shared objects leads back to its start, which only a <see cref="Locked{T}"/> on the way makes possible, a native program
/// never frees them, as with <c>Rc</c> and <c>Arc</c> of Rust. Take one of them out of its lock to end such a circle.
/// </para>
/// </summary>
public sealed class Shared<T>
{
    /// <param name="value">What all owners have together. An object moves here, so nothing else can still change it.</param>
    public Shared(T value)
    {
        Value = value;
    }

    /// <summary>Lends an object for reading, and copies a value.</summary>
    public T Value { get; }
}
