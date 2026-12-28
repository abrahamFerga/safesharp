using SafeSharp.Library;

namespace System.Collections.Generic;

/// <summary>See <see cref="Tree{T}"/>.</summary>
public sealed class SortedSet<T>
{
    private Tree<T> _tree;

    public SortedSet()
    {
        _tree = new Tree<T>();
    }

    public int Count => _tree.Count;

    internal int LoopStart => _tree.First;

    internal int LoopEnd => Tree<T>.None;

    /// <summary>The default value if the set is empty, as in .NET.</summary>
    public T? Min
    {
        get
        {
            if (_tree.Count == 0)
            {
                return default;
            }

            return _tree.KeyAt(_tree.First);
        }
    }

    /// <inheritdoc cref="Min"/>
    public T? Max
    {
        get
        {
            if (_tree.Count == 0)
            {
                return default;
            }

            return _tree.KeyAt(_tree.Last);
        }
    }

    public bool Add(T item) => _tree.Add(item) != Tree<T>.None;

    public bool Contains(T item) => _tree.Find(in item) != Tree<T>.None;

    public bool Remove(T item) => _tree.Remove(in item) != Tree<T>.None;

    public void Clear()
    {
        _tree.Clear();
    }

    internal int NextAfter(int position) => _tree.Next(position);

    internal T ItemAt(int position) => _tree.KeyAt(position);
}
