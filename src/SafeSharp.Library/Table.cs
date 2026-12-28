namespace SafeSharp.Library;

/// <summary>
/// The keys of a dictionary or set, in the positions that they also have in .NET: a new key takes the position that was
/// freed last, or else the next one. Positions are the order of a loop, and they do not depend on hash values.
/// </summary>
/// <remarks>
/// A lying <c>Equals</c> or <c>GetHashCode</c> of the program only finds a wrong key or none: a search follows the links of the table, and
/// these never depend on what a comparison says, see ADR-0052.
/// </remarks>
internal sealed class Table<T>
{
    private const int None = -1;

    private T?[] _keys;

    /// <summary>For a used position, the next one of its chain. For a free one, the next free one, see <see cref="FreeMark"/>.</summary>
    private int[] _next;

    /// <summary>
    /// The hashes of the keys if they come from the program, or else nothing. As in .NET, a key is only found with the hash that it had when it
    /// was added, and it is not asked for it again.
    /// </summary>
    private ulong[]? _hashes;

    /// <summary>The first position of each chain plus one, so that zero means none. The length is a power of two, or zero.</summary>
    private int[] _chains;

    /// <summary>The positions that have been used since the table was empty, also those that are free again.</summary>
    private int _used;
    private int _free = None;
    private int _freeCount;

    public Table(int capacity)
    {
        _keys = new T?[capacity];
        _next = new int[capacity];
        if (Values.HasOwnHash<T>())
        {
            _hashes = new ulong[capacity];
        }

        _chains = new int[ChainsFor(capacity)];
    }

    public int Count => _used - _freeCount;

    public int Capacity => _keys.Length;

    /// <summary>The end of all positions.</summary>
    public int End => _used;

    public T KeyAt(int position) => _keys[position]!;

    public bool IsUsed(int position) => _next[position] >= None;

    /// <summary>The position of a key, or -1.</summary>
    public int Find(in T key) => _chains.Length == 0 ? None : Find(in key, Values.Hash(in key));

    /// <summary>
    /// Finds a key or gives it a new position. <see cref="Capacity"/> may grow. .NET asks for the hash once, and so does this.
    /// </summary>
    /// <returns>The position, or <c>-1 - position</c> if the key was already there.</returns>
    public int Add(T key)
    {
        ulong hash = Values.Hash(in key);
        int known = _chains.Length == 0 ? None : Find(in key, hash);
        if (known >= 0)
        {
            return None - known;
        }

        int position;
        if (_freeCount > 0)
        {
            position = _free;
            _free = FreeMark(_next[position]);
            _freeCount--;
        }
        else
        {
            if (_used == _keys.Length)
            {
                Grow();
            }

            position = _used;
            _used++;
        }

        int chain = ChainOf(hash);
        _keys[position] = key;
        _next[position] = _chains[chain] - 1;
        if (Values.HasOwnHash<T>())
        {
            _hashes![position] = hash;
        }

        _chains[chain] = position + 1;
        return position;
    }

    /// <summary>Frees the position of a key and returns it, or -1.</summary>
    public int Remove(in T key)
    {
        if (_chains.Length == 0)
        {
            return None;
        }

        ulong hash = Values.Hash(in key);
        int position = Find(in key, hash);
        if (position < 0)
        {
            return None;
        }

        int chain = ChainOf(hash);
        int current = _chains[chain] - 1;
        if (current == position)
        {
            _chains[chain] = _next[position] + 1;
        }
        else
        {
            while (_next[current] != position)
            {
                current = _next[current];
            }

            _next[current] = _next[position];
        }

        if (Values.IsOwner<T>())
        {
            _keys[position] = default;
        }

        _next[position] = FreeMark(_free);
        _free = position;
        _freeCount++;
        return position;
    }

    public void Clear()
    {
        if (Values.IsOwner<T>())
        {
            for (int i = 0; i < _used; i++)
            {
                _keys[i] = default;
            }
        }

        for (int i = 0; i < _chains.Length; i++)
        {
            _chains[i] = 0;
        }

        _used = 0;
        _free = None;
        _freeCount = 0;
    }

    /// <summary>Turns a position or -1 into a number below -1, and back.</summary>
    private static int FreeMark(int next) => -3 - next;

    private static int ChainsFor(int capacity)
    {
        int count = capacity == 0 ? 0 : 1;
        while (count < capacity && count < 1 << 30)
        {
            count *= 2;
        }

        return count;
    }

    private int ChainOf(ulong hash) => (int)(hash & (uint)(_chains.Length - 1));

    /// <summary>In a table that has chains. The newest key of a chain comes first.</summary>
    private int Find(in T key, ulong hash)
    {
        int position = _chains[ChainOf(hash)] - 1;
        while (position >= 0 && !((!Values.HasOwnHash<T>() || _hashes![position] == hash) && Values.AreEqual(in _keys[position], in key)))
        {
            position = _next[position];
        }

        return position;
    }

    private void Grow()
    {
        int capacity = Growth.Next(_keys.Length, _used + 1);
        var keys = new T?[capacity];
        var next = new int[capacity];
        ulong[]? hashes = null;
        if (Values.HasOwnHash<T>())
        {
            hashes = new ulong[capacity];
        }

        var chains = new int[ChainsFor(capacity)];
        _chains = chains;
        for (int i = 0; i < _used; i++)
        {
            ulong hash = Values.HasOwnHash<T>() ? _hashes![i] : Values.Hash(in _keys[i]);
            int chain = ChainOf(hash);
            if (Values.HasOwnHash<T>())
            {
                hashes![i] = hash;
            }

            keys[i] = Slot.Take(ref _keys[i]);
            next[i] = _chains[chain] - 1;
            _chains[chain] = i + 1;
        }

        _keys = keys;
        _next = next;
        _hashes = hashes;
    }
}
