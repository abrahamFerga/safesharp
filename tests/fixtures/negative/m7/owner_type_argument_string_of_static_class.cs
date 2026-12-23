static class Box<T>
{
    public static void Use() { }
}

static class Program
{


    static int Main()
    {
        Box<string>.Use();
        return 0;
    }
}
