using System;

sealed class Guard : IDisposable
{
    public int Value;

    public void Dispose()
    {
        Value = 0;
    }
}

static class Program
{
    static Guard? Make(bool isWanted)
    {
        var guard = new Guard();
        if (isWanted)
        {
            return guard;
        }

        return null;
    }

    static int Main() => 0;
}
