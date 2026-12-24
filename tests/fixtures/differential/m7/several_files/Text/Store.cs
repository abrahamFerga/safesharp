using System.Collections.Generic;

namespace Text;

internal sealed class Store<T>
{
    private readonly List<T> _items;

    public Store(int capacity) { _items = new List<T>(capacity); }

    public int Count => _items.Count;

    public T this[int index] => _items[index];

    public void Add(T item) => _items.Add(item);

    public T Last() => _items[_items.Count - 1];
}
