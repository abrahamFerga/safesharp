namespace SafeSharp.Library;

/// <summary>
/// An element of an array in a collection. A slot without an element contains null if the elements are objects. If they are
/// values, it contains any value, which nothing reads. See ADR-0021.
/// </summary>
internal static class Slot
{
    /// <summary>Moves an object out of a slot, or copies a value. The slot then has no element.</summary>
    /// <remarks>Writing the default for values as well made List.Insert and List.RemoveAt a third slower.</remarks>
    public static T? Take<T>(ref T? slot)
    {
        T? taken = slot;
        if (Values.IsOwner<T>())
        {
            slot = default;
        }

        return taken;
    }
}
