namespace SafeSharp.Library;

/// <summary>
/// The keys of a sorted set or dictionary: the red-black tree of .NET, with the same comparisons in the same order. Its nodes are positions
/// in arrays, so no node owns another one. See ADR-0052.
/// </summary>
/// <remarks>
/// The shape of the tree only depends on where keys were added and removed. A comparison that lies puts a key into a wrong place, but
/// every position stays in the tree exactly once.
/// </remarks>
internal sealed class Tree<T>
{
    /// <summary>No position. For a loop, it is behind all of them.</summary>
    public const int None = 0x7FFF_FFFF;

    private T?[] _keys;
    private int[] _left;
    private int[] _right;
    private bool[] _isRed;

    /// <summary>The next position in the order of the keys. For a free position, the next free one.</summary>
    private int[] _next;
    private int[] _previous;

    private int _root = None;
    private int _first = None;
    private int _last = None;
    private int _free = None;

    /// <summary>The positions that have been used, also those that are free again.</summary>
    private int _used;
    private int _count;

    public Tree()
    {
        _keys = new T?[0];
        _left = new int[0];
        _right = new int[0];
        _isRed = new bool[0];
        _next = new int[0];
        _previous = new int[0];
    }

    public int Count => _count;

    public int Capacity => _keys.Length;

    public int First => _first;

    public int Last => _last;

    public int Next(int position) => _next[position];

    public T KeyAt(int position) => _keys[position]!;

    /// <summary>The position of a key, or <see cref="None"/>.</summary>
    public int Find(in T key)
    {
        int current = _root;
        while (current != None)
        {
            int order = Values.Compare(in key, in _keys[current]);
            if (order == 0)
            {
                return current;
            }

            current = order < 0 ? _left[current] : _right[current];
        }

        return None;
    }

    /// <summary>Gives a new key a position, or returns <see cref="None"/>. <see cref="Capacity"/> may grow.</summary>
    public int Add(T key)
    {
        int current = _root;
        int parent = None;
        int grandParent = None;
        int greatGrandParent = None;
        int order = 0;
        while (current != None)
        {
            order = Values.Compare(in key, in _keys[current]);
            if (order == 0)
            {
                _isRed[_root] = false;
                return None;
            }

            // Splits a node with two red children on the way down, so that there is room for the new one.
            if (IsRed(_left[current]) && IsRed(_right[current]))
            {
                _isRed[current] = true;
                _isRed[_left[current]] = false;
                _isRed[_right[current]] = false;
                if (IsRed(parent))
                {
                    parent = Balance(current, parent, grandParent, greatGrandParent);
                }
            }

            greatGrandParent = grandParent;
            grandParent = parent;
            parent = current;
            current = order < 0 ? _left[current] : _right[current];
        }

        int added = Reserve();
        _keys[added] = key;
        _left[added] = None;
        _right[added] = None;
        _isRed[added] = true;
        _count++;
        if (parent == None)
        {
            _root = added;
            Link(added, None, None);
        }
        else if (order > 0)
        {
            _right[parent] = added;
            Link(added, parent, _next[parent]);
        }
        else
        {
            _left[parent] = added;
            Link(added, _previous[parent], parent);
        }

        if (IsRed(parent))
        {
            Balance(added, parent, grandParent, greatGrandParent);
        }

        _isRed[_root] = false;
        return added;
    }

    /// <summary>Frees the position of a key and returns it, or <see cref="None"/>.</summary>
    public int Remove(in T key)
    {
        // Every node on the way down gets a red one, so that a leaf can go without any change above it.
        int current = _root;
        int parent = None;
        int grandParent = None;
        int match = None;
        int parentOfMatch = None;
        while (current != None)
        {
            if (IsPlain(current))
            {
                if (parent == None)
                {
                    _isRed[current] = true;
                }
                else
                {
                    int sibling = SiblingOf(current, parent);
                    if (_isRed[sibling])
                    {
                        int top = _right[parent] == sibling ? RotateLeft(parent) : RotateRight(parent);
                        _isRed[parent] = true;
                        _isRed[sibling] = false;
                        Replace(grandParent, parent, top);
                        grandParent = sibling;
                        if (parent == match)
                        {
                            parentOfMatch = sibling;
                        }

                        sibling = SiblingOf(current, parent);
                    }

                    if (IsPlain(sibling))
                    {
                        _isRed[parent] = false;
                        _isRed[current] = true;
                        _isRed[sibling] = true;
                    }
                    else
                    {
                        int top = Borrow(current, sibling, parent);
                        _isRed[top] = _isRed[parent];
                        _isRed[parent] = false;
                        _isRed[current] = true;
                        Replace(grandParent, parent, top);
                        if (parent == match)
                        {
                            parentOfMatch = top;
                        }
                    }
                }
            }

            // Behind the key, the way goes to the next larger one, which takes its place.
            int order = match != None ? -1 : Values.Compare(in key, in _keys[current]);
            if (order == 0)
            {
                match = current;
                parentOfMatch = parent;
            }

            grandParent = parent;
            parent = current;
            current = order < 0 ? _left[current] : _right[current];
        }

        if (match != None)
        {
            TakeOut(match, parentOfMatch, parent, grandParent);
            Release(match);
        }

        if (_root != None)
        {
            _isRed[_root] = false;
        }

        return match;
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

        _root = None;
        _first = None;
        _last = None;
        _free = None;
        _used = 0;
        _count = 0;
    }

    private bool IsRed(int position) => position != None && _isRed[position];

    /// <summary>Whether a node is black and has no red child.</summary>
    private bool IsPlain(int position) => !_isRed[position] && !IsRed(_left[position]) && !IsRed(_right[position]);

    private int SiblingOf(int position, int parent) => _left[parent] == position ? _right[parent] : _left[parent];

    /// <returns>What is the parent of <paramref name="current"/> afterwards, as far as the way down needs it.</returns>
    private int Balance(int current, int parent, int grandParent, int greatGrandParent)
    {
        bool isParentRight = _right[grandParent] == parent;
        bool isCurrentRight = _right[parent] == current;
        int result = parent;
        int top;
        if (isParentRight == isCurrentRight)
        {
            top = isCurrentRight ? RotateLeft(grandParent) : RotateRight(grandParent);
        }
        else
        {
            top = isCurrentRight ? RotateLeftRight(grandParent) : RotateRightLeft(grandParent);
            result = greatGrandParent;
        }

        _isRed[grandParent] = true;
        _isRed[top] = false;
        Replace(greatGrandParent, grandParent, top);
        return result;
    }

    /// <summary>Moves a node from the side of the sibling, which has a red child, to that of the current node.</summary>
    private int Borrow(int current, int sibling, int parent)
    {
        bool isLeft = _left[parent] == current;
        if (IsRed(_left[sibling]))
        {
            if (isLeft)
            {
                return RotateRightLeft(parent);
            }

            _isRed[_left[sibling]] = false;
            return RotateRight(parent);
        }

        if (!isLeft)
        {
            return RotateLeftRight(parent);
        }

        _isRed[_right[sibling]] = false;
        return RotateLeft(parent);
    }

    private int RotateLeft(int position)
    {
        int child = _right[position];
        _right[position] = _left[child];
        _left[child] = position;
        return child;
    }

    private int RotateRight(int position)
    {
        int child = _left[position];
        _left[position] = _right[child];
        _right[child] = position;
        return child;
    }

    private int RotateLeftRight(int position)
    {
        _left[position] = RotateLeft(_left[position]);
        return RotateRight(position);
    }

    private int RotateRightLeft(int position)
    {
        _right[position] = RotateRight(_right[position]);
        return RotateLeft(position);
    }

    private void Replace(int parent, int child, int other)
    {
        if (parent == None)
        {
            _root = other;
        }
        else if (_left[parent] == child)
        {
            _left[parent] = other;
        }
        else
        {
            _right[parent] = other;
        }
    }

    /// <param name="successor">The last node on the way down: the next larger one, or the match itself if it has no right child.</param>
    private void TakeOut(int match, int parentOfMatch, int successor, int parentOfSuccessor)
    {
        if (successor == match)
        {
            successor = _left[match];
        }
        else
        {
            int right = _right[successor];
            if (right != None)
            {
                _isRed[right] = false;
            }

            if (parentOfSuccessor != match)
            {
                _left[parentOfSuccessor] = right;
                _right[successor] = _right[match];
            }

            _left[successor] = _left[match];
        }

        if (successor != None)
        {
            _isRed[successor] = _isRed[match];
        }

        Replace(parentOfMatch, match, successor);
    }

    private void Link(int position, int previous, int next)
    {
        _previous[position] = previous;
        _next[position] = next;
        Connect(previous, next, position, position);
    }

    /// <summary>Sets what comes behind one position and in front of another one.</summary>
    private void Connect(int previous, int next, int afterPrevious, int beforeNext)
    {
        if (previous == None)
        {
            _first = afterPrevious;
        }
        else
        {
            _next[previous] = afterPrevious;
        }

        if (next == None)
        {
            _last = beforeNext;
        }
        else
        {
            _previous[next] = beforeNext;
        }
    }

    private void Release(int position)
    {
        int previous = _previous[position];
        int next = _next[position];
        Connect(previous, next, next, previous);
        if (Values.IsOwner<T>())
        {
            _keys[position] = default;
        }

        _next[position] = _free;
        _free = position;
        _count--;
    }

    private int Reserve()
    {
        if (_free != None)
        {
            int free = _free;
            _free = _next[free];
            return free;
        }

        if (_used == _keys.Length)
        {
            Grow();
        }

        int position = _used;
        _used++;
        return position;
    }

    private void Grow()
    {
        int capacity = Growth.Next(_keys.Length, _used + 1);
        var keys = new T?[capacity];
        var left = new int[capacity];
        var right = new int[capacity];
        var isRed = new bool[capacity];
        var next = new int[capacity];
        var previous = new int[capacity];
        for (int i = 0; i < _used; i++)
        {
            keys[i] = Slot.Take(ref _keys[i]);
            left[i] = _left[i];
            right[i] = _right[i];
            isRed[i] = _isRed[i];
            next[i] = _next[i];
            previous[i] = _previous[i];
        }

        _keys = keys;
        _left = left;
        _right = right;
        _isRed = isRed;
        _next = next;
        _previous = previous;
    }
}
