using System.Diagnostics.Contracts;

interface IShape
{
    [Pure] int Area();
}

sealed class Square : IShape
{
    private int _calls;

    private void Count()
    {
        _calls++;
    }

    public int Area()
    {
        Count();
        return _calls;
    }
}

static class Program
{
    static int Main() => 0;
}
