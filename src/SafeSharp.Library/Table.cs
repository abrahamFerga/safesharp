namespace SafeSharp.Library;

/// <summary>
/// The keys of a dictionary or set, in the positions that they also have in .NET: a new key takes the position that was
/// freed last, or else the next one. Positions are the order of a loop, and they do not depend on hash values.
/// </summary>
/// <remarks>Keys are values and strings, never objects.</remarks>
internal sealed class Table<T>
{
    private const int None = -1;

    private T?[] _keys;

    /// <summary>For a used position, the next one of its chain. For a free one, the next free one, see <see cref="FreeMark"/>.</summary>
    private int[] _next;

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
        _chains = new int[ChainsFor(capacity)];
    }

    public int Count => _used - _freeCount;

    public int Capacity => _keys.Length;

    /// <summary>The end of all positions.</summary>
    public int End => _used;

    public T KeyAt(int position) => _keys[position]!;

    public bool IsUsed(int position) => _next[position] >= None;

    /// <summary>The position of a key, or -1.</summary>
    public int Find(T key)
    {
        if (_chains.Length == 0)
        {
            return None;
        }

        int position = _chains[ChainOf(key)] - 1;
        while (position >= 0 && !Values.AreEqual(_keys[position]!, key))
        {
            position = _next[position];
        }

        return position;
    }

    /// <summary>Gives a new key a position. <see cref="Capacity"/> may grow.</summary>
    public int Add(T key)
    {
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

        int chain = ChainOf(key);
        _keys[position] = key;
        _next[position] = _chains[chain] - 1;
        _chains[chain] = position + 1;
        return position;
    }

    /// <summary>Frees the position of a key and returns it, or -1.</summary>
    public int Remove(T key)
    {
        int position = Find(key);
        if (position < 0)
        {
            return None;
        }

        int chain = ChainOf(key);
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

    private int ChainOf(T key) => (int)(Values.Hash(key) & (uint)(_chains.Length - 1));

    private void Grow()
    {
        int capacity = Growth.Next(_keys.Length, _used + 1);
        var keys = new T?[capacity];
        var next = new int[capacity];
        var chains = new int[ChainsFor(capacity)];
        _chains = chains;
        for (int i = 0; i < _used; i++)
        {
            int chain = ChainOf(_keys[i]!);
            keys[i] = Slot.Take(ref _keys[i]);
            next[i] = _chains[chain] - 1;
            _chains[chain] = i + 1;
        }

        _keys = keys;
        _next = next;
    }
}
