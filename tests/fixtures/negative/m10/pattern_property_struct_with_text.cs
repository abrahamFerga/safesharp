struct Label
{
    public string? Text;
    public int Kind;
}

sealed class Item
{
    public Label Stored;

    public Label Label => Stored;
}

static class Program
{
    static bool IsFirst(Item item) => item is { Label: { Kind: 1 } };

    static int Main() => IsFirst(new Item { Stored = new Label { Kind = 1 } }) ? 0 : 1;
}
