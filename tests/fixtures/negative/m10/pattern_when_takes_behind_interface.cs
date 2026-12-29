interface IShape
{
}

sealed class Square : IShape
{
    public int Side = 1;
}

static class Program
{
    static Square? Take(IShape shape)
    {
        switch (shape)
        {
            case Square square when square.Side > 1:
                return square;
            default:
                return null;
        }
    }

    static int Main() => Take(new Square()) is null ? 0 : 1;
}
