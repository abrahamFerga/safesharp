static class Program
{
    static int Main()
    {
        int x = 5;
        return x switch { 5 => 1, _ => 2 };
    }
}
