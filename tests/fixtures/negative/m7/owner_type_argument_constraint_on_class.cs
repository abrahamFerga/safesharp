sealed class Box<T> where T : class { }

sealed class Program2 { }

static class Program
{


    static int Main()
    {
        new Box<Program2>();
        return 0;
    }
}
