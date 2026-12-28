using SafeSharp.Library;

namespace System.Collections.Generic;

/// <summary>See <see cref="Tree{T}"/>.</summary>
public sealed class SortedDictionary<TKey, TValue>
{
    private Tree<TKey> _tree;

    /// <summary>By the positions of the keys. Values that are objects are never null in used positions, unless TValue includes null.</summary>
    private TValue?[] _values;

    public SortedDictionary()
    {
        _tree = new Tree<TKey>();
        _values = new TValue?[0];
    }

    public int Count => _tree.Count;

    internal int LoopStart => _tree.First;

    internal int LoopEnd => Tree<TKey>.None;

    public TValue this[TKey key]
    {
        get
        {
            int position = _tree.Find(in key);
            if (position == Tree<TKey>.None)
            {
                Failure.KeyNotFound();
            }

            return _values[position]!;
        }
        set
        {
            int position = _tree.Find(in key);
            if (position == Tree<TKey>.None)
            {
                Store(_tree.Add(key), value);
                return;
            }

            _values[position] = value;
        }
    }

    public void Add(TKey key, TValue value)
    {
        int position = _tree.Add(key);
        if (position == Tree<TKey>.None)
        {
            Failure.InvalidArgument();
        }

        Store(position, value);
    }

    public bool ContainsKey(TKey key) => _tree.Find(in key) != Tree<TKey>.None;

    public bool TryGetValue(TKey key, out TValue? value)
    {
        int position = _tree.Find(in key);
        value = position == Tree<TKey>.None ? default : _values[position];
        return position != Tree<TKey>.None;
    }

    public bool Remove(TKey key)
    {
        int position = _tree.Remove(in key);
        if (position != Tree<TKey>.None && Values.IsOwner<TValue>())
        {
            _values[position] = default;
        }

        return position != Tree<TKey>.None;
    }

    public void Clear()
    {
        if (Values.IsOwner<TValue>())
        {
            for (int i = 0; i < _values.Length; i++)
            {
                _values[i] = default;
            }
        }

        _tree.Clear();
    }

    internal int NextAfter(int position) => _tree.Next(position);

    internal KeyValuePair<TKey, TValue> ItemAt(int position) => new KeyValuePair<TKey, TValue>(_tree.KeyAt(position), _values[position]!);

    internal TKey KeyAt(int position) => _tree.KeyAt(position);

    internal TValue ValueAt(int position) => _values[position]!;

    /// <summary>
    /// The tree may have more positions now. If a comparison lies, <paramref name="position"/> can be none, although the key was not found
    /// before. .NET ignores the value then.
    /// </summary>
    private void Store(int position, TValue value)
    {
        if (position == Tree<TKey>.None)
        {
            return;
        }

        if (position >= _values.Length)
        {
            var values = new TValue?[_tree.Capacity];
            for (int i = 0; i < _values.Length; i++)
            {
                values[i] = Slot.Take(ref _values[i]);
            }

            _values = values;
        }

        _values[position] = value;
    }
}
