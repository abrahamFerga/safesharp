using SafeSharp.Library;

namespace System.Collections.Generic;

/// <summary>The order of a loop is the same as in .NET, see <see cref="Table{T}"/>.</summary>
public sealed class HashSet<T>
    where T : unmanaged
{
    private Table<T> _table;

    public HashSet()
    {
        _table = new Table<T>(0);
    }

    public HashSet(int capacity)
    {
        if (capacity < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        _table = new Table<T>(capacity);
    }

    public int Count => _table.Count;

    internal int LoopEnd => _table.End;

    public bool Add(T item)
    {
        if (_table.Find(item) >= 0)
        {
            return false;
        }

        _table.Add(item);
        return true;
    }

    public bool Contains(T item) => _table.Find(item) >= 0;

    public bool Remove(T item) => _table.Remove(item) >= 0;

    public void Clear()
    {
        _table.Clear();
    }

    internal bool HasItemAt(int position) => _table.IsUsed(position);

    internal T ItemAt(int position) => _table.KeyAt(position);
}
