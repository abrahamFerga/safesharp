sealed class Box { public int Value; }

static class Program
{
    static ref int Larger(ref Box first, Box second)
    {
        if (first.Value >= second.Value)
        {
            return ref first.Value;
        }

        return ref second.Value;
    }

    static int Main()
    {
        var a = new Box();
        a.Value = 1;
        return Larger(ref a, new Box());
    }
}
