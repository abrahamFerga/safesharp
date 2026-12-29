interface IShape
{
}

sealed class Square : IShape
{
    public int Side;
}

sealed class Room
{
    public IShape Shape = new Square { Side = 1 };

    public bool Change()
    {
        Shape = new Square { Side = 2 };
        return false;
    }
}

static class Program
{
    static int Main()
    {
        var room = new Room();
        switch (room.Shape)
        {
            case Square square when room.Change():
                return square.Side;
            case Square { Side: 1 }:
                return 5;
            default:
                return 0;
        }
    }
}
