using SafeSharp.Library;

namespace System.Collections.Generic;

/// <summary>The order of a loop is the same as in .NET, see <see cref="Table{T}"/>.</summary>
public sealed class Dictionary<TKey, TValue>
{
    private Table<TKey> _table;

    /// <summary>Values that are objects are never null in used positions, unless TValue includes null.</summary>
    private TValue?[] _values;

    public Dictionary()
    {
        _table = new Table<TKey>(0);
        _values = new TValue?[0];
    }

    public Dictionary(int capacity)
    {
        if (capacity < 0)
        {
            Failure.ArgumentOutOfRange();
        }

        _table = new Table<TKey>(capacity);
        _values = new TValue?[capacity];
    }

    public int Count => _table.Count;

    internal int LoopEnd => _table.End;

    public TValue this[TKey key]
    {
        get
        {
            int position = _table.Find(in key);
            if (position < 0)
            {
                Failure.KeyNotFound();
            }

            return _values[position]!;
        }
        set
        {
            int position = _table.Add(key);
            if (position < 0)
            {
                position = -1 - position;
            }

            Reserve(position);
            _values[position] = value;
        }
    }

    public void Add(TKey key, TValue value)
    {
        if (!TryAdd(key, value))
        {
            Failure.InvalidArgument();
        }
    }

    public bool TryAdd(TKey key, TValue value)
    {
        int position = _table.Add(key);
        if (position < 0)
        {
            return false;
        }

        Reserve(position);
        _values[position] = value;
        return true;
    }

    public bool ContainsKey(TKey key) => _table.Find(in key) >= 0;

    public bool TryGetValue(TKey key, out TValue? value)
    {
        int position = _table.Find(in key);
        value = position < 0 ? default : _values[position];
        return position >= 0;
    }

    public bool Remove(TKey key)
    {
        int position = _table.Remove(in key);
        if (position >= 0 && Values.IsOwner<TValue>())
        {
            _values[position] = default;
        }

        return position >= 0;
    }

    public bool Remove(TKey key, out TValue? value)
    {
        int position = _table.Remove(in key);
        value = position < 0 ? default : Slot.Take(ref _values[position]);
        return position >= 0;
    }

    public void Clear()
    {
        if (Values.IsOwner<TValue>())
        {
            for (int i = 0; i < _table.End; i++)
            {
                _values[i] = default;
            }
        }

        _table.Clear();
    }

    internal bool HasItemAt(int position) => _table.IsUsed(position);

    internal KeyValuePair<TKey, TValue> ItemAt(int position) => new KeyValuePair<TKey, TValue>(_table.KeyAt(position), _values[position]!);

    internal TKey KeyAt(int position) => _table.KeyAt(position);

    internal TValue ValueAt(int position) => _values[position]!;

    /// <summary>The table may have more positions now.</summary>
    private void Reserve(int position)
    {
        if (position >= _values.Length)
        {
            var values = new TValue?[_table.Capacity];
            for (int i = 0; i < _values.Length; i++)
            {
                values[i] = Slot.Take(ref _values[i]);
            }

            _values = values;
        }
    }
}
