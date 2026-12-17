static class Program
{
    static int Main()
    {
        int x = 1;
        return System.Runtime.CompilerServices.Unsafe.SizeOf<int>() + x;
    }
}
