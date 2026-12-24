using SafeSharp;

namespace Api;

// What all requests share. The items have the numbers 0 to 999, so that the memory for them does not grow without end.
internal sealed class State
{
    private const int Count = 1_000;

    private readonly string?[] _items = new string?[Count];

    public bool IsStopping { get; set; }

    // Null if nothing was stored under this number.
    public string? Get(int id)
    {
        return id < Count ? _items[id] : null;
    }

    public bool Set(int id, string text)
    {
        if (id >= Count)
        {
            return false;
        }

        _items[id] = text;
        return true;
    }
}

internal struct GetItem : IChange<State>
{
    private readonly int _id;

    public GetItem(int id)
    {
        _id = id;
    }

    public string? Text { get; private set; }

    public void Change(ref State state)
    {
        Text = state.Get(_id);
    }
}

internal struct PutItem : IChange<State>
{
    private readonly int _id;
    private readonly string? _text;

    public PutItem(int id, string text)
    {
        _id = id;
        _text = text;
    }

    public bool IsStored { get; private set; }

    public void Change(ref State state)
    {
        IsStored = state.Set(_id, _text ?? "");
    }
}

internal struct Stop : IChange<State>
{
    public void Change(ref State state)
    {
        state.IsStopping = true;
    }
}

internal struct AskStopping : IChange<State>
{
    public bool IsStopping { get; private set; }

    public void Change(ref State state)
    {
        IsStopping = state.IsStopping;
    }
}
